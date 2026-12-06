using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ByoTracker.Api.Data;
using ByoTracker.Api.Dtos;
using ByoTracker.Api.Entities;
using ByoTracker.Api.Services;

namespace ByoTracker.Api.Controllers;

[ApiController]
[Authorize(Policy = "Menu:events")]
public class ActivitiesController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly CodeGeneratorService _codeGen;
    private readonly IOpaqueIdService _opaqueId;

    private static readonly HashSet<string> AllowedScopes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Full Program",
        "Partial Program",
        "Dinner Only",
        "Others"
    };

    public ActivitiesController(
        AppDbContext context,
        CodeGeneratorService codeGen,
        IOpaqueIdService opaqueId)
    {
        _context = context;
        _codeGen = codeGen;
        _opaqueId = opaqueId;
    }

    [HttpGet("api/events/{eventId}/activities")]
    public async Task<ActionResult<EventActivitiesResponse>> GetActivities(
        string eventId,
        [FromQuery] string? search,
        [FromQuery] string? activityType,
        [FromQuery] string? picUserId,
        [FromQuery] string? status)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Event, eventId, out var decodedEventId))
            return NotFound();

        var ev = await _context.Events.FirstOrDefaultAsync(e => e.Id == decodedEventId);
        if (ev == null) return NotFound();

        var allActivities = await _context.EventActivities
            .Include(a => a.Event)
            .Include(a => a.PicUser)
            .Include(a => a.Participants)
                .ThenInclude(ap => ap.Contact)
            .Where(a => a.Event.Id == decodedEventId)
            .OrderBy(a => a.ActivityDate)
            .ThenBy(a => a.StartTime)
            .ThenBy(a => a.Id)
            .ToListAsync();

        var totalDays = Math.Max(1, (ev.EndDate.Date - ev.StartDate.Date).Days + 1);
        var metrics = new ActivitySummaryMetricsDto(
            totalDays,
            allActivities.Count,
            allActivities.Count(a => a.RsvpEnabled)
        );

        IEnumerable<EventActivity> filtered = allActivities;

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            filtered = filtered.Where(a =>
                a.Title.ToLower().Contains(s) ||
                a.ActivityCode.ToLower().Contains(s) ||
                a.ActivityType.ToLower().Contains(s) ||
                (a.Location != null && a.Location.ToLower().Contains(s)));
        }

        if (!string.IsNullOrWhiteSpace(activityType))
            filtered = filtered.Where(a => a.ActivityType == activityType);

        if (!string.IsNullOrWhiteSpace(status))
            filtered = filtered.Where(a => a.Status == status);

        if (!string.IsNullOrWhiteSpace(picUserId))
        {
            if (!_opaqueId.TryDecode(OpaqueScope.User, picUserId, out var decodedPicId))
                return Ok(new EventActivitiesResponse(new List<EventActivityDto>(), metrics));

            filtered = filtered.Where(a => a.PicUser != null && a.PicUser.Id == decodedPicId);
        }

        var items = filtered.Select(ToDto).ToList();
        return Ok(new EventActivitiesResponse(items, metrics));
    }

    [HttpGet("api/events/{eventId}/activities/participant-options")]
    public async Task<ActionResult<List<ActivityParticipantOptionDto>>> GetParticipantOptions(string eventId)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Event, eventId, out var decodedEventId))
            return NotFound();

        var ev = await _context.Events.FirstOrDefaultAsync(e => e.Id == decodedEventId);
        if (ev == null) return NotFound();

        var resultByContactCode = new Dictionary<string, ActivityParticipantOptionDto>(StringComparer.OrdinalIgnoreCase);

        // 1. Event participants & activity-only guests saved for this event
        var eventParticipants = await _context.EventParticipants
            .Include(p => p.Contact)
            .Where(p => p.EventCode == ev.EventCode
                && p.ContactCode != null
                && (p.InvitationScope == "Full Program"
                    || p.InvitationScope == "Partial Program"
                    || p.InvitationScope == "Dinner Only"
                    || p.InvitationScope == "Others"))
            .OrderBy(p => p.FullName)
            .ToListAsync();

        foreach (var ep in eventParticipants)
        {
            if (ep.Contact == null || string.IsNullOrWhiteSpace(ep.ContactCode)) continue;
            resultByContactCode[ep.ContactCode] = new ActivityParticipantOptionDto(
                _opaqueId.Encode(OpaqueScope.Contact, ep.Contact.Id),
                ep.Contact.ContactCode,
                ep.Contact.FullName,
                ep.Contact.Organization,
                ep.Contact.Profession,
                ep.InvitationScope
            );
        }

        // 2. Guests already linked to any activity in this event (e.g. "Others")
        var activityGuests = await _context.EventActivityParticipants
            .Include(ap => ap.Contact)
            .Include(ap => ap.Activity)
            .Where(ap => ap.Activity.EventCode == ev.EventCode)
            .OrderBy(ap => ap.Contact.FullName)
            .ToListAsync();

        foreach (var ap in activityGuests)
        {
            if (resultByContactCode.ContainsKey(ap.ContactCode)) continue;
            resultByContactCode[ap.ContactCode] = new ActivityParticipantOptionDto(
                _opaqueId.Encode(OpaqueScope.Contact, ap.Contact.Id),
                ap.Contact.ContactCode,
                ap.Contact.FullName,
                ap.Contact.Organization,
                ap.Contact.Profession,
                NormalizeScope(ap.Scope)
            );
        }

        return Ok(resultByContactCode.Values.OrderBy(x => x.FullName).ToList());
    }

    [HttpGet("api/activities/{id}")]
    public async Task<ActionResult<EventActivityDto>> GetActivityDetails(string id)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Activity, id, out var activityId))
            return NotFound();

        var activity = await _context.EventActivities
            .Include(a => a.Event)
            .Include(a => a.PicUser)
            .Include(a => a.Participants)
                .ThenInclude(ap => ap.Contact)
            .FirstOrDefaultAsync(a => a.Id == activityId);

        if (activity == null) return NotFound();
        return Ok(ToDto(activity));
    }

    [HttpPost("api/events/{eventId}/activities")]
    public async Task<ActionResult<EventActivityDto>> CreateActivity(
        string eventId,
        [FromBody] SaveActivityRequest req)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Event, eventId, out var decodedEventId))
            return NotFound();

        var ev = await _context.Events.FirstOrDefaultAsync(e => e.Id == decodedEventId);
        if (ev == null) return NotFound();

        if (string.IsNullOrWhiteSpace(req.Title))
            return BadRequest(new { message = "Activity Name is required." });

        var (picUserCode, picError) = await ResolvePicUserCodeAsync(req.PicUserId);
        if (picError != null) return BadRequest(new { message = picError });

        var activityCode = await _codeGen.GenerateActivityCodeAsync();

        var activity = new EventActivity
        {
            ActivityCode   = activityCode,
            EventCode      = ev.EventCode,
            Title          = req.Title.Trim(),
            ActivityDate   = req.ActivityDate.Date,
            StartTime      = NormalizeTime(req.StartTime, "09:00"),
            EndTime        = NormalizeTime(req.EndTime, "10:00"),
            ActivityType   = string.IsNullOrWhiteSpace(req.ActivityType) ? "Other" : req.ActivityType.Trim(),
            PicUserCode    = picUserCode,
            Status         = string.IsNullOrWhiteSpace(req.Status) ? "Tentative" : req.Status.Trim(),
            Location       = string.IsNullOrWhiteSpace(req.Location) ? null : req.Location.Trim(),
            Address        = string.IsNullOrWhiteSpace(req.Address) ? null : req.Address.Trim(),
            GoogleMapsLink = string.IsNullOrWhiteSpace(req.GoogleMapsLink) ? null : req.GoogleMapsLink.Trim(),
            RsvpEnabled    = req.RsvpEnabled,
            Notes          = string.IsNullOrWhiteSpace(req.Notes) ? null : req.Notes.Trim()
        };

        var participantEntities = await BuildParticipantsAsync(ev.EventCode, activityCode, req.Participants);
        activity.Participants = participantEntities;

        _context.EventActivities.Add(activity);
        await _context.SaveChangesAsync();

        var created = await _context.EventActivities
            .Include(a => a.Event)
            .Include(a => a.PicUser)
            .Include(a => a.Participants)
                .ThenInclude(ap => ap.Contact)
            .FirstAsync(a => a.Id == activity.Id);

        return Ok(ToDto(created));
    }

    [HttpPut("api/activities/{id}")]
    public async Task<ActionResult<EventActivityDto>> UpdateActivity(
        string id,
        [FromBody] SaveActivityRequest req)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Activity, id, out var activityId))
            return NotFound();

        var activity = await _context.EventActivities
            .Include(a => a.Event)
            .Include(a => a.PicUser)
            .Include(a => a.Participants)
                .ThenInclude(ap => ap.Contact)
            .FirstOrDefaultAsync(a => a.Id == activityId);
        if (activity == null) return NotFound();

        if (string.IsNullOrWhiteSpace(req.Title))
            return BadRequest(new { message = "Activity Name is required." });

        var (picUserCode, picError) = await ResolvePicUserCodeAsync(req.PicUserId);
        if (picError != null) return BadRequest(new { message = picError });

        activity.Title          = req.Title.Trim();
        activity.ActivityDate   = req.ActivityDate.Date;
        activity.StartTime      = NormalizeTime(req.StartTime, "09:00");
        activity.EndTime        = NormalizeTime(req.EndTime, "10:00");
        activity.ActivityType   = string.IsNullOrWhiteSpace(req.ActivityType) ? "Other" : req.ActivityType.Trim();
        activity.PicUserCode    = picUserCode;
        activity.Status         = string.IsNullOrWhiteSpace(req.Status) ? "Tentative" : req.Status.Trim();
        activity.Location       = string.IsNullOrWhiteSpace(req.Location) ? null : req.Location.Trim();
        activity.Address        = string.IsNullOrWhiteSpace(req.Address) ? null : req.Address.Trim();
        activity.GoogleMapsLink = string.IsNullOrWhiteSpace(req.GoogleMapsLink) ? null : req.GoogleMapsLink.Trim();
        activity.RsvpEnabled    = req.RsvpEnabled;
        activity.Notes          = string.IsNullOrWhiteSpace(req.Notes) ? null : req.Notes.Trim();

        // Sync activity participants while preserving existing RSVP & invitation state
        var existingByContact = activity.Participants
            .ToDictionary(ap => ap.ContactCode, ap => ap, StringComparer.OrdinalIgnoreCase);

        _context.EventActivityParticipants.RemoveRange(activity.Participants);
        var nextParticipants = await BuildParticipantsAsync(activity.EventCode, activity.ActivityCode, req.Participants, existingByContact);
        foreach (var ap in nextParticipants)
            _context.EventActivityParticipants.Add(ap);

        await _context.SaveChangesAsync();

        var updated = await _context.EventActivities
            .Include(a => a.Event)
            .Include(a => a.PicUser)
            .Include(a => a.Participants)
                .ThenInclude(ap => ap.Contact)
            .FirstAsync(a => a.Id == activity.Id);

        return Ok(ToDto(updated));
    }

    [HttpDelete("api/activities/{id}")]
    public async Task<IActionResult> DeleteActivity(string id)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Activity, id, out var activityId))
            return NotFound();

        var activity = await _context.EventActivities.FindAsync(activityId);
        if (activity == null) return NotFound();

        _context.EventActivities.Remove(activity);
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpGet("api/events/{eventId}/activities/export")]
    public async Task<IActionResult> ExportRundownCsv(string eventId)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Event, eventId, out var decodedEventId))
            return NotFound();

        var ev = await _context.Events.FirstOrDefaultAsync(e => e.Id == decodedEventId);
        if (ev == null) return NotFound();

        var list = await _context.EventActivities
            .Include(a => a.PicUser)
            .Include(a => a.Participants)
            .Where(a => a.EventCode == ev.EventCode)
            .OrderBy(a => a.ActivityDate)
            .ThenBy(a => a.StartTime)
            .ThenBy(a => a.Id)
            .ToListAsync();

        var sb = new StringBuilder();
        sb.AppendLine("Day,Date,StartTime,EndTime,Duration,ActivityCode,Title,ActivityType,Location,GoogleMapsLink,ParticipantsCount,RsvpEnabled,Attending,Pending,PIC,Status,Notes");

        foreach (var a in list)
        {
            var dayNum = (a.ActivityDate.Date - ev.StartDate.Date).Days + 1;
            var dayLabel = dayNum >= 1 ? $"DAY {dayNum:D2}" : "Pre-Event";
            var attending = a.Participants.Count(p => p.RsvpStatus == "Attending");
            var pending = a.Participants.Count(p => p.RsvpStatus == "Pending");

            sb.AppendLine(string.Join(",",
                Csv(dayLabel),
                Csv(a.ActivityDate.ToString("yyyy-MM-dd")),
                Csv(a.StartTime),
                Csv(a.EndTime),
                Csv(ComputeDurationLabel(a.StartTime, a.EndTime)),
                Csv(a.ActivityCode),
                Csv(a.Title),
                Csv(a.ActivityType),
                Csv(a.Location),
                Csv(a.GoogleMapsLink),
                Csv(a.Participants.Count.ToString()),
                Csv(a.RsvpEnabled ? "Yes" : "No"),
                Csv(a.RsvpEnabled ? attending.ToString() : string.Empty),
                Csv(a.RsvpEnabled ? pending.ToString() : string.Empty),
                Csv(a.PicUser?.FullName ?? "Unassigned"),
                Csv(a.Status),
                Csv(a.Notes)
            ));
        }

        return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", $"rundown-{ev.EventCode}.csv");
    }

    [HttpGet("api/events/{eventId}/activities/export-pdf")]
    public async Task<IActionResult> ExportRundownPdf(
        string eventId,
        [FromQuery] string type = "internal",
        [FromQuery] string? date = null)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Event, eventId, out var decodedEventId))
            return NotFound();

        var ev = await _context.Events.FirstOrDefaultAsync(e => e.Id == decodedEventId);
        if (ev == null) return NotFound();

        var list = await _context.EventActivities
            .Include(a => a.PicUser)
            .Include(a => a.Participants)
            .Where(a => a.EventCode == ev.EventCode)
            .OrderBy(a => a.ActivityDate)
            .ThenBy(a => a.StartTime)
            .ThenBy(a => a.Id)
            .ToListAsync();

        var isInternal = !string.Equals(type?.Trim(), "external", StringComparison.OrdinalIgnoreCase);

        DateTime? filterDate = null;
        if (!string.IsNullOrWhiteSpace(date) && DateTime.TryParse(date, out var parsed))
            filterDate = parsed.Date;

        var pdfBytes = RundownPdfBuilder.Build(ev, list, isInternal, filterDate);
        var suffix = isInternal ? "internal" : "external";
        return File(pdfBytes, "application/pdf", $"rundown-{suffix}-{ev.EventCode}.pdf");
    }

    // ---- Helpers ----

    private async Task<(string? PicUserCode, string? Error)> ResolvePicUserCodeAsync(string? picUserId)
    {
        if (string.IsNullOrWhiteSpace(picUserId))
            return (null, null);

        if (!_opaqueId.TryDecode(OpaqueScope.User, picUserId, out var decodedPicId))
            return (null, "Invalid PIC user.");

        var userCode = await _context.Users
            .Where(u => u.Id == decodedPicId)
            .Select(u => u.UserCode)
            .FirstOrDefaultAsync();

        return userCode == null
            ? (null, "Invalid PIC user.")
            : (userCode, null);
    }

    private async Task<List<EventActivityParticipant>> BuildParticipantsAsync(
        string eventCode,
        string activityCode,
        List<ActivityParticipantSelectionItem>? items,
        Dictionary<string, EventActivityParticipant>? existingByContact = null)
    {
        if (items == null || items.Count == 0)
            return new List<EventActivityParticipant>();

        var requestedByContactId = new Dictionary<int, string>();
        foreach (var item in items)
        {
            if (_opaqueId.TryDecode(OpaqueScope.Contact, item.ContactId, out var contactId))
                requestedByContactId[contactId] = NormalizeScope(item.Scope);
        }

        if (requestedByContactId.Count == 0)
            return new List<EventActivityParticipant>();

        var contacts = await _context.Contacts
            .Where(c => requestedByContactId.Keys.Contains(c.Id))
            .Select(c => new { c.Id, c.ContactCode })
            .ToListAsync();

        var eventScopesByContactCode = (await _context.EventParticipants
            .Where(ep => ep.EventCode == eventCode && ep.ContactCode != null
                && (ep.InvitationScope == "Full Program" || ep.InvitationScope == "Partial Program"))
            .Select(ep => new { ep.ContactCode, ep.InvitationScope })
            .ToListAsync())
            .ToDictionary(x => x.ContactCode!, x => x.InvitationScope, StringComparer.OrdinalIgnoreCase);

        var result = new List<EventActivityParticipant>();
        foreach (var c in contacts)
        {
            var scope = eventScopesByContactCode.TryGetValue(c.ContactCode, out var eventScope)
                ? eventScope
                : requestedByContactId[c.Id];

            EventActivityParticipant? prev = null;
            existingByContact?.TryGetValue(c.ContactCode, out prev);

            result.Add(new EventActivityParticipant
            {
                ActivityCode           = activityCode,
                ContactCode            = c.ContactCode,
                Scope                  = scope,
                RsvpStatus             = prev?.RsvpStatus ?? "Pending",
                RsvpToken              = !string.IsNullOrWhiteSpace(prev?.RsvpToken) ? prev.RsvpToken : Guid.NewGuid().ToString("N"),
                IsInvitedRecipient     = prev?.IsInvitedRecipient ?? false,
                InvitationSentAt       = prev?.InvitationSentAt,
                ConfirmedPax           = prev?.ConfirmedPax ?? 0,
                DietaryRequirements    = prev?.DietaryRequirements,
                AdditionalGuestName    = prev?.AdditionalGuestName,
                AdditionalGuestDietary = prev?.AdditionalGuestDietary,
                RespondedAt            = prev?.RespondedAt,
                RespondedBy            = prev?.RespondedBy
            });
        }

        return result;
    }

    private EventActivityDto ToDto(EventActivity a) => ToDto(a, _opaqueId);

    internal static EventActivityDto ToDto(EventActivity a, IOpaqueIdService opaqueId)
    {
        var participants = a.Participants
            .OrderBy(ap => ap.Contact.FullName)
            .Select(ap => new ActivityParticipantDto(
                opaqueId.Encode(OpaqueScope.Contact, ap.Contact.Id),
                ap.Contact.ContactCode,
                ap.Contact.FullName,
                ap.Contact.Organization,
                ap.Contact.Profession,
                NormalizeScope(ap.Scope),
                ap.RsvpStatus,
                ap.IsInvitedRecipient,
                ap.InvitationSentAt.HasValue,
                ap.ConfirmedPax,
                ap.DietaryRequirements,
                ap.AdditionalGuestName,
                ap.AdditionalGuestDietary,
                ap.RespondedAt,
                ap.RsvpToken))
            .ToList();

        var attending = participants.Count(p => p.RsvpStatus == "Attending");
        var pending = participants.Count(p => p.RsvpStatus == "Pending");
        var declined = participants.Count(p => p.RsvpStatus == "Declined");
        var invited = participants.Where(p => p.IsInvitedRecipient).ToList();
        var totalRecipients = invited.Count;
        var sentCount = invited.Count(p => p.InvitationSent);
        var respondedCount = invited.Count(p => p.RsvpStatus is "Attending" or "Declined");
        var confirmedPaxTotal = participants
            .Where(p => p.RsvpStatus == "Attending")
            .Sum(p => p.ConfirmedPax > 0 ? p.ConfirmedPax : 1);
        var expectedPaxTotal = participants.Sum(p =>
            p.RsvpStatus == "Attending"
                ? (p.ConfirmedPax > 0 ? p.ConfirmedPax : 1)
                : (p.RsvpStatus is "Declined" or "Cancelled" ? 0 : 1));
        var picName = a.PicUser?.FullName ?? "Unassigned";

        return new EventActivityDto(
            opaqueId.Encode(OpaqueScope.Activity, a.Id),
            a.ActivityCode,
            opaqueId.Encode(OpaqueScope.Event, a.Event.Id),
            a.Title,
            a.ActivityDate,
            a.StartTime,
            a.EndTime,
            ComputeDurationLabel(a.StartTime, a.EndTime),
            a.ActivityType,
            opaqueId.EncodeNullable(OpaqueScope.User, a.PicUser?.Id),
            picName,
            GetInitials(a.PicUser?.FullName),
            a.Status,
            a.Location,
            a.Address,
            a.GoogleMapsLink,
            a.RsvpEnabled,
            a.Notes,
            participants.Count,
            attending,
            pending,
            declined,
            participants,
            a.InvitationStatus,
            a.InvitationTitle,
            a.RsvpDeadline,
            a.MaxAttendeesPerInvitation,
            a.InvitationArtworkName,
            a.InvitationArtworkUrl,
            a.InvitationMessage,
            totalRecipients,
            sentCount,
            respondedCount,
            confirmedPaxTotal,
            expectedPaxTotal
        );
    }

    private static string NormalizeScope(string? scope)
    {
        if (string.IsNullOrWhiteSpace(scope)) return "Others";
        return AllowedScopes.Contains(scope.Trim())
            ? AllowedScopes.First(s => s.Equals(scope.Trim(), StringComparison.OrdinalIgnoreCase))
            : "Others";
    }

    private static string NormalizeTime(string? time, string fallback) =>
        TimeSpan.TryParse(time, out var ts) ? $"{ts.Hours:D2}:{ts.Minutes:D2}" : fallback;

    private static string ComputeDurationLabel(string startTime, string endTime)
    {
        if (!TimeSpan.TryParse(startTime, out var start) || !TimeSpan.TryParse(endTime, out var end))
            return "-";

        var mins = (int)(end - start).TotalMinutes;
        if (mins < 0) mins += 24 * 60;
        if (mins == 0) return "0m";

        var h = mins / 60;
        var m = mins % 60;
        if (h > 0 && m > 0) return $"{h}h {m}m";
        if (h > 0) return $"{h}h";
        return $"{m}m";
    }

    private static string GetInitials(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName)) return "--";
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 1) return parts[0][..Math.Min(2, parts[0].Length)].ToUpperInvariant();
        return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[^1][0])}";
    }

    private static string Csv(string? val)
    {
        if (string.IsNullOrEmpty(val)) return "\"\"";
        return $"\"{val.Replace("\"", "\"\"")}\"";
    }
}
