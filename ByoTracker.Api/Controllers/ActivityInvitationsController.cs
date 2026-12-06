using System.Text;
using System.Text.RegularExpressions;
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
public class ActivityInvitationsController : ControllerBase
{
    private static readonly Dictionary<string, string> AllowedImageTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".webp"] = "image/webp",
    };

    private static readonly HashSet<string> AllowedRsvpStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Pending",
        "Attending",
        "Declined",
        "Cancelled"
    };

    private readonly AppDbContext _context;
    private readonly IOpaqueIdService _opaqueId;
    private readonly IConfiguration _config;
    private readonly IWebHostEnvironment _env;

    public ActivityInvitationsController(
        AppDbContext context,
        IOpaqueIdService opaqueId,
        IConfiguration config,
        IWebHostEnvironment env)
    {
        _context = context;
        _opaqueId = opaqueId;
        _config = config;
        _env = env;
    }

    [HttpPut("api/activities/{id}/invitation")]
    public async Task<ActionResult<EventActivityDto>> SaveInvitation(
        string id,
        [FromBody] SaveActivityInvitationRequest req)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Activity, id, out var activityId))
            return NotFound();

        var activity = await LoadActivityQuery().FirstOrDefaultAsync(a => a.Id == activityId);
        if (activity == null) return NotFound();

        if (string.IsNullOrWhiteSpace(req.InvitationTitle))
            return BadRequest(new { message = "Invitation Title is required." });

        var maxPax = req.MaxAttendeesPerInvitation >= 2 ? 2 : 1;

        var selectedContactIds = new HashSet<int>();
        foreach (var token in req.RecipientContactIds ?? new List<string>())
        {
            if (_opaqueId.TryDecode(OpaqueScope.Contact, token, out var cid))
                selectedContactIds.Add(cid);
        }

        if (req.Publish && selectedContactIds.Count == 0)
            return BadRequest(new { message = "Please select at least 1 recipient to generate invitations." });

        activity.InvitationTitle = req.InvitationTitle.Trim();
        activity.RsvpDeadline = req.RsvpDeadline?.Date;
        activity.MaxAttendeesPerInvitation = maxPax;
        activity.InvitationMessage = string.IsNullOrWhiteSpace(req.InvitationMessage) ? null : req.InvitationMessage.Trim();

        if (req.Publish)
        {
            activity.InvitationStatus = "Active";
            activity.RsvpEnabled = true;
        }
        else if (activity.InvitationStatus == "Not Prepared")
        {
            activity.InvitationStatus = "Draft";
        }

        foreach (var ap in activity.Participants)
        {
            if (string.IsNullOrWhiteSpace(ap.RsvpToken))
                ap.RsvpToken = Guid.NewGuid().ToString("N");

            var selected = selectedContactIds.Contains(ap.Contact.Id);
            ap.IsInvitedRecipient = selected;
        }

        await _context.SaveChangesAsync();

        var updated = await LoadActivityQuery().FirstAsync(a => a.Id == activity.Id);
        return Ok(ActivitiesController.ToDto(updated, _opaqueId));
    }

    [HttpPost("api/activities/{id}/invitation/artwork")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<ActionResult<EventActivityDto>> UploadArtwork(string id, IFormFile? file)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Activity, id, out var activityId))
            return NotFound();

        if (file == null || file.Length == 0)
            return BadRequest(new { message = "Artwork image file is required." });

        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrEmpty(ext) || !AllowedImageTypes.TryGetValue(ext, out _))
            return BadRequest(new { message = "Only JPG, PNG, or WEBP artwork images are supported." });

        var activity = await LoadActivityQuery().FirstOrDefaultAsync(a => a.Id == activityId);
        if (activity == null) return NotFound();

        DeleteLocalArtwork(activity.InvitationArtworkPath);

        var eventFolder = $"{SanitizeSegment(activity.Event.EventCode, "EV", 20)}_{SanitizeSegment(activity.Event.Title, "Event", 40)}";
        var actFolder = $"{SanitizeSegment(activity.ActivityCode, "ACT", 20)}_{SanitizeSegment(activity.Title, "Activity", 40)}";
        var invSubFolder = _config["GoogleDrive:ActivityInvitationsFolder"] ?? "Activity-Invitations";

        var relDir = Path.Combine(eventFolder, actFolder, invSubFolder);
        var absDir = Path.Combine(GetLocalRootDirectory(), relDir);
        Directory.CreateDirectory(absDir);

        var safeFileName = $"{DateTime.UtcNow:yyyyMMddHHmmss}_{SanitizeSegment(Path.GetFileNameWithoutExtension(file.FileName), "artwork", 50)}{ext.ToLowerInvariant()}";
        var absPath = Path.Combine(absDir, safeFileName);
        var relPath = Path.Combine(relDir, safeFileName).Replace('\\', '/');

        await using (var fs = new FileStream(absPath, FileMode.Create, FileAccess.Write))
        {
            await file.CopyToAsync(fs);
        }

        activity.InvitationArtworkName = file.FileName;
        activity.InvitationArtworkStorageType = "Local";
        activity.InvitationArtworkPath = relPath;
        activity.InvitationArtworkUrl = $"/api/activities/{id}/invitation/artwork";

        await _context.SaveChangesAsync();

        var updated = await LoadActivityQuery().FirstAsync(a => a.Id == activity.Id);
        return Ok(ActivitiesController.ToDto(updated, _opaqueId));
    }

    [HttpGet("api/activities/{id}/invitation/artwork")]
    [AllowAnonymous]
    public async Task<IActionResult> GetArtwork(string id)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Activity, id, out var activityId))
            return NotFound();

        var activity = await _context.EventActivities.AsNoTracking().FirstOrDefaultAsync(a => a.Id == activityId);
        if (activity == null || string.IsNullOrWhiteSpace(activity.InvitationArtworkPath))
            return NotFound();

        var fullPath = Path.Combine(
            GetLocalRootDirectory(),
            activity.InvitationArtworkPath.Replace('/', Path.DirectorySeparatorChar));
        if (!System.IO.File.Exists(fullPath))
            return NotFound();

        var ext = Path.GetExtension(fullPath);
        var contentType = AllowedImageTypes.TryGetValue(ext, out var ct) ? ct : "application/octet-stream";
        return PhysicalFile(fullPath, contentType);
    }

    [HttpDelete("api/activities/{id}/invitation/artwork")]
    public async Task<ActionResult<EventActivityDto>> DeleteArtwork(string id)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Activity, id, out var activityId))
            return NotFound();

        var activity = await LoadActivityQuery().FirstOrDefaultAsync(a => a.Id == activityId);
        if (activity == null) return NotFound();

        DeleteLocalArtwork(activity.InvitationArtworkPath);
        activity.InvitationArtworkName = null;
        activity.InvitationArtworkStorageType = null;
        activity.InvitationArtworkPath = null;
        activity.InvitationArtworkUrl = null;
        activity.InvitationArtworkDriveFileId = null;

        await _context.SaveChangesAsync();

        var updated = await LoadActivityQuery().FirstAsync(a => a.Id == activity.Id);
        return Ok(ActivitiesController.ToDto(updated, _opaqueId));
    }

    [HttpPost("api/activities/{id}/recipients/{contactId}/mark-sent")]
    public async Task<ActionResult<EventActivityDto>> MarkRecipientSent(string id, string contactId)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Activity, id, out var activityId) ||
            !_opaqueId.TryDecode(OpaqueScope.Contact, contactId, out var decodedContactId))
            return NotFound();

        var activity = await LoadActivityQuery().FirstOrDefaultAsync(a => a.Id == activityId);
        if (activity == null) return NotFound();

        var recipient = activity.Participants.FirstOrDefault(p => p.Contact.Id == decodedContactId);
        if (recipient == null) return NotFound();

        recipient.IsInvitedRecipient = true;
        recipient.InvitationSentAt ??= DateTime.UtcNow;
        if (string.IsNullOrWhiteSpace(recipient.RsvpToken))
            recipient.RsvpToken = Guid.NewGuid().ToString("N");

        await _context.SaveChangesAsync();

        var updated = await LoadActivityQuery().FirstAsync(a => a.Id == activity.Id);
        return Ok(ActivitiesController.ToDto(updated, _opaqueId));
    }

    [HttpPut("api/activities/{id}/recipients/{contactId}/rsvp")]
    public async Task<ActionResult<EventActivityDto>> UpdateRecipientRsvp(
        string id,
        string contactId,
        [FromBody] UpdateActivityRsvpRequest req)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Activity, id, out var activityId) ||
            !_opaqueId.TryDecode(OpaqueScope.Contact, contactId, out var decodedContactId))
            return NotFound();

        var activity = await LoadActivityQuery().FirstOrDefaultAsync(a => a.Id == activityId);
        if (activity == null) return NotFound();

        var recipient = activity.Participants.FirstOrDefault(p => p.Contact.Id == decodedContactId);
        if (recipient == null) return NotFound();

        if (req.Reset)
        {
            recipient.RsvpStatus = "Pending";
            recipient.ConfirmedPax = 0;
            recipient.DietaryRequirements = null;
            recipient.AdditionalGuestName = null;
            recipient.AdditionalGuestDietary = null;
            recipient.RespondedAt = null;
            recipient.RespondedBy = null;
        }
        else
        {
            var rawStatus = (req.RsvpStatus ?? string.Empty).Trim();
            if (!AllowedRsvpStatuses.Contains(rawStatus))
                return BadRequest(new { message = "Invalid RSVP status." });

            var normalizedStatus = AllowedRsvpStatuses.First(
                s => s.Equals(rawStatus, StringComparison.OrdinalIgnoreCase));

            var pax = normalizedStatus == "Attending"
                ? Math.Clamp(req.ConfirmedPax <= 0 ? 1 : req.ConfirmedPax, 1, 2)
                : 0;

            if (normalizedStatus == "Attending" && pax > 1 && string.IsNullOrWhiteSpace(req.AdditionalGuestName))
                return BadRequest(new { message = "Additional Guest Name is required for 2 pax attendance." });

            recipient.IsInvitedRecipient = true;
            recipient.InvitationSentAt ??= DateTime.UtcNow;
            recipient.RsvpStatus = normalizedStatus;
            recipient.ConfirmedPax = pax;
            recipient.DietaryRequirements = TrimOrNull(req.DietaryRequirements);
            recipient.AdditionalGuestName = pax > 1 ? TrimOrNull(req.AdditionalGuestName) : null;
            recipient.AdditionalGuestDietary = pax > 1 ? TrimOrNull(req.AdditionalGuestDietary) : null;

            if (normalizedStatus == "Pending")
            {
                recipient.RespondedAt = null;
                recipient.RespondedBy = null;
            }
            else
            {
                recipient.RespondedAt = DateTime.UtcNow;
                recipient.RespondedBy = User.GetUserCode() ?? "TEAM";
            }
        }

        await _context.SaveChangesAsync();

        var updated = await LoadActivityQuery().FirstAsync(a => a.Id == activity.Id);
        return Ok(ActivitiesController.ToDto(updated, _opaqueId));
    }

    [HttpGet("api/activities/{id}/guest-list/export")]
    public async Task<IActionResult> ExportGuestListCsv(string id)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Activity, id, out var activityId))
            return NotFound();

        var activity = await LoadActivityQuery().FirstOrDefaultAsync(a => a.Id == activityId);
        if (activity == null) return NotFound();

        var recipients = activity.Participants.Any(p => p.IsInvitedRecipient)
            ? activity.Participants.Where(p => p.IsInvitedRecipient).OrderBy(p => p.Contact.FullName).ToList()
            : activity.Participants.OrderBy(p => p.Contact.FullName).ToList();

        var sb = new StringBuilder();
        sb.AppendLine("ActivityCode,ActivityTitle,GuestName,Organization,Profession,Email,Whatsapp,Scope,InvitationState,RsvpStatus,ConfirmedPax,PrimaryDietary,AdditionalGuestName,AdditionalGuestDietary,RespondedAt");
        foreach (var r in recipients)
        {
            var invState = r.RsvpStatus == "Pending"
                ? (r.InvitationSentAt.HasValue ? "Awaiting RSVP" : "Not Sent")
                : "Sent";

            sb.AppendLine(string.Join(",",
                Csv(activity.ActivityCode),
                Csv(activity.Title),
                Csv(r.Contact.FullName),
                Csv(r.Contact.Organization),
                Csv(r.Contact.Profession),
                Csv(r.Contact.Email),
                Csv(r.Contact.Whatsapp),
                Csv(r.Scope),
                Csv(invState),
                Csv(r.RsvpStatus),
                Csv(r.ConfirmedPax.ToString()),
                Csv(r.DietaryRequirements),
                Csv(r.AdditionalGuestName),
                Csv(r.AdditionalGuestDietary),
                Csv(r.RespondedAt?.ToString("yyyy-MM-dd HH:mm"))));
        }

        return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", $"guest-list-{activity.ActivityCode}.csv");
    }

    // ---- Helpers ----

    private IQueryable<EventActivity> LoadActivityQuery() =>
        _context.EventActivities
            .Include(a => a.Event)
            .Include(a => a.PicUser)
            .Include(a => a.Participants)
                .ThenInclude(ap => ap.Contact);

    private string GetLocalRootDirectory()
    {
        var rel = _config["DocumentStorage:ActivityInvitationsLocalPath"] ?? "Storage/ActivityInvitations";
        return Path.IsPathRooted(rel) ? rel : Path.Combine(_env.ContentRootPath, rel);
    }

    private void DeleteLocalArtwork(string? relPath)
    {
        if (string.IsNullOrWhiteSpace(relPath)) return;
        try
        {
            var fullPath = Path.Combine(
                GetLocalRootDirectory(),
                relPath.Replace('/', Path.DirectorySeparatorChar));
            if (System.IO.File.Exists(fullPath))
                System.IO.File.Delete(fullPath);
        }
        catch
        {
            // best-effort cleanup
        }
    }

    private static string? TrimOrNull(string? val) =>
        string.IsNullOrWhiteSpace(val) ? null : val.Trim();

    private static string SanitizeSegment(string? input, string fallback, int maxLen)
    {
        if (string.IsNullOrWhiteSpace(input)) return fallback;
        var cleaned = Regex.Replace(input.Trim(), @"[^a-zA-Z0-9\-_]+", "-").Trim('-');
        if (string.IsNullOrEmpty(cleaned)) return fallback;
        return cleaned.Length > maxLen ? cleaned[..maxLen].TrimEnd('-') : cleaned;
    }

    private static string Csv(string? val)
    {
        if (string.IsNullOrEmpty(val)) return "\"\"";
        return $"\"{val.Replace("\"", "\"\"")}\"";
    }
}
