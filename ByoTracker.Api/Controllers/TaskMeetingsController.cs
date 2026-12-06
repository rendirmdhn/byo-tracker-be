using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ByoTracker.Api.Data;
using ByoTracker.Api.Dtos;
using ByoTracker.Api.Entities;
using ByoTracker.Api.Services;

namespace ByoTracker.Api.Controllers;

[ApiController]
[Authorize]
public class TaskMeetingsController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly CodeGeneratorService _codeGen;
    private readonly IOpaqueIdService _opaqueId;
    private readonly ITaskDocumentStorageService _docStorage;
    private readonly IGoogleCalendarService _calendar;

    public TaskMeetingsController(
        AppDbContext context,
        CodeGeneratorService codeGen,
        IOpaqueIdService opaqueId,
        ITaskDocumentStorageService docStorage,
        IGoogleCalendarService calendar)
    {
        _context = context;
        _codeGen = codeGen;
        _opaqueId = opaqueId;
        _docStorage = docStorage;
        _calendar = calendar;
    }

    [HttpPost("api/tasks/{taskId}/meetings")]
    [Authorize(Policy = "Menu:events")]
    public async Task<ActionResult<TaskMeetingDto>> CreateMeeting(
        string taskId,
        [FromBody] SaveTaskMeetingRequest req)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Task, taskId, out var decodedTaskId))
            return NotFound();

        var task = await _context.EventTasks
            .Include(t => t.Event)
            .FirstOrDefaultAsync(t => t.Id == decodedTaskId);
        if (task == null) return NotFound();

        if (string.IsNullOrWhiteSpace(req.Title))
            return BadRequest(new { message = "Meeting Title is required." });

        var meetingCode = await _codeGen.GenerateMeetingCodeAsync();
        var meetingType = NormalizeMeetingType(req.MeetingType);
        var startTime = NormalizeTimeOrNull(req.StartTime);
        var endTime = NormalizeTimeOrNull(req.EndTime);
        var status = req.MeetingDate.HasValue && startTime != null && endTime != null
            ? "Scheduled"
            : "Not Scheduled";

        var meeting = new TaskMeeting
        {
            MeetingCode        = meetingCode,
            TaskCode           = task.TaskCode,
            Title              = req.Title.Trim(),
            MeetingDate        = req.MeetingDate?.Date,
            StartTime          = startTime,
            EndTime            = endTime,
            Timezone           = string.IsNullOrWhiteSpace(req.Timezone) ? "Asia/Jakarta (WIB)" : req.Timezone.Trim(),
            MeetingType        = meetingType,
            Status             = status,
            GenerateGoogleMeet = meetingType is "Online" or "Hybrid" && req.GenerateGoogleMeet,
            GoogleMeetLink     = meetingType is "Online" or "Hybrid" ? TrimOrNull(req.GoogleMeetLink) : null,
            LocationName       = meetingType is "Offline" or "Hybrid" ? TrimOrNull(req.LocationName) : null,
            VenueAddress       = meetingType is "Offline" or "Hybrid" ? TrimOrNull(req.VenueAddress) : null,
            GoogleMapsLink     = meetingType is "Offline" or "Hybrid" ? TrimOrNull(req.GoogleMapsLink) : null,
            Agenda             = TrimOrNull(req.Agenda)
        };

        meeting.Attendees = await BuildAttendeesAsync(meetingCode, req.Attendees);

        _context.TaskMeetings.Add(meeting);
        task.RequiresMeeting = true;
        task.ModifiedDate = DateTime.UtcNow;
        task.ModifiedBy = User.GetUserCode() ?? "SYSTEM";

        await _context.SaveChangesAsync();

        var created = await LoadMeetingQuery().FirstAsync(m => m.Id == meeting.Id);
        var syncWarning = await SyncMeetingWithCalendarAsync(created, task.Event);
        return Ok(ToMeetingDto(created, _opaqueId, syncWarning));
    }

    [HttpPut("api/task-meetings/{meetingId}")]
    [Authorize(Policy = "Menu:events")]
    public async Task<ActionResult<TaskMeetingDto>> UpdateMeeting(
        string meetingId,
        [FromBody] SaveTaskMeetingRequest req)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.TaskMeeting, meetingId, out var decodedId))
            return NotFound();

        var meeting = await LoadMeetingQuery().FirstOrDefaultAsync(m => m.Id == decodedId);
        if (meeting == null) return NotFound();

        if (string.IsNullOrWhiteSpace(req.Title))
            return BadRequest(new { message = "Meeting Title is required." });

        var meetingType = NormalizeMeetingType(req.MeetingType);
        var startTime = NormalizeTimeOrNull(req.StartTime);
        var endTime = NormalizeTimeOrNull(req.EndTime);

        meeting.Title              = req.Title.Trim();
        meeting.MeetingDate        = req.MeetingDate?.Date;
        meeting.StartTime          = startTime;
        meeting.EndTime            = endTime;
        meeting.Timezone           = string.IsNullOrWhiteSpace(req.Timezone) ? "Asia/Jakarta (WIB)" : req.Timezone.Trim();
        meeting.MeetingType        = meetingType;
        meeting.GenerateGoogleMeet = meetingType is "Online" or "Hybrid" && req.GenerateGoogleMeet;
        meeting.GoogleMeetLink     = meetingType is "Online" or "Hybrid" ? TrimOrNull(req.GoogleMeetLink) : null;
        meeting.LocationName       = meetingType is "Offline" or "Hybrid" ? TrimOrNull(req.LocationName) : null;
        meeting.VenueAddress       = meetingType is "Offline" or "Hybrid" ? TrimOrNull(req.VenueAddress) : null;
        meeting.GoogleMapsLink     = meetingType is "Offline" or "Hybrid" ? TrimOrNull(req.GoogleMapsLink) : null;
        meeting.Agenda             = TrimOrNull(req.Agenda);

        if (meeting.Status != "Completed")
        {
            meeting.Status = meeting.MeetingDate.HasValue && startTime != null && endTime != null
                ? "Scheduled"
                : "Not Scheduled";
        }

        _context.TaskMeetingAttendees.RemoveRange(meeting.Attendees);
        var nextAttendees = await BuildAttendeesAsync(meeting.MeetingCode, req.Attendees);
        foreach (var att in nextAttendees)
            _context.TaskMeetingAttendees.Add(att);

        meeting.Task.ModifiedDate = DateTime.UtcNow;
        meeting.Task.ModifiedBy = User.GetUserCode() ?? "SYSTEM";
        await _context.SaveChangesAsync();

        var updated = await LoadMeetingQuery().FirstAsync(m => m.Id == meeting.Id);
        var syncWarning = await SyncMeetingWithCalendarAsync(updated, updated.Task.Event);
        return Ok(ToMeetingDto(updated, _opaqueId, syncWarning));
    }

    [HttpPost("api/task-meetings/{meetingId}/complete")]
    [RequestSizeLimit(25 * 1024 * 1024)]
    public async Task<ActionResult<TaskMeetingDto>> CompleteMeeting(
        string meetingId,
        [FromForm] string outcome,
        [FromForm] string? supportingDocLink,
        [FromForm] string? supportingDocTitle,
        IFormFile? file)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.TaskMeeting, meetingId, out var decodedId))
            return NotFound();

        if (string.IsNullOrWhiteSpace(outcome))
            return BadRequest(new { message = "Meeting Outcome is required." });

        var meeting = await _context.TaskMeetings
            .Include(m => m.Task)
                .ThenInclude(t => t.Event)
            .Include(m => m.SupportingAttachments)
            .FirstOrDefaultAsync(m => m.Id == decodedId);
        if (meeting == null) return NotFound();

        if (file != null && file.Length > 0)
        {
            try
            {
                var saved = await _docStorage.SaveLocalAsync(
                    file,
                    meeting.Task.Event,
                    meeting.Task,
                    "MeetingSupportingDoc");

                var attachment = new TaskAttachment
                {
                    AttachmentCode  = await _codeGen.GenerateAttachmentCodeAsync(),
                    TaskCode        = meeting.TaskCode,
                    MeetingCode     = meeting.MeetingCode,
                    Category        = "MeetingSupportingDoc",
                    Title           = string.IsNullOrWhiteSpace(supportingDocTitle)
                        ? Path.GetFileNameWithoutExtension(file.FileName)
                        : supportingDocTitle.Trim(),
                    FileName        = saved.FileName,
                    ContentType     = saved.ContentType,
                    FileSizeBytes   = saved.FileSizeBytes,
                    StorageType     = saved.StorageType,
                    StoredPath      = saved.StoredPath,
                    DriveFolderPath = saved.DriveFolderPath
                };
                _context.TaskAttachments.Add(attachment);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        meeting.Outcome = outcome.Trim();
        meeting.SupportingDocLink = TrimOrNull(supportingDocLink);
        meeting.Status = "Completed";
        meeting.Task.ModifiedDate = DateTime.UtcNow;
        meeting.Task.ModifiedBy = User.GetUserCode() ?? "SYSTEM";

        await _context.SaveChangesAsync();

        var updated = await LoadMeetingQuery().FirstAsync(m => m.Id == meeting.Id);
        return Ok(ToMeetingDto(updated, _opaqueId));
    }

    [HttpPut("api/task-meetings/{meetingId}/outcome")]
    public async Task<ActionResult<TaskMeetingDto>> UpdateOutcome(
        string meetingId,
        [FromBody] UpdateMeetingOutcomeRequest req)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.TaskMeeting, meetingId, out var decodedId))
            return NotFound();

        if (string.IsNullOrWhiteSpace(req.Outcome))
            return BadRequest(new { message = "Meeting Outcome is required." });

        var meeting = await LoadMeetingQuery().FirstOrDefaultAsync(m => m.Id == decodedId);
        if (meeting == null) return NotFound();

        meeting.Outcome = req.Outcome.Trim();
        if (req.SupportingDocLink != null)
            meeting.SupportingDocLink = TrimOrNull(req.SupportingDocLink);

        meeting.Task.ModifiedDate = DateTime.UtcNow;
        meeting.Task.ModifiedBy = User.GetUserCode() ?? "SYSTEM";
        await _context.SaveChangesAsync();

        return Ok(ToMeetingDto(meeting, _opaqueId));
    }

    [HttpDelete("api/task-meetings/{meetingId}")]
    [Authorize(Policy = "Menu:events")]
    public async Task<IActionResult> DeleteMeeting(string meetingId)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.TaskMeeting, meetingId, out var decodedId))
            return NotFound();

        var meeting = await _context.TaskMeetings
            .Include(m => m.SupportingAttachments)
            .Include(m => m.Task)
            .FirstOrDefaultAsync(m => m.Id == decodedId);
        if (meeting == null) return NotFound();

        if (!string.IsNullOrWhiteSpace(meeting.GoogleCalendarEventId))
        {
            var userCode = User.GetUserCode();
            var organizer = !string.IsNullOrWhiteSpace(userCode)
                ? await _context.Users.FirstOrDefaultAsync(u => u.UserCode == userCode)
                : null;
            if (organizer != null)
                await _calendar.DeleteMeetingEventAsync(organizer, meeting.GoogleCalendarEventId);
        }

        foreach (var att in meeting.SupportingAttachments)
        {
            await _docStorage.DeleteLocalAsync(att.StoredPath);
            _context.TaskAttachments.Remove(att);
        }

        _context.TaskMeetings.Remove(meeting);
        meeting.Task.ModifiedDate = DateTime.UtcNow;
        meeting.Task.ModifiedBy = User.GetUserCode() ?? "SYSTEM";
        await _context.SaveChangesAsync();
        return NoContent();
    }

    // ---- Helpers ----

    private async Task<string?> SyncMeetingWithCalendarAsync(TaskMeeting meeting, Event? ev)
    {
        var userCode = User.GetUserCode();
        if (string.IsNullOrWhiteSpace(userCode)) return null;

        var organizer = await _context.Users.FirstOrDefaultAsync(u => u.UserCode == userCode);
        if (organizer == null) return null;

        if (meeting.Status != "Scheduled")
        {
            if (!string.IsNullOrWhiteSpace(meeting.GoogleCalendarEventId))
            {
                await _calendar.DeleteMeetingEventAsync(organizer, meeting.GoogleCalendarEventId);
                meeting.GoogleCalendarEventId = null;
                await _context.SaveChangesAsync();
            }
            return null;
        }

        var sync = await _calendar.UpsertMeetingEventAsync(organizer, meeting, ev);
        var changed = false;
        if (!string.IsNullOrWhiteSpace(sync.EventId) && meeting.GoogleCalendarEventId != sync.EventId)
        {
            meeting.GoogleCalendarEventId = sync.EventId;
            changed = true;
        }
        if (!string.IsNullOrWhiteSpace(sync.MeetLink) && meeting.GoogleMeetLink != sync.MeetLink)
        {
            meeting.GoogleMeetLink = sync.MeetLink;
            changed = true;
        }
        if (changed)
            await _context.SaveChangesAsync();

        return sync.Warning;
    }

    private IQueryable<TaskMeeting> LoadMeetingQuery() =>
        _context.TaskMeetings
            .Include(m => m.Task)
                .ThenInclude(t => t.Event)
            .Include(m => m.Attendees)
                .ThenInclude(a => a.User)
            .Include(m => m.Attendees)
                .ThenInclude(a => a.Contact)
            .Include(m => m.SupportingAttachments);

    private async Task<List<TaskMeetingAttendee>> BuildAttendeesAsync(
        string meetingCode,
        List<SaveTaskMeetingAttendeeItem>? items)
    {
        var result = new List<TaskMeetingAttendee>();
        if (items == null || items.Count == 0) return result;

        var userIds = new List<int>();
        var contactIds = new List<int>();

        foreach (var item in items)
        {
            if (item.AttendeeType == "User" && _opaqueId.TryDecode(OpaqueScope.User, item.UserId, out var uid))
                userIds.Add(uid);
            else if (item.AttendeeType == "Contact" && _opaqueId.TryDecode(OpaqueScope.Contact, item.ContactId, out var cid))
                contactIds.Add(cid);
        }

        var usersById = userIds.Count > 0
            ? await _context.Users.Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id)
            : new Dictionary<int, User>();
        var contactsById = contactIds.Count > 0
            ? await _context.Contacts.Where(c => contactIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id)
            : new Dictionary<int, Contact>();

        var seenEmails = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in items)
        {
            if (item.AttendeeType == "User" &&
                _opaqueId.TryDecode(OpaqueScope.User, item.UserId, out var uid) &&
                usersById.TryGetValue(uid, out var u))
            {
                if (!seenEmails.Add(u.Email)) continue;
                result.Add(new TaskMeetingAttendee
                {
                    MeetingCode  = meetingCode,
                    AttendeeType = "User",
                    UserCode     = u.UserCode,
                    DisplayName  = u.FullName,
                    Email        = u.Email
                });
            }
            else if (item.AttendeeType == "Contact" &&
                _opaqueId.TryDecode(OpaqueScope.Contact, item.ContactId, out var cid) &&
                contactsById.TryGetValue(cid, out var c))
            {
                var email = c.Email?.Trim() ?? string.Empty;
                var dedupeKey = !string.IsNullOrEmpty(email) ? email : c.ContactCode;
                if (!seenEmails.Add(dedupeKey)) continue;
                result.Add(new TaskMeetingAttendee
                {
                    MeetingCode  = meetingCode,
                    AttendeeType = "Contact",
                    ContactCode  = c.ContactCode,
                    DisplayName  = c.FullName,
                    Email        = email
                });
            }
            else if (!string.IsNullOrWhiteSpace(item.Email))
            {
                var email = item.Email.Trim();
                if (!seenEmails.Add(email)) continue;
                result.Add(new TaskMeetingAttendee
                {
                    MeetingCode  = meetingCode,
                    AttendeeType = "External",
                    DisplayName  = string.IsNullOrWhiteSpace(item.DisplayName) ? email : item.DisplayName.Trim(),
                    Email        = email
                });
            }
        }

        return result;
    }

    internal static TaskAttachmentDto ToAttachmentDto(TaskAttachment a, IOpaqueIdService opaqueId) => new(
        opaqueId.Encode(OpaqueScope.TaskAttachment, a.Id),
        a.AttachmentCode,
        a.Category,
        a.Title,
        a.FileName,
        a.ContentType,
        a.FileSizeBytes,
        a.StorageType,
        a.StoredPath,
        a.DriveFolderPath,
        a.DriveUrl,
        a.CreatedDate
    );

    internal static TaskMeetingDto ToMeetingDto(
        TaskMeeting m,
        IOpaqueIdService opaqueId,
        string? calendarSyncWarning = null) => new(
        opaqueId.Encode(OpaqueScope.TaskMeeting, m.Id),
        m.MeetingCode,
        m.Title,
        m.MeetingDate,
        m.StartTime,
        m.EndTime,
        m.Timezone,
        m.MeetingType,
        m.Status,
        m.GenerateGoogleMeet,
        m.GoogleMeetLink,
        m.LocationName,
        m.VenueAddress,
        m.GoogleMapsLink,
        m.Agenda,
        m.Outcome,
        m.SupportingDocLink,
        m.Attendees
            .OrderBy(a => a.DisplayName)
            .Select(a => new TaskMeetingAttendeeDto(
                a.AttendeeType,
                opaqueId.EncodeNullable(OpaqueScope.User, a.User?.Id),
                opaqueId.EncodeNullable(OpaqueScope.Contact, a.Contact?.Id),
                a.DisplayName,
                a.Email))
            .ToList(),
        m.SupportingAttachments
            .OrderByDescending(a => a.CreatedDate)
            .Select(a => ToAttachmentDto(a, opaqueId))
            .ToList(),
        m.GoogleCalendarEventId,
        calendarSyncWarning
    );

    private static string NormalizeMeetingType(string? type) => type switch
    {
        "Offline" => "Offline",
        "Hybrid" => "Hybrid",
        _ => "Online",
    };

    private static string? NormalizeTimeOrNull(string? time) =>
        !string.IsNullOrWhiteSpace(time) && TimeSpan.TryParse(time, out var ts)
            ? $"{ts.Hours:D2}:{ts.Minutes:D2}"
            : null;

    private static string? TrimOrNull(string? val) =>
        string.IsNullOrWhiteSpace(val) ? null : val.Trim();
}
