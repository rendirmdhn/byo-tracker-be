using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ByoTracker.Api.Data;
using ByoTracker.Api.Dtos;
using ByoTracker.Api.Entities;
using ByoTracker.Api.Services;

namespace ByoTracker.Api.Controllers;

[ApiController]
[Route("api/public/activity-rsvp")]
[AllowAnonymous]
public class PublicActivityRsvpController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IOpaqueIdService _opaqueId;

    public PublicActivityRsvpController(AppDbContext context, IOpaqueIdService opaqueId)
    {
        _context = context;
        _opaqueId = opaqueId;
    }

    [HttpGet("{token}")]
    public async Task<ActionResult<PublicActivityRsvpDto>> GetRsvpForm(string token)
    {
        var ap = await LoadByTokenAsync(token);
        if (ap == null)
            return NotFound(new { message = "Invalid or expired RSVP link." });

        return Ok(ToPublicDto(ap));
    }

    [HttpPost("{token}")]
    public async Task<ActionResult<PublicActivityRsvpDto>> SubmitRsvp(
        string token,
        [FromBody] SubmitPublicActivityRsvpRequest req)
    {
        var ap = await LoadByTokenAsync(token);
        if (ap == null)
            return NotFound(new { message = "Invalid or expired RSVP link." });

        var activity = ap.Activity;
        if (string.Equals(activity.InvitationStatus, "Closed", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message = "RSVP for this activity has been closed." });

        if (activity.RsvpDeadline.HasValue && GetWibToday() > activity.RsvpDeadline.Value.Date)
            return BadRequest(new { message = "The RSVP deadline for this activity has passed. Please contact the organizer." });

        var isUpdate = ap.RespondedAt.HasValue || ap.RsvpStatus is "Attending" or "Declined";

        if (req.WillAttend)
        {
            var pax = Math.Clamp(req.ConfirmedPax <= 0 ? 1 : req.ConfirmedPax, 1, 2);
            if (pax > 1 && string.IsNullOrWhiteSpace(req.AdditionalGuestName))
                return BadRequest(new { message = "Additional guest full name is required." });

            ap.RsvpStatus = "Attending";
            ap.ConfirmedPax = pax;
            ap.DietaryRequirements = TrimOrNull(req.DietaryRequirements);
            ap.AdditionalGuestName = pax > 1 ? TrimOrNull(req.AdditionalGuestName) : null;
            ap.AdditionalGuestDietary = pax > 1 ? TrimOrNull(req.AdditionalGuestDietary) : null;
        }
        else
        {
            ap.RsvpStatus = "Declined";
            ap.ConfirmedPax = 0;
            ap.DietaryRequirements = null;
            ap.AdditionalGuestName = null;
            ap.AdditionalGuestDietary = null;
        }

        var guestDisplayName = string.IsNullOrWhiteSpace(req.PrimaryGuestName)
            ? ap.Contact.FullName
            : req.PrimaryGuestName.Trim();

        ap.IsInvitedRecipient = true;
        ap.InvitationSentAt ??= DateTime.UtcNow;
        ap.RespondedAt = DateTime.UtcNow;
        ap.RespondedBy = guestDisplayName;

        // Notify Activity PIC (fallback to Event PIC, then first Active user)
        var recipientUserCode = activity.PicUserCode
            ?? activity.Event.PicUserCode
            ?? await _context.Users
                .Where(u => u.Status == "Active")
                .OrderBy(u => u.Id)
                .Select(u => u.UserCode)
                .FirstOrDefaultAsync();

        if (!string.IsNullOrEmpty(recipientUserCode))
        {
            _context.Notifications.Add(new Notification
            {
                UserCode = recipientUserCode,
                EventCode = activity.EventCode,
                Title = isUpdate ? "Updated Activity RSVP Response" : "New Activity RSVP Response",
                Message = ap.RsvpStatus == "Attending"
                    ? $"{guestDisplayName} confirmed attending {activity.Title} ({ap.ConfirmedPax} pax)."
                    : $"{guestDisplayName} declined the invitation for {activity.Title}.",
                TargetUrl = $"/events/{_opaqueId.Encode(OpaqueScope.Event, activity.Event.Id)}?tab=activities&activityId={_opaqueId.Encode(OpaqueScope.Activity, activity.Id)}",
                IsRead = false
            });
        }

        await _context.SaveChangesAsync();
        return Ok(ToPublicDto(ap));
    }

    // ---- Helpers ----

    private async Task<EventActivityParticipant?> LoadByTokenAsync(string token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;

        return await _context.EventActivityParticipants
            .Include(ap => ap.Contact)
            .Include(ap => ap.Activity)
                .ThenInclude(a => a.Event)
            .FirstOrDefaultAsync(ap => ap.RsvpToken == token.Trim());
    }

    private PublicActivityRsvpDto ToPublicDto(EventActivityParticipant ap)
    {
        var a = ap.Activity;
        var ev = a.Event;
        var maxPax = Math.Clamp(a.MaxAttendeesPerInvitation, 1, 2);
        var isPastDeadline = a.RsvpDeadline.HasValue && GetWibToday() > a.RsvpDeadline.Value.Date;

        var rawTemplate = a.InvitationMessage;
        var greeting = string.IsNullOrWhiteSpace(rawTemplate)
            ? $"Dear {ap.Contact.FullName},\n\nWe would love to welcome you to {a.Title} as part of {ev.Title}."
            : rawTemplate
                .Replace("{{guest_name}}", ap.Contact.FullName, StringComparison.OrdinalIgnoreCase)
                .Replace("{{rsvp_link}}", string.Empty, StringComparison.OrdinalIgnoreCase)
                .Trim();

        return new PublicActivityRsvpDto(
            ap.Contact.FullName,
            ap.Contact.Organization,
            string.IsNullOrWhiteSpace(a.InvitationTitle) ? $"{ev.Title} — {a.Title}" : a.InvitationTitle,
            ev.Title,
            a.Title,
            a.ActivityDate,
            a.StartTime,
            a.EndTime,
            a.Location,
            a.Address,
            a.GoogleMapsLink,
            a.RsvpDeadline,
            isPastDeadline,
            a.InvitationStatus,
            maxPax,
            a.InvitationArtworkUrl,
            greeting,
            ap.RsvpStatus,
            ap.ConfirmedPax,
            ap.DietaryRequirements,
            ap.AdditionalGuestName,
            ap.AdditionalGuestDietary,
            ap.RespondedAt
        );
    }

    private static DateTime GetWibToday()
    {
        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");
            return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz).Date;
        }
        catch
        {
            return DateTime.UtcNow.AddHours(7).Date;
        }
    }

    private static string? TrimOrNull(string? val) =>
        string.IsNullOrWhiteSpace(val) ? null : val.Trim();
}
