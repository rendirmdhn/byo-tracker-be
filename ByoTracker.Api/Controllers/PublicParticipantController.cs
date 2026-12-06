using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ByoTracker.Api.Data;
using ByoTracker.Api.Dtos;
using ByoTracker.Api.Entities;
using ByoTracker.Api.Services;

namespace ByoTracker.Api.Controllers;

[ApiController]
[Route("api/public/participant-form")]
[AllowAnonymous]
public class PublicParticipantController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IIdentityDocumentStorageService _docStorage;
    private readonly IOpaqueIdService _opaqueId;

    public PublicParticipantController(
        AppDbContext context,
        IIdentityDocumentStorageService docStorage,
        IOpaqueIdService opaqueId)
    {
        _context = context;
        _docStorage = docStorage;
        _opaqueId = opaqueId;
    }

    [HttpGet("{token}")]
    public async Task<ActionResult<PublicParticipantFormDto>> GetForm(string token)
    {
        var p = await _context.EventParticipants
            .Include(x => x.Event)
            .Include(x => x.Contact)
            .FirstOrDefaultAsync(x => x.PublicToken == token);
        if (p == null) return NotFound(new { message = "Invalid or expired form link." });

        if (!ParticipantsController.HasPersonalProfile(p) && !string.IsNullOrEmpty(p.ContactCode))
        {
            var prior = await ParticipantsController.FindLatestPersonalProfileAsync(_context, p.ContactCode, p.Id);
            if (prior != null)
            {
                ParticipantsController.CopyPersonalProfile(p, prior);
            }
        }

        return Ok(new PublicParticipantFormDto(
            p.FullName,
            p.Event.EventCode,
            p.Event.Title,
            p.Event.Location,
            p.Event.StartDate,
            p.Event.EndDate,
            p.FirstName,
            p.LastName,
            p.LegalFullName,
            p.Gender,
            p.Nationality,
            p.DateOfBirth,
            p.IdentityDocumentType,
            p.IdentityDocumentName,
            p.IdentityDocumentStorageType,
            p.IdentityDocumentPath,
            p.IdentityDocumentUrl,
            !string.IsNullOrWhiteSpace(p.IdentityDocumentPath) || !string.IsNullOrWhiteSpace(p.IdentityDocumentDriveFileId),
            p.Email,
            p.Whatsapp,
            p.BasedIn,
            p.RequiresInboundTravel,
            p.InboundTravelMode,
            p.DepartureCity,
            p.DepartureAirport,
            p.PreferredArrival,
            p.PreferredArrivalTime,
            p.InboundTravelNotes,
            p.RequiresOutboundTravel,
            p.OutboundTravelMode,
            p.ReturnDestination,
            p.ArrivalAirport,
            p.PreferredDeparture,
            p.PreferredDepartureTime,
            p.OutboundTravelNotes,
            p.TravelPreferences,
            p.RequiresAccommodation,
            p.CheckIn,
            p.CheckOut,
            p.RoomPreference,
            p.AccommodationNotes,
            p.DietaryRestrictions,
            p.AdditionalNotes,
            p.PrivacyAcknowledged
        ));
    }

    [HttpPost("{token}")]
    public async Task<IActionResult> SubmitForm(string token, [FromBody] ParticipantPersonalInfoRequest req)
    {
        var p = await _context.EventParticipants
            .Include(x => x.Event)
            .Include(x => x.Contact)
            .FirstOrDefaultAsync(x => x.PublicToken == token);
        if (p == null) return NotFound(new { message = "Invalid or expired form link." });

        if (!req.PrivacyAcknowledged)
            return BadRequest(new { message = "Please acknowledge the privacy notice." });

        var isUpdate = p.FormSubmittedAt.HasValue || p.DataStatus is "Complete" or "Completed" or "Pending Review";

        ParticipantsController.ApplyPersonalInfo(p, req, setStatusFromFields: false);
        p.DataStatus = "Pending Review";
        p.FormSubmittedAt = DateTime.UtcNow;
        p.FormSubmittedBy = p.FullName;

        var recipientUserCode = p.Event.PicUserCode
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
                EventCode = p.EventCode,
                ParticipantCode = p.ParticipantCode,
                Title = isUpdate ? "Updated Participant Form Submission" : "New Participant Form Submission",
                Message = isUpdate
                    ? $"{p.FullName} updated their participant information for {p.Event.Title}."
                    : $"{p.FullName} has submitted participant information for {p.Event.Title}.",
                TargetUrl = $"/events/{_opaqueId.Encode(OpaqueScope.Event, p.Event.Id)}?tab=participants&participantId={_opaqueId.Encode(OpaqueScope.Participant, p.Id)}",
                IsRead = false
            });
        }

        await _context.SaveChangesAsync();

        return Ok(new { message = "Thank you! Your information has been submitted successfully.", dataStatus = p.DataStatus });
    }

    [HttpPost("{token}/identity-document")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<IActionResult> UploadIdentityDocument(string token, IFormFile file)
    {
        var p = await _context.EventParticipants
            .Include(x => x.Event)
            .Include(x => x.Contact)
            .FirstOrDefaultAsync(x => x.PublicToken == token);
        if (p == null) return NotFound(new { message = "Invalid or expired form link." });

        try
        {
            await ParticipantsController.StageAndReplaceDocumentAsync(_context, _docStorage, p, file);
            await _context.SaveChangesAsync();
            return Ok(new
            {
                identityDocumentName = p.IdentityDocumentName,
                identityDocumentStorageType = p.IdentityDocumentStorageType,
                identityDocumentPath = p.IdentityDocumentPath,
                hasIdentityDocument = true
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("{token}/identity-document")]
    public async Task<IActionResult> DownloadIdentityDocument(string token)
    {
        var p = await _context.EventParticipants.FirstOrDefaultAsync(x => x.PublicToken == token);
        if (p == null) return NotFound(new { message = "Invalid or expired form link." });

        var doc = await _docStorage.OpenDownloadAsync(p);
        if (doc == null) return NotFound(new { message = "Identity document file not found." });

        return File(doc.Value.Stream, doc.Value.ContentType, doc.Value.FileName);
    }
}
