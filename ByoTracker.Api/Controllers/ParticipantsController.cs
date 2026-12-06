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
public class ParticipantsController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly CodeGeneratorService _codeGen;
    private readonly IIdentityDocumentStorageService _docStorage;
    private readonly IOpaqueIdService _opaqueId;

    public ParticipantsController(
        AppDbContext context,
        CodeGeneratorService codeGen,
        IIdentityDocumentStorageService docStorage,
        IOpaqueIdService opaqueId)
    {
        _context = context;
        _codeGen = codeGen;
        _docStorage = docStorage;
        _opaqueId = opaqueId;
    }

    [HttpGet("api/events/{eventId}/participants")]
    public async Task<ActionResult<ParticipantsResponse>> GetParticipants(
        string eventId,
        [FromQuery] string? search,
        [FromQuery] string? eventRole,
        [FromQuery] string? participantStatus,
        [FromQuery] string? fundingType)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Event, eventId, out var decodedEventId))
            return NotFound();

        var baseQuery = _context.EventParticipants
            .Include(p => p.Event)
            .Where(p => p.Event.Id == decodedEventId
                && (p.InvitationScope == "Full Program" || p.InvitationScope == "Partial Program"));
        var allForSummary = await baseQuery.ToListAsync();

        var unrequestedContactCodes = allForSummary
            .Where(p => !string.IsNullOrEmpty(p.ContactCode) && p.DataStatus == "Not Requested" && !HasPersonalProfile(p))
            .Select(p => p.ContactCode!)
            .Distinct()
            .ToList();

        if (unrequestedContactCodes.Count > 0)
        {
            var priorProfileContactCodes = (await _context.EventParticipants
                .Where(x => x.Event.Id != decodedEventId
                    && x.ContactCode != null
                    && unrequestedContactCodes.Contains(x.ContactCode)
                    && (x.FirstName != null || x.LastName != null || x.LegalFullName != null || x.Gender != null || x.Nationality != null || x.IdentityDocumentType != null || x.IdentityDocumentName != null))
                .Select(x => x.ContactCode!)
                .Distinct()
                .ToListAsync()).ToHashSet();

            foreach (var p in allForSummary)
            {
                if (!string.IsNullOrEmpty(p.ContactCode) && p.DataStatus == "Not Requested" && !HasPersonalProfile(p) && priorProfileContactCodes.Contains(p.ContactCode))
                    p.DataStatus = "Incomplete";
            }
        }

        var summary = new ParticipantSummaryDto(
            allForSummary.Count,
            allForSummary.Count(p => p.ParticipantStatus == "Approved to Invite"),
            allForSummary.Count(p => p.ParticipantStatus is "Suggested" or "Contacted" or "Tentative" or "No Response"),
            allForSummary.Count(p => p.ParticipantStatus == "Confirmed"),
            allForSummary.Count(p => p.DataStatus is "Complete" or "Completed")
        );

        var filtered = allForSummary.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.ToLower();
            filtered = filtered.Where(p =>
                p.FullName.ToLower().Contains(s) ||
                (p.Organization != null && p.Organization.ToLower().Contains(s)) ||
                (p.Profession != null && p.Profession.ToLower().Contains(s)));
        }
        if (!string.IsNullOrWhiteSpace(eventRole))
            filtered = filtered.Where(p => p.EventRole == eventRole);
        if (!string.IsNullOrWhiteSpace(participantStatus))
            filtered = filtered.Where(p => p.ParticipantStatus == participantStatus);
        if (!string.IsNullOrWhiteSpace(fundingType))
            filtered = filtered.Where(p => p.FundingType == fundingType);

        var items = filtered
            .OrderBy(p => p.Id)
            .Select(p => new ParticipantListDto(
                _opaqueId.Encode(OpaqueScope.Participant, p.Id),
                p.ParticipantCode,
                _opaqueId.Encode(OpaqueScope.Event, p.Event.Id),
                p.FullName, p.Organization, p.Profession,
                p.EventRole, p.InvitationScope, p.ParticipantStatus,
                p.FundingType, p.DataStatus, p.PublicToken))
            .ToList();

        return Ok(new ParticipantsResponse(items, summary));
    }

    [HttpGet("api/participants/{id}")]
    public async Task<ActionResult<ParticipantDetailDto>> GetParticipant(string id)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Participant, id, out var participantId))
            return NotFound();

        var p = await _context.EventParticipants
            .Include(x => x.Event)
                .ThenInclude(ev => ev.PicUser)
            .Include(x => x.Contact)
            .FirstOrDefaultAsync(x => x.Id == participantId);
        if (p == null) return NotFound();

        if (!HasPersonalProfile(p) && !string.IsNullOrEmpty(p.ContactCode))
        {
            var prior = await FindLatestPersonalProfileAsync(_context, p.ContactCode, p.Id);
            if (prior != null)
            {
                CopyPersonalProfile(p, prior);
                if (p.DataStatus == "Not Requested")
                    p.DataStatus = "Incomplete";
            }
        }

        return Ok(ToDetailDto(p));
    }

    [HttpPost("api/events/{eventId}/participants/from-contacts")]
    public async Task<ActionResult<List<ParticipantListDto>>> AddFromContacts(
        string eventId,
        [FromBody] AddParticipantsFromContactsRequest req)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Event, eventId, out var decodedEventId))
            return NotFound();

        var ev = await _context.Events.FirstOrDefaultAsync(e => e.Id == decodedEventId);
        if (ev == null) return NotFound();

        var decodedContactIds = new HashSet<int>();
        foreach (var token in req.ContactIds)
        {
            if (_opaqueId.TryDecode(OpaqueScope.Contact, token, out var contactId))
                decodedContactIds.Add(contactId);
        }

        var existingContactCodes = (await _context.EventParticipants
            .Where(p => p.EventCode == ev.EventCode && p.ContactCode != null)
            .Select(p => p.ContactCode!)
            .ToListAsync()).ToHashSet();

        var contacts = decodedContactIds.Count == 0
            ? new List<Contact>()
            : await _context.Contacts
                .Where(c => decodedContactIds.Contains(c.Id) && !existingContactCodes.Contains(c.ContactCode))
                .ToListAsync();

        var added = new List<EventParticipant>();
        foreach (var c in contacts)
        {
            var p = new EventParticipant
            {
                ParticipantCode = await _codeGen.GenerateParticipantCodeAsync(),
                EventCode       = ev.EventCode,
                ContactCode     = c.ContactCode,
                FullName        = c.FullName,
                Organization    = c.Organization,
                Profession      = c.Profession,
                Email           = c.Email,
                Whatsapp        = c.Whatsapp,
                BasedIn         = c.BasedIn,
                EventRole         = req.EventRole,
                InvitationScope   = req.InvitationScope,
                ApprovalStatus    = "Pending",
                ParticipantStatus = req.ParticipantStatus,
                FundingType       = req.FundingType,
                DataStatus        = "Not Requested",
                PublicToken       = Guid.NewGuid().ToString("N")
            };

            var prior = await FindLatestPersonalProfileAsync(_context, c.ContactCode);
            if (prior != null)
            {
                CopyPersonalProfile(p, prior);
                p.DataStatus = "Incomplete";
            }

            _context.EventParticipants.Add(p);
            added.Add(p);
        }

        await _context.SaveChangesAsync();

        var encodedEventId = _opaqueId.Encode(OpaqueScope.Event, ev.Id);
        return Ok(added.Select(p => new ParticipantListDto(
            _opaqueId.Encode(OpaqueScope.Participant, p.Id),
            p.ParticipantCode, encodedEventId, p.FullName, p.Organization, p.Profession,
            p.EventRole, p.InvitationScope, p.ParticipantStatus,
            p.FundingType, p.DataStatus, p.PublicToken)).ToList());
    }

    [HttpPost("api/events/{eventId}/participants/create-new")]
    public async Task<ActionResult<ParticipantDetailDto>> CreateNewParticipant(
        string eventId,
        [FromBody] CreateNewParticipantRequest req)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Event, eventId, out var decodedEventId))
            return NotFound();

        var ev = await _context.Events
            .Include(e => e.PicUser)
            .FirstOrDefaultAsync(e => e.Id == decodedEventId);
        if (ev == null) return NotFound();

        // Always save to Contact Directory so every participant has a ContactCode
        var contact = new Contact
        {
            ContactCode  = await _codeGen.GenerateContactCodeAsync(),
            FullName     = req.FullName,
            Organization = req.Organization,
            Profession   = req.Profession,
            Email        = req.Email,
            Whatsapp     = req.Whatsapp,
            BasedIn      = req.BasedIn
        };
        _context.Contacts.Add(contact);
        await _context.SaveChangesAsync();

        var participant = new EventParticipant
        {
            ParticipantCode = await _codeGen.GenerateParticipantCodeAsync(),
            EventCode       = ev.EventCode,
            ContactCode     = contact.ContactCode,
            FullName        = req.FullName,
            Organization    = req.Organization,
            Profession      = req.Profession,
            Email           = req.Email,
            Whatsapp        = req.Whatsapp,
            BasedIn         = req.BasedIn,
            EventRole         = req.EventRole,
            InvitationScope   = req.InvitationScope,
            ApprovalStatus    = "Pending",
            ParticipantStatus = req.ParticipantStatus,
            FundingType       = req.FundingType,
            DataStatus        = "Not Requested",
            PublicToken       = Guid.NewGuid().ToString("N")
        };

        _context.EventParticipants.Add(participant);
        await _context.SaveChangesAsync();

        participant.Event = ev;
        participant.Contact = contact;

        return Ok(ToDetailDto(participant));
    }

    [HttpPut("api/participants/{id}")]
    public async Task<ActionResult<ParticipantDetailDto>> UpdateParticipant(
        string id,
        [FromBody] UpdateParticipantRequest req)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Participant, id, out var participantId))
            return NotFound();

        var p = await _context.EventParticipants
            .Include(x => x.Event)
                .ThenInclude(ev => ev.PicUser)
            .Include(x => x.Contact)
            .FirstOrDefaultAsync(x => x.Id == participantId);
        if (p == null) return NotFound();

        p.EventRole         = req.EventRole;
        p.InvitationScope   = req.InvitationScope;
        p.ParticipantStatus = req.ParticipantStatus;
        p.FundingType       = req.FundingType;
        p.CoverageDetails   = req.CoverageDetails;

        await _context.SaveChangesAsync();
        return Ok(ToDetailDto(p));
    }

    [HttpPost("api/participants/{id}/request-form")]
    public async Task<ActionResult<ParticipantDetailDto>> RequestForm(string id)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Participant, id, out var participantId))
            return NotFound();

        var p = await _context.EventParticipants
            .Include(x => x.Event)
                .ThenInclude(ev => ev.PicUser)
            .Include(x => x.Contact)
            .FirstOrDefaultAsync(x => x.Id == participantId);
        if (p == null) return NotFound();

        if (p.DataStatus == "Not Requested")
        {
            p.DataStatus = "Awaiting Submission";
            await _context.SaveChangesAsync();
        }

        return Ok(ToDetailDto(p));
    }

    [HttpPut("api/participants/{id}/personal-info")]
    public async Task<ActionResult<ParticipantDetailDto>> UpdatePersonalInfo(
        string id,
        [FromBody] ParticipantPersonalInfoRequest req)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Participant, id, out var participantId))
            return NotFound();

        var p = await _context.EventParticipants
            .Include(x => x.Event)
                .ThenInclude(ev => ev.PicUser)
            .Include(x => x.Contact)
            .FirstOrDefaultAsync(x => x.Id == participantId);
        if (p == null) return NotFound();

        ApplyPersonalInfo(p, req, setStatusFromFields: true);
        await _context.SaveChangesAsync();
        return Ok(ToDetailDto(p));
    }

    [HttpPost("api/participants/{id}/approve-info")]
    public async Task<ActionResult<ParticipantDetailDto>> ApprovePersonalInfo(
        string id,
        [FromBody] ParticipantPersonalInfoRequest? req)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Participant, id, out var participantId))
            return NotFound();

        var p = await _context.EventParticipants
            .Include(x => x.Event)
                .ThenInclude(ev => ev.PicUser)
            .Include(x => x.Contact)
            .FirstOrDefaultAsync(x => x.Id == participantId);
        if (p == null) return NotFound();

        var currentUserCode = User.GetUserCode();
        if (!string.IsNullOrEmpty(p.Event.PicUserCode) && p.Event.PicUserCode != currentUserCode)
        {
            return StatusCode(403, new { message = $"Only Event PIC ({p.Event.PicUser?.FullName ?? "assigned PIC"}) can approve participant information." });
        }

        if (req != null)
        {
            ApplyPersonalInfo(p, req, setStatusFromFields: false);
        }

        if (p.IdentityDocumentStorageType == "Staging" && !string.IsNullOrWhiteSpace(p.IdentityDocumentPath))
        {
            var committed = await _docStorage.CommitApprovedDocumentAsync(
                p.IdentityDocumentPath,
                p.IdentityDocumentName ?? Path.GetFileName(p.IdentityDocumentPath),
                p.IdentityDocumentContentType ?? "application/octet-stream");

            p.IdentityDocumentStorageType = committed.StorageType;
            p.IdentityDocumentPath        = committed.StoredPath;
            p.IdentityDocumentDriveFileId = committed.DriveFileId;
            p.IdentityDocumentUrl         = committed.DriveUrl;
        }

        p.DataStatus = "Complete";

        var relatedNotifications = await _context.Notifications
            .Where(n => n.ParticipantCode == p.ParticipantCode && !n.IsRead)
            .ToListAsync();
        foreach (var n in relatedNotifications)
        {
            n.IsRead = true;
            n.ReadAt = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync();
        return Ok(ToDetailDto(p));
    }

    [HttpPost("api/participants/{id}/identity-document")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<ActionResult<ParticipantDetailDto>> UploadIdentityDocument(string id, IFormFile file)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Participant, id, out var participantId))
            return NotFound();

        var p = await _context.EventParticipants
            .Include(x => x.Event)
                .ThenInclude(ev => ev.PicUser)
            .Include(x => x.Contact)
            .FirstOrDefaultAsync(x => x.Id == participantId);
        if (p == null) return NotFound();

        try
        {
            await StageAndReplaceDocumentAsync(_context, _docStorage, p, file);

            // If participant record is already Complete (admin editing an approved record), commit directly to Drive/Approved storage
            if (p.DataStatus is "Complete" or "Completed" && !string.IsNullOrWhiteSpace(p.IdentityDocumentPath))
            {
                var committed = await _docStorage.CommitApprovedDocumentAsync(
                    p.IdentityDocumentPath,
                    p.IdentityDocumentName ?? Path.GetFileName(p.IdentityDocumentPath),
                    p.IdentityDocumentContentType ?? "application/octet-stream");

                p.IdentityDocumentStorageType = committed.StorageType;
                p.IdentityDocumentPath        = committed.StoredPath;
                p.IdentityDocumentDriveFileId = committed.DriveFileId;
                p.IdentityDocumentUrl         = committed.DriveUrl;
            }

            await _context.SaveChangesAsync();
            return Ok(ToDetailDto(p));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("api/participants/{id}/identity-document")]
    public async Task<IActionResult> DownloadIdentityDocument(string id)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Participant, id, out var participantId))
            return NotFound();

        var p = await _context.EventParticipants.FirstOrDefaultAsync(x => x.Id == participantId);
        if (p == null) return NotFound();

        var doc = await _docStorage.OpenDownloadAsync(p);
        if (doc == null) return NotFound(new { message = "Identity document file not found." });

        return File(doc.Value.Stream, doc.Value.ContentType, doc.Value.FileName);
    }

    [HttpDelete("api/participants/{id}")]
    public async Task<IActionResult> DeleteParticipant(string id)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Participant, id, out var participantId))
            return NotFound();

        var p = await _context.EventParticipants.FindAsync(participantId);
        if (p == null) return NotFound();

        var notifications = await _context.Notifications
            .Where(n => n.ParticipantCode == p.ParticipantCode)
            .ToListAsync();
        if (notifications.Any())
            _context.Notifications.RemoveRange(notifications);

        _context.EventParticipants.Remove(p);
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpGet("api/events/{eventId}/participants/export")]
    public async Task<IActionResult> ExportCsv(string eventId)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Event, eventId, out var decodedEventId))
            return NotFound();

        var ev = await _context.Events.FirstOrDefaultAsync(e => e.Id == decodedEventId);
        if (ev == null) return NotFound();

        var list = await _context.EventParticipants
            .Where(p => p.Event.Id == decodedEventId
                && (p.InvitationScope == "Full Program" || p.InvitationScope == "Partial Program"))
            .OrderBy(p => p.Id)
            .ToListAsync();

        var sb = new StringBuilder();
        sb.AppendLine("ParticipantCode,FullName,Organization,Profession,Email,Whatsapp,BasedIn,EventRole,Scope,ParticipantStatus,FundingType,DataStatus");
        foreach (var p in list)
        {
            sb.AppendLine(string.Join(",",
                Csv(p.ParticipantCode), Csv(p.FullName), Csv(p.Organization), Csv(p.Profession),
                Csv(p.Email), Csv(p.Whatsapp), Csv(p.BasedIn), Csv(p.EventRole),
                Csv(p.InvitationScope), Csv(p.ParticipantStatus),
                Csv(p.FundingType), Csv(p.DataStatus)));
        }

        return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", $"participants-{ev.EventCode}.csv");
    }

    private static string? Clean(string? val) =>
        string.IsNullOrWhiteSpace(val) ? null : val.Trim();

    internal static void ApplyPersonalInfo(EventParticipant p, ParticipantPersonalInfoRequest req, bool setStatusFromFields = true)
    {
        var first = Clean(req.FirstName);
        var last = Clean(req.LastName);
        var explicitLegal = Clean(req.LegalFullName);
        var combined = string.Join(" ", new[] { first, last }.Where(s => !string.IsNullOrEmpty(s)));

        p.FirstName            = first;
        p.LastName             = last;
        p.LegalFullName        = explicitLegal ?? (string.IsNullOrEmpty(combined) ? null : combined);
        p.Gender               = Clean(req.Gender);
        p.Nationality          = Clean(req.Nationality);
        p.DateOfBirth          = req.DateOfBirth;
        p.IdentityDocumentType = Clean(req.IdentityDocumentType);
        if (string.IsNullOrWhiteSpace(p.IdentityDocumentStorageType) && !string.IsNullOrWhiteSpace(req.IdentityDocumentName))
            p.IdentityDocumentName = req.IdentityDocumentName.Trim();

        // Contact info (also synced back to master Contacts Directory if linked)
        p.Email    = Clean(req.Email);
        p.Whatsapp = Clean(req.Whatsapp);
        p.BasedIn  = Clean(req.BasedIn);
        if (p.Contact != null)
        {
            p.Contact.Email    = p.Email;
            p.Contact.Whatsapp = p.Whatsapp;
            p.Contact.BasedIn  = p.BasedIn;
        }

        // Travel - Inbound (clear fields when No)
        p.RequiresInboundTravel = req.RequiresInboundTravel;
        if (req.RequiresInboundTravel)
        {
            p.InboundTravelMode    = Clean(req.InboundTravelMode);
            p.DepartureCity        = Clean(req.DepartureCity);
            p.DepartureAirport     = Clean(req.DepartureAirport);
            p.PreferredArrival     = req.PreferredArrival;
            p.PreferredArrivalTime = Clean(req.PreferredArrivalTime);
            p.InboundTravelNotes   = Clean(req.InboundTravelNotes);
        }
        else
        {
            p.InboundTravelMode    = null;
            p.DepartureCity        = null;
            p.DepartureAirport     = null;
            p.PreferredArrival     = null;
            p.PreferredArrivalTime = null;
            p.InboundTravelNotes   = null;
        }

        // Travel - Outbound (clear fields when No)
        p.RequiresOutboundTravel = req.RequiresOutboundTravel;
        if (req.RequiresOutboundTravel)
        {
            p.OutboundTravelMode     = Clean(req.OutboundTravelMode);
            p.ReturnDestination      = Clean(req.ReturnDestination);
            p.ArrivalAirport         = Clean(req.ArrivalAirport);
            p.PreferredDeparture     = req.PreferredDeparture;
            p.PreferredDepartureTime = Clean(req.PreferredDepartureTime);
            p.OutboundTravelNotes    = Clean(req.OutboundTravelNotes);
        }
        else
        {
            p.OutboundTravelMode     = null;
            p.ReturnDestination      = null;
            p.ArrivalAirport         = null;
            p.PreferredDeparture     = null;
            p.PreferredDepartureTime = null;
            p.OutboundTravelNotes    = null;
        }

        p.TravelPreferences = null;

        // Accommodation (clear fields when No)
        p.RequiresAccommodation = req.RequiresAccommodation;
        if (req.RequiresAccommodation)
        {
            p.CheckIn            = req.CheckIn;
            p.CheckOut           = req.CheckOut;
            p.RoomPreference     = Clean(req.RoomPreference);
            p.AccommodationNotes = Clean(req.AccommodationNotes);
        }
        else
        {
            p.CheckIn            = null;
            p.CheckOut           = null;
            p.RoomPreference     = null;
            p.AccommodationNotes = null;
        }

        p.DietaryRestrictions = Clean(req.DietaryRestrictions);
        p.AdditionalNotes     = Clean(req.AdditionalNotes);
        p.PrivacyAcknowledged = req.PrivacyAcknowledged;

        if (setStatusFromFields)
        {
            if (p.DataStatus == "Pending Review")
            {
                // Preserve Pending Review when Branding edits fields before final approval
            }
            else if (p.DataStatus is "Complete" or "Completed")
            {
                p.DataStatus = "Complete";
            }
            else
            {
                p.DataStatus = "Incomplete";
            }
        }
    }

    internal static bool HasPersonalProfile(EventParticipant p) =>
        !string.IsNullOrWhiteSpace(p.FirstName) ||
        !string.IsNullOrWhiteSpace(p.LastName) ||
        !string.IsNullOrWhiteSpace(p.LegalFullName) ||
        !string.IsNullOrWhiteSpace(p.Gender) ||
        !string.IsNullOrWhiteSpace(p.Nationality) ||
        !string.IsNullOrWhiteSpace(p.IdentityDocumentType) ||
        !string.IsNullOrWhiteSpace(p.IdentityDocumentName);

    internal static async Task<EventParticipant?> FindLatestPersonalProfileAsync(
        AppDbContext db,
        string contactCode,
        int? excludeParticipantId = null)
    {
        return await db.EventParticipants
            .Where(x => x.ContactCode == contactCode
                && (!excludeParticipantId.HasValue || x.Id != excludeParticipantId.Value)
                && (x.FirstName != null || x.LastName != null || x.LegalFullName != null || x.Gender != null || x.Nationality != null || x.IdentityDocumentType != null || x.IdentityDocumentName != null))
            .OrderByDescending(x => x.DataStatus == "Complete" || x.DataStatus == "Completed")
            .ThenByDescending(x => x.FormSubmittedAt)
            .ThenByDescending(x => x.Id)
            .FirstOrDefaultAsync();
    }

    internal static async Task StageAndReplaceDocumentAsync(
        AppDbContext db,
        IIdentityDocumentStorageService docStorage,
        EventParticipant p,
        IFormFile file,
        CancellationToken ct = default)
    {
        string? contactCode = p.ContactCode;

        var oldStorageType = p.IdentityDocumentStorageType;
        var oldPath        = p.IdentityDocumentPath;
        var oldDriveId     = p.IdentityDocumentDriveFileId;

        var contactName = !string.IsNullOrWhiteSpace(p.LegalFullName) ? p.LegalFullName : p.FullName;
        var saved = await docStorage.SaveStagingAsync(file, contactCode, p.ParticipantCode, contactName, ct);

        p.IdentityDocumentName        = saved.FormattedFileName;
        p.IdentityDocumentStorageType = "Staging";
        p.IdentityDocumentPath        = saved.StagingRelativePath;
        p.IdentityDocumentContentType = saved.ContentType;
        p.IdentityDocumentDriveFileId = null;
        p.IdentityDocumentUrl         = null;

        if (!string.IsNullOrWhiteSpace(oldPath) && oldStorageType is "Staging" or "Local")
        {
            var sharedLocal = await db.EventParticipants.AnyAsync(
                x => x.Id != p.Id && x.IdentityDocumentStorageType == oldStorageType && x.IdentityDocumentPath == oldPath, ct);
            if (!sharedLocal)
                await docStorage.DeleteStagingOrLocalAsync(oldStorageType, oldPath, ct);
        }

        if (oldStorageType == "GoogleDrive" && !string.IsNullOrWhiteSpace(oldDriveId))
        {
            var sharedDrive = await db.EventParticipants.AnyAsync(
                x => x.Id != p.Id && x.IdentityDocumentDriveFileId == oldDriveId, ct);
            if (!sharedDrive)
                await docStorage.TrashDriveFileAsync(oldDriveId, ct);
        }
    }

    internal static void CopyPersonalProfile(EventParticipant target, EventParticipant source)
    {
        // Only Contact Info + Personal & Booking Information carry over across events;
        // Travel, Accommodation, Dietary, and Other Needs remain event-specific.
        target.FirstName                   = source.FirstName;
        target.LastName                    = source.LastName;
        target.LegalFullName               = source.LegalFullName;
        target.Gender                      = source.Gender;
        target.Nationality                 = source.Nationality;
        target.DateOfBirth                 = source.DateOfBirth;
        target.IdentityDocumentType        = source.IdentityDocumentType;
        target.IdentityDocumentName        = source.IdentityDocumentName;
        target.IdentityDocumentStorageType = source.IdentityDocumentStorageType;
        target.IdentityDocumentPath        = source.IdentityDocumentPath;
        target.IdentityDocumentDriveFileId = source.IdentityDocumentDriveFileId;
        target.IdentityDocumentUrl         = source.IdentityDocumentUrl;
        target.IdentityDocumentContentType = source.IdentityDocumentContentType;
        if (string.IsNullOrWhiteSpace(target.Email) && !string.IsNullOrWhiteSpace(source.Email))
            target.Email = source.Email;
        if (string.IsNullOrWhiteSpace(target.Whatsapp) && !string.IsNullOrWhiteSpace(source.Whatsapp))
            target.Whatsapp = source.Whatsapp;
        if (string.IsNullOrWhiteSpace(target.BasedIn) && !string.IsNullOrWhiteSpace(source.BasedIn))
            target.BasedIn = source.BasedIn;
    }

    private static string Csv(string? val)
    {
        if (string.IsNullOrEmpty(val)) return "\"\"";
        return $"\"{val.Replace("\"", "\"\"")}\"";
    }

    private ParticipantDetailDto ToDetailDto(EventParticipant p) => new(
        _opaqueId.Encode(OpaqueScope.Participant, p.Id),
        p.ParticipantCode,
        _opaqueId.Encode(OpaqueScope.Event, p.Event.Id),
        _opaqueId.EncodeNullable(OpaqueScope.Contact, p.Contact?.Id),
        p.FullName, p.Organization, p.Profession, p.Email, p.Whatsapp, p.BasedIn,
        p.EventRole, p.InvitationScope, p.ParticipantStatus, p.FundingType,
        p.CoverageDetails, p.DataStatus, p.PublicToken,
        p.FormSubmittedAt, p.FormSubmittedBy,
        _opaqueId.EncodeNullable(OpaqueScope.User, p.Event?.PicUser?.Id),
        p.Event?.PicUser?.UserCode, p.Event?.PicUser?.FullName ?? "Unassigned",
        p.FirstName, p.LastName, p.LegalFullName, p.Gender, p.Nationality, p.DateOfBirth,
        p.IdentityDocumentType,
        p.IdentityDocumentName,
        p.IdentityDocumentStorageType,
        p.IdentityDocumentPath,
        p.IdentityDocumentUrl,
        !string.IsNullOrWhiteSpace(p.IdentityDocumentPath) || !string.IsNullOrWhiteSpace(p.IdentityDocumentDriveFileId),
        p.RequiresInboundTravel, p.InboundTravelMode, p.DepartureCity, p.DepartureAirport, p.PreferredArrival, p.PreferredArrivalTime, p.InboundTravelNotes,
        p.RequiresOutboundTravel, p.OutboundTravelMode, p.ReturnDestination, p.ArrivalAirport, p.PreferredDeparture, p.PreferredDepartureTime, p.OutboundTravelNotes,
        p.TravelPreferences,
        p.RequiresAccommodation, p.CheckIn, p.CheckOut, p.RoomPreference, p.AccommodationNotes,
        p.DietaryRestrictions, p.AdditionalNotes, p.PrivacyAcknowledged);
}
