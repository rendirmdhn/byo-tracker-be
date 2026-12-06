using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ByoTracker.Api.Controllers;
using ByoTracker.Api.Data;
using ByoTracker.Api.Dtos;
using ByoTracker.Api.Entities;
using ByoTracker.Api.Services;
using Xunit;

namespace ByoTracker.Tests;

public class ParticipantStatusPhase1Tests
{
    private sealed class StubIdentityDocStorage : IIdentityDocumentStorageService
    {
        public Task<StagingSaveResult> SaveStagingAsync(
            IFormFile file, string? contactCode, string participantCode, string contactName, CancellationToken ct = default)
            => Task.FromResult(new StagingSaveResult(file.FileName, "Staging/stub.pdf", "application/pdf"));

        public Task<IdentityDocumentCommitResult> CommitApprovedDocumentAsync(
            string stagingRelativePath, string formattedFileName, string contentType, CancellationToken ct = default)
            => Task.FromResult(new IdentityDocumentCommitResult("Local", "Approved/stub.pdf", null, null));

        public Task<(Stream Stream, string FileName, string ContentType)?> OpenDownloadAsync(
            EventParticipant participant, CancellationToken ct = default)
            => Task.FromResult<(Stream, string, string)?>(null);

        public Task DeleteStagingOrLocalAsync(string? storageType, string? storedPath, CancellationToken ct = default)
            => Task.CompletedTask;

        public Task TrashDriveFileAsync(string? driveFileId, CancellationToken ct = default)
            => Task.CompletedTask;
    }

