using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ByoTracker.Api.Data;
using ByoTracker.Api.Dtos;
using ByoTracker.Api.Services;

namespace ByoTracker.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/google-calendar")]
public class GoogleCalendarController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IGoogleCalendarService _calendar;

    public GoogleCalendarController(AppDbContext context, IGoogleCalendarService calendar)
    {
        _context = context;
        _calendar = calendar;
    }

    [HttpGet("status")]
    public async Task<ActionResult<GoogleCalendarStatusResponse>> GetStatus()
    {
        var userCode = User.GetUserCode();
        if (string.IsNullOrWhiteSpace(userCode)) return Unauthorized();

        var user = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserCode == userCode);
        if (user == null) return Unauthorized();

        return Ok(new GoogleCalendarStatusResponse(
            user.GoogleCalendarConnected && !string.IsNullOrWhiteSpace(user.GoogleRefreshToken),
            user.GoogleCalendarConnected ? user.Email : null,
            _calendar.IsSimulationActive,
            _calendar.IsOAuthConfigured
        ));
    }

    [HttpPost("connect")]
    public async Task<ActionResult<GoogleCalendarStatusResponse>> Connect(
        [FromBody] ConnectGoogleCalendarRequest? request)
    {
        var userCode = User.GetUserCode();
        if (string.IsNullOrWhiteSpace(userCode)) return Unauthorized();

        var user = await _context.Users.FirstOrDefaultAsync(u => u.UserCode == userCode);
        if (user == null) return Unauthorized();

        if (!_calendar.IsSimulationActive && string.IsNullOrWhiteSpace(request?.Code))
            return BadRequest(new { message = "Google authorization code is required." });

        string refreshToken;
        try
        {
            refreshToken = await _calendar.ExchangeAuthCodeForRefreshTokenAsync(
                request?.Code ?? string.Empty,
                request?.RedirectUri ?? "postmessage");
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }

        user.GoogleRefreshToken = refreshToken;
        user.GoogleCalendarConnected = true;
        user.ModifiedDate = DateTime.UtcNow;
        user.ModifiedBy = userCode;
        await _context.SaveChangesAsync();

        return Ok(new GoogleCalendarStatusResponse(
            true,
            user.Email,
            _calendar.IsSimulationActive,
            _calendar.IsOAuthConfigured
        ));
    }

    [HttpPost("disconnect")]
    public async Task<ActionResult<GoogleCalendarStatusResponse>> Disconnect()
    {
        var userCode = User.GetUserCode();
        if (string.IsNullOrWhiteSpace(userCode)) return Unauthorized();

        var user = await _context.Users.FirstOrDefaultAsync(u => u.UserCode == userCode);
        if (user == null) return Unauthorized();

        user.GoogleRefreshToken = null;
        user.GoogleCalendarConnected = false;
        user.ModifiedDate = DateTime.UtcNow;
        user.ModifiedBy = userCode;
        await _context.SaveChangesAsync();

        return Ok(new GoogleCalendarStatusResponse(
            false,
            null,
            _calendar.IsSimulationActive,
            _calendar.IsOAuthConfigured
        ));
    }
}
