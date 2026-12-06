using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ByoTracker.Api.Data;
using ByoTracker.Api.Dtos;
using ByoTracker.Api.Services;

namespace ByoTracker.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class NotificationsController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IOpaqueIdService _opaqueId;

    public NotificationsController(AppDbContext context, IOpaqueIdService opaqueId)
    {
        _context = context;
        _opaqueId = opaqueId;
    }

    [HttpGet]
    public async Task<ActionResult<NotificationsResponse>> GetNotifications()
    {
        var currentUserCode = User.GetUserCode();
        if (string.IsNullOrEmpty(currentUserCode)) return Unauthorized();

        var rawItems = await _context.Notifications
            .Where(n => n.UserCode == currentUserCode)
            .OrderByDescending(n => n.CreatedDate)
            .Take(20)
            .Select(n => new
            {
                n.Id,
                EventId = n.Event != null ? (int?)n.Event.Id : null,
                ParticipantId = n.Participant != null ? (int?)n.Participant.Id : null,
                n.Title,
                n.Message,
                n.TargetUrl,
                n.IsRead,
                n.CreatedDate
            })
            .ToListAsync();

        var items = rawItems.Select(n =>
        {
            var eventToken = _opaqueId.EncodeNullable(OpaqueScope.Event, n.EventId);
            var participantToken = _opaqueId.EncodeNullable(OpaqueScope.Participant, n.ParticipantId);
            var targetUrl = eventToken != null && participantToken != null
                ? $"/events/{eventToken}?tab=participants&participantId={participantToken}"
                : n.TargetUrl;

            return new NotificationDto(
                _opaqueId.Encode(OpaqueScope.Notification, n.Id),
                eventToken,
                participantToken,
                n.Title,
                n.Message,
                targetUrl,
                n.IsRead,
                n.CreatedDate);
        }).ToList();

        var unreadCount = await _context.Notifications
            .CountAsync(n => n.UserCode == currentUserCode && !n.IsRead);

        return Ok(new NotificationsResponse(unreadCount, items));
    }

    [HttpPost("{id}/read")]
    public async Task<IActionResult> MarkAsRead(string id)
    {
        var currentUserCode = User.GetUserCode();
        if (string.IsNullOrEmpty(currentUserCode)) return Unauthorized();

        if (!_opaqueId.TryDecode(OpaqueScope.Notification, id, out var notifId))
            return NotFound();

        var notif = await _context.Notifications.FirstOrDefaultAsync(n => n.Id == notifId && n.UserCode == currentUserCode);
        if (notif == null) return NotFound();

        if (!notif.IsRead)
        {
            notif.IsRead = true;
            notif.ReadAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
        }
        return NoContent();
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllAsRead()
    {
        var currentUserCode = User.GetUserCode();
        if (string.IsNullOrEmpty(currentUserCode)) return Unauthorized();

        var unread = await _context.Notifications
            .Where(n => n.UserCode == currentUserCode && !n.IsRead)
            .ToListAsync();

        foreach (var n in unread)
        {
            n.IsRead = true;
            n.ReadAt = DateTime.UtcNow;
        }
        await _context.SaveChangesAsync();
        return NoContent();
    }
}