    private static AppDbContext CreateDbContext(string name)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(name)
            .Options;
        return new AppDbContext(options);
    }

    private static IOpaqueIdService CreateOpaque()
    {
        var cfg = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "BYO-Tracker-Test-Super-Secret-Key-At-Least-32-Chars!",
            })
            .Build();
        return new OpaqueIdService(cfg);
    }

    [Fact]
    public async Task ParticipantDataStatusLifecycle_NotRequested_AwaitingSubmission_Incomplete_PendingReview_Complete()
    {
        await using var db = CreateDbContext(nameof(ParticipantDataStatusLifecycle_NotRequested_AwaitingSubmission_Incomplete_PendingReview_Complete));
        var opaque = CreateOpaque();
        var storage = new StubIdentityDocStorage();

        var role = new Role { RoleCode = "RL-ID0001", Name = "Super Admin", Status = "Active" };
        var pic = new User { UserCode = "BYO-0001", FullName = "PIC Admin", Email = "pic@byo.local", PasswordHash = "x", RoleCode = role.RoleCode, Status = "Active" };
        var ev = new Event { EventCode = "PR-ID0001", Title = "AWF 2027", StartDate = DateTime.UtcNow, EndDate = DateTime.UtcNow.AddDays(2), PicUserCode = pic.UserCode, Status = "Ongoing" };
        db.Roles.Add(role);
        db.Users.Add(pic);
        db.Events.Add(ev);
        await db.SaveChangesAsync();

        var ctrl = new ParticipantsController(db, new CodeGeneratorService(db), storage, opaque)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("userCode", pic.UserCode) }, "TestAuth"))
                }
            }
        };
        var publicCtrl = new PublicParticipantController(db, storage, opaque);

        // 1. Newly created participant starts as "Not Requested" with ParticipantStatus
        var eventToken = opaque.Encode(OpaqueScope.Event, ev.Id);
        var createdRes = await ctrl.CreateNewParticipant(eventToken, new CreateNewParticipantRequest(
            FullName: "Ary Indra",
            Organization: "Studio Aboday",
            Profession: "Architect",
            Email: "ary@aboday.com",
            Whatsapp: null,
            BasedIn: "Jakarta",
            EventRole: "Speaker",
            InvitationScope: "Full Program",
            ParticipantStatus: "Confirmed",
            FundingType: "Full-Funded",
            SaveToContactsDirectory: true));

        var okCreated = Assert.IsType<OkObjectResult>(createdRes.Result);
        var detail = Assert.IsType<ParticipantDetailDto>(okCreated.Value);
        Assert.Equal("Confirmed", detail.ParticipantStatus);
        Assert.Equal("Not Requested", detail.DataStatus);

        // 2. Request form (Copy Form Link) moves "Not Requested" -> "Awaiting Submission"
        var reqFormRes = await ctrl.RequestForm(detail.Id);
        var okReq = Assert.IsType<OkObjectResult>(reqFormRes.Result);
        var awaitingDetail = Assert.IsType<ParticipantDetailDto>(okReq.Value);
        Assert.Equal("Awaiting Submission", awaitingDetail.DataStatus);

        // 3. Manual draft save moves "Awaiting Submission" -> "Incomplete" even when fields are filled
        var draftRes = await ctrl.UpdatePersonalInfo(detail.Id, new ParticipantPersonalInfoRequest(
            FirstName: "Ary",
            LastName: "Indra",
            LegalFullName: null,
            Nationality: "Indonesia",
            DateOfBirth: null,
            IdentityDocumentName: null,
            Email: null,
            Whatsapp: null,
            DepartureCity: "Jakarta",
            ReturnDestination: null,
            PreferredArrival: null,
            PreferredDeparture: null,
            TravelPreferences: null,
            CheckIn: null,
            CheckOut: null,
            RoomPreference: null,
            DietaryRestrictions: null,
            AdditionalNotes: null,
            PrivacyAcknowledged: true));
        var okDraft = Assert.IsType<OkObjectResult>(draftRes.Result);
        var draftDetail = Assert.IsType<ParticipantDetailDto>(okDraft.Value);
        Assert.Equal("Incomplete", draftDetail.DataStatus);

        // Request form must NOT downgrade "Incomplete" back to "Awaiting Submission"
        var reqAgainRes = await ctrl.RequestForm(detail.Id);
        var okReqAgain = Assert.IsType<OkObjectResult>(reqAgainRes.Result);
        Assert.Equal("Incomplete", Assert.IsType<ParticipantDetailDto>(okReqAgain.Value).DataStatus);

        // 4. Shareable form submission moves status -> "Pending Review"
        var submitRes = await publicCtrl.SubmitForm(detail.PublicToken, new ParticipantPersonalInfoRequest(
            FirstName: "Ary",
            LastName: "Indra",
            LegalFullName: null,
            Nationality: "Indonesia",
            DateOfBirth: null,
            IdentityDocumentName: null,
            Email: "ary@aboday.com",
            Whatsapp: null,
            DepartureCity: "Jakarta",
            ReturnDestination: "Jakarta",
            PreferredArrival: null,
            PreferredDeparture: null,
            TravelPreferences: null,
            CheckIn: null,
            CheckOut: null,
            RoomPreference: "Single Room",
            DietaryRestrictions: "None",
            AdditionalNotes: null,
            PrivacyAcknowledged: true));
        Assert.IsType<OkObjectResult>(submitRes);

        var listAfterSubmit = Assert.IsType<OkObjectResult>((await ctrl.GetParticipants(eventToken, null, null, "Confirmed", null)).Result);
        var participantsPayload = Assert.IsType<ParticipantsResponse>(listAfterSubmit.Value);
        Assert.Single(participantsPayload.Items);
        Assert.Equal("Pending Review", participantsPayload.Items[0].DataStatus);

        // 5. Approve with optional fields -> DataStatus becomes "Complete" and summary counts it
        var approveRes = await ctrl.ApprovePersonalInfo(detail.Id, new ParticipantPersonalInfoRequest(
            FirstName: "Ary",
            LastName: "Indra",
            LegalFullName: "Ary Indra",
            Nationality: "Indonesia",
            DateOfBirth: null,
            IdentityDocumentName: null,
            Email: null,
            Whatsapp: null,
            DepartureCity: "Jakarta",
            ReturnDestination: "Jakarta",
            PreferredArrival: null,
            PreferredDeparture: null,
            TravelPreferences: null,
            CheckIn: null,
            CheckOut: null,
            RoomPreference: "Single Bed",
            DietaryRestrictions: "None",
            AdditionalNotes: null,
            PrivacyAcknowledged: true,
            RequiresInboundTravel: true,
            InboundTravelMode: "Flight",
            RequiresOutboundTravel: true,
            OutboundTravelMode: "Flight",
            RequiresAccommodation: true));
        var okApprove = Assert.IsType<OkObjectResult>(approveRes.Result);
        var approvedDetail = Assert.IsType<ParticipantDetailDto>(okApprove.Value);
        Assert.Equal("Complete", approvedDetail.DataStatus);

        var summaryRes = Assert.IsType<OkObjectResult>((await ctrl.GetParticipants(eventToken, null, null, null, null)).Result);
        var finalList = Assert.IsType<ParticipantsResponse>(summaryRes.Value);
        Assert.Equal(1, finalList.Summary.Confirmed);
        Assert.Equal(1, finalList.Summary.CompleteDataCount);
    }

    [Fact]
    public async Task UpdateParticipant_UpdatesParticipantStatus_AndExportUsesParticipantStatusHeader()
    {
        await using var db = CreateDbContext(nameof(UpdateParticipant_UpdatesParticipantStatus_AndExportUsesParticipantStatusHeader));
        var opaque = CreateOpaque();
        var storage = new StubIdentityDocStorage();

        var ev = new Event { EventCode = "PR-ID0001", Title = "AWF 2027", StartDate = DateTime.UtcNow, EndDate = DateTime.UtcNow.AddDays(1), Status = "Ongoing" };
        db.Events.Add(ev);
        db.EventParticipants.Add(new EventParticipant
        {
            ParticipantCode = "PRT-0001",
            EventCode = ev.EventCode,
            FullName = "Robin Hartanto",
            InvitationScope = "Full Program",
            ParticipantStatus = "Suggested",
            DataStatus = "Not Requested",
            PublicToken = "tok-robin"
        });
        await db.SaveChangesAsync();

        var pEntity = await db.EventParticipants.FirstAsync();
        var ctrl = new ParticipantsController(db, new CodeGeneratorService(db), storage, opaque);

        var updated = await ctrl.UpdateParticipant(
            opaque.Encode(OpaqueScope.Participant, pEntity.Id),
            new UpdateParticipantRequest("Speaker", "Full Program", "Approved to Invite", "Full-Funded", null));

        var ok = Assert.IsType<OkObjectResult>(updated.Result);
        var dto = Assert.IsType<ParticipantDetailDto>(ok.Value);
        Assert.Equal("Approved to Invite", dto.ParticipantStatus);

        var csvRes = await ctrl.ExportCsv(opaque.Encode(OpaqueScope.Event, ev.Id));
        var fileRes = Assert.IsType<FileContentResult>(csvRes);
        var csv = System.Text.Encoding.UTF8.GetString(fileRes.FileContents);
        Assert.Contains("ParticipantStatus", csv);
        Assert.DoesNotContain("RsvpStatus", csv);
        Assert.Contains("Approved to Invite", csv);
    }
}
