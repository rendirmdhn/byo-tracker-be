using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ByoTracker.Api.Controllers;
using ByoTracker.Api.Data;
using ByoTracker.Api.Dtos;
using ByoTracker.Api.Entities;
using ByoTracker.Api.Services;
using Xunit;

namespace ByoTracker.Tests;

public class Phase2Tests
{
    private sealed class FakeIdentityDocumentStorageService : IIdentityDocumentStorageService
    {
        public readonly Dictionary<string, byte[]> Staging = new();
        public readonly Dictionary<string, (string FileName, byte[] Bytes)> Approved = new();
        public readonly List<string> TrashedDriveIds = new();
        public int NextDriveSeq = 1;

        public Task<StagingSaveResult> SaveStagingAsync(
            IFormFile file, string? contactCode, string participantCode, string contactName, CancellationToken ct = default)
        {
            var formatted = IdentityDocumentStorageService.BuildFormattedFileName(
                contactCode, participantCode, contactName, file.FileName);
            using var ms = new MemoryStream();
            file.CopyTo(ms);
            Staging[formatted] = ms.ToArray();
            return Task.FromResult(new StagingSaveResult(formatted, formatted, "application/pdf"));
        }

        public Task<IdentityDocumentCommitResult> CommitApprovedDocumentAsync(
            string stagingRelativePath, string fileName, string contentType, CancellationToken ct = default)
        {
            var bytes = Staging.TryGetValue(stagingRelativePath, out var b) ? b : Array.Empty<byte>();
            Staging.Remove(stagingRelativePath);
            var driveId = $"drv-{NextDriveSeq++}";
            Approved[driveId] = (fileName, bytes);
            return Task.FromResult(new IdentityDocumentCommitResult(
                "GoogleDrive",
                $"BYO-Living-Tracker/Contacts-Directory/{fileName}",
                driveId,
                $"https://drive.google.com/file/d/{driveId}/view"));
        }

        public Task<(Stream Stream, string FileName, string ContentType)?> OpenDownloadAsync(
            EventParticipant participant, CancellationToken ct = default)
        {
            if (participant.IdentityDocumentStorageType == "Staging" &&
                participant.IdentityDocumentPath != null &&
                Staging.TryGetValue(participant.IdentityDocumentPath, out var stBytes))
            {
                return Task.FromResult<(Stream, string, string)?>(
                    (new MemoryStream(stBytes), participant.IdentityDocumentName ?? "doc.pdf", "application/pdf"));
            }
            if (participant.IdentityDocumentStorageType == "GoogleDrive" &&
                participant.IdentityDocumentDriveFileId != null &&
                Approved.TryGetValue(participant.IdentityDocumentDriveFileId, out var app))
            {
                return Task.FromResult<(Stream, string, string)?>(
                    (new MemoryStream(app.Bytes), app.FileName, "application/pdf"));
            }
            return Task.FromResult<(Stream, string, string)?>(null);
        }

        public Task DeleteStagingOrLocalAsync(string? storageType, string? storedPath, CancellationToken ct = default)
        {
            if (storageType == "Staging" && storedPath != null) Staging.Remove(storedPath);
            return Task.CompletedTask;
        }

        public Task TrashDriveFileAsync(string? driveFileId, CancellationToken ct = default)
        {
            if (driveFileId != null) TrashedDriveIds.Add(driveIdOr(driveFileId));
            return Task.CompletedTask;

            static string driveIdOr(string s) => s;
        }
    }

    private static AppDbContext CreateInMemoryContext(string dbName, int userId = 1, string userCode = "BYO-0001")
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim("sub", userId.ToString()),
                new Claim("userCode", userCode)
            }, "TestAuth"))
        };

        return new AppDbContext(options, new HttpContextAccessor { HttpContext = httpContext });
    }

    [Fact]
    public async Task DashboardSummary_ComputesMetricsAndTasks()
    {
        await using var db = CreateInMemoryContext(nameof(DashboardSummary_ComputesMetricsAndTasks));
        var role = new Role { RoleCode = "RL-ID0001", Name = "Admin", Status = "Active" };
        db.Roles.Add(role);
        await db.SaveChangesAsync();

        var user = new User { UserCode = "BYO-0001", FullName = "Admin", Email = "a@b.com", PasswordHash = "x", RoleId = role.Id, Status = "Active" };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var ev = new Event
        {
            EventCode = "PR-ID0001",
            Title = "AWF 2027",
            StartDate = DateTime.UtcNow.AddDays(10),
            EndDate = DateTime.UtcNow.AddDays(12),
            PicUserId = user.Id,
            Status = "Ongoing"
        };
        db.Events.Add(ev);
        await db.SaveChangesAsync();

        db.EventTasks.AddRange(
            new EventTask { TaskCode = "TSK-0001", EventId = ev.Id, TaskName = "Overdue Task", AssigneeUserId = user.Id, DueDate = DateTime.UtcNow.Date.AddDays(-2), Status = "In Progress", Progress = 40 },
            new EventTask { TaskCode = "TSK-0002", EventId = ev.Id, TaskName = "Review Task", AssigneeUserId = user.Id, DueDate = DateTime.UtcNow.Date.AddDays(2), Status = "In Review", Progress = 80, RequiresReview = true }
        );
        await db.SaveChangesAsync();

        var controller = new DashboardController(db)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("sub", user.Id.ToString()) }, "TestAuth"))
                }
            }
        };

        var result = await controller.GetSummary();
        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<DashboardSummaryDto>(ok.Value);

        Assert.Equal(1, dto.ActiveProjectsCount);
        Assert.Equal(2, dto.MyOpenTasksCount);
        Assert.Equal(1, dto.OverdueTasksCount);
        Assert.Equal(1, dto.PendingApprovalCount);
    }

    [Fact]
    public async Task PublicParticipantForm_SubmitsPendingReview_CreatesPicNotification_AndPicCanApproveCompleted()
    {
        await using var db = CreateInMemoryContext(nameof(PublicParticipantForm_SubmitsPendingReview_CreatesPicNotification_AndPicCanApproveCompleted));
        var role = new Role { RoleCode = "RL-ID0001", Name = "Admin", Status = "Active" };
        db.Roles.Add(role);
        await db.SaveChangesAsync();

        var picUser = new User { UserCode = "BYO-0001", FullName = "PIC User", Email = "pic@b.com", PasswordHash = "x", RoleId = role.Id, Status = "Active" };
        var otherUser = new User { UserCode = "BYO-0002", FullName = "Other User", Email = "other@b.com", PasswordHash = "x", RoleId = role.Id, Status = "Active" };
        db.Users.AddRange(picUser, otherUser);
        await db.SaveChangesAsync();

        var ev = new Event
        {
            EventCode = "PR-ID0001",
            Title = "AWF 2027",
            Location = "Salatiga",
            StartDate = new DateTime(2027, 11, 12),
            EndDate = new DateTime(2027, 11, 15),
            PicUserId = picUser.Id,
            Status = "Ongoing"
        };
        db.Events.Add(ev);
        await db.SaveChangesAsync();

        var participant = new EventParticipant
        {
            ParticipantCode = "PRT-0001",
            EventId = ev.Id,
            FullName = "Fabian Ong",
            DataStatus = "Not Requested",
            PublicToken = "testtoken123"
        };
        db.EventParticipants.Add(participant);
        await db.SaveChangesAsync();

        var storage = new FakeIdentityDocumentStorageService();
        var publicController = new PublicParticipantController(db, storage);

        var getResult = await publicController.GetForm("testtoken123");
        var okGet = Assert.IsType<OkObjectResult>(getResult.Result);
        var formDto = Assert.IsType<PublicParticipantFormDto>(okGet.Value);
        Assert.Equal("Fabian Ong", formDto.ParticipantName);

        var req = new ParticipantPersonalInfoRequest(
            FirstName: "Fabian",
            LastName: "Ong Legal",
            LegalFullName: null,
            Nationality: "Singapore",
            DateOfBirth: new DateTime(1990, 5, 1),
            IdentityDocumentName: "passport.pdf",
            Email: "fabian@example.com",
            Whatsapp: "+6590001111",
            DepartureCity: "Singapore",
            ReturnDestination: "Singapore",
            PreferredArrival: null,
            PreferredDeparture: null,
            TravelPreferences: null,
            CheckIn: null,
            CheckOut: null,
            RoomPreference: "Single Room",
            DietaryRestrictions: "None",
            AdditionalNotes: null,
            PrivacyAcknowledged: true
        );
        var submitResult = await publicController.SubmitForm("testtoken123", req);
        Assert.IsType<OkObjectResult>(submitResult);

        var updated = await db.EventParticipants.FirstAsync(p => p.Id == participant.Id);
        Assert.Equal("Pending Review", updated.DataStatus);
        Assert.Equal("Fabian Ong", updated.FormSubmittedBy);
        Assert.NotNull(updated.FormSubmittedAt);
        Assert.Equal("Fabian", updated.FirstName);
        Assert.Equal("Ong Legal", updated.LastName);
        Assert.Equal("Fabian Ong Legal", updated.LegalFullName);
        Assert.True(updated.PrivacyAcknowledged);

        // Notification created for Event PIC
        var notif = await db.Notifications.FirstOrDefaultAsync(n => n.ParticipantId == participant.Id);
        Assert.NotNull(notif);
        Assert.Equal(picUser.Id, notif!.UserId);
        Assert.False(notif.IsRead);
        Assert.Contains($"participantId={participant.Id}", notif.TargetUrl);

        // Non-PIC cannot approve
        var otherParticipantsCtrl = new ParticipantsController(db, new CodeGeneratorService(db), storage)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("sub", otherUser.Id.ToString()) }, "TestAuth"))
                }
            }
        };
        var forbidden = await otherParticipantsCtrl.ApprovePersonalInfo(participant.Id, req);
        var objResult = Assert.IsType<ObjectResult>(forbidden.Result);
        Assert.Equal(403, objResult.StatusCode);

        // Event PIC approves -> DataStatus becomes Completed & notification marked read
        var picParticipantsCtrl = new ParticipantsController(db, new CodeGeneratorService(db), storage)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("sub", picUser.Id.ToString()) }, "TestAuth"))
                }
            }
        };
        var approved = await picParticipantsCtrl.ApprovePersonalInfo(participant.Id, req);
        var okApproved = Assert.IsType<OkObjectResult>(approved.Result);
        var detailDto = Assert.IsType<ParticipantDetailDto>(okApproved.Value);
        Assert.Equal("Completed", detailDto.DataStatus);

        var readNotif = await db.Notifications.FirstAsync(n => n.Id == notif.Id);
        Assert.True(readNotif.IsRead);
    }

    [Fact]
    public void ClaimsPrincipalExtensions_ReadsBothSubAndNameIdentifierClaims()
    {
        var withSub = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("sub", "42") }, "Test"));
        var withNameId = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, "99") }, "Test"));
        Assert.Equal(42, withSub.GetUserId());
        Assert.Equal(99, withNameId.GetUserId());
    }

    [Fact]
    public async Task TaskToggle_UpdatesProgressBetweenInProgressAndCompleted()
    {
        await using var db = CreateInMemoryContext(nameof(TaskToggle_UpdatesProgressBetweenInProgressAndCompleted));
        var ev = new Event { EventCode = "PR-ID0001", Title = "E", StartDate = DateTime.UtcNow, EndDate = DateTime.UtcNow };
        db.Events.Add(ev);
        await db.SaveChangesAsync();

        var task = new EventTask { TaskCode = "TSK-0001", EventId = ev.Id, TaskName = "Do it", Status = "To Do", Progress = 0 };
        db.EventTasks.Add(task);
        await db.SaveChangesAsync();

        var controller = new TasksController(db, new CodeGeneratorService(db));
        var res1 = await controller.ToggleTask(task.Id);
        var ok1 = Assert.IsType<OkObjectResult>(res1.Result);
        var dto1 = Assert.IsType<EventTaskDto>(ok1.Value);
        Assert.Equal("Completed", dto1.Status);
        Assert.Equal(100, dto1.Progress);

        var res2 = await controller.ToggleTask(task.Id);
        var ok2 = Assert.IsType<OkObjectResult>(res2.Result);
        var dto2 = Assert.IsType<EventTaskDto>(ok2.Value);
        Assert.Equal("In Progress", dto2.Status);
        Assert.Equal(50, dto2.Progress);
    }

    [Fact]
    public async Task PriorCompletedPersonalProfile_HydratesAndCopiesAcrossEvents()
    {
        await using var db = CreateInMemoryContext(nameof(PriorCompletedPersonalProfile_HydratesAndCopiesAcrossEvents));
        var role = new Role { RoleCode = "RL-ID0001", Name = "Admin", Status = "Active" };
        db.Roles.Add(role);
        await db.SaveChangesAsync();

        var pic = new User { UserCode = "BYO-0001", FullName = "PIC", Email = "pic@b.com", PasswordHash = "x", RoleId = role.Id, Status = "Active" };
        var contact = new Contact { ContactCode = "CT-ID0001", FullName = "Fabian Ong", BasedIn = "Singapore" };
        db.Users.Add(pic);
        db.Contacts.Add(contact);
        await db.SaveChangesAsync();

        var ev1 = new Event { EventCode = "PR-ID0001", Title = "Event 1", StartDate = DateTime.UtcNow, EndDate = DateTime.UtcNow, PicUserId = pic.Id };
        var ev2 = new Event { EventCode = "PR-ID0002", Title = "Event 2", StartDate = DateTime.UtcNow.AddDays(30), EndDate = DateTime.UtcNow.AddDays(32), PicUserId = pic.Id };
        db.Events.AddRange(ev1, ev2);
        await db.SaveChangesAsync();

        var p1 = new EventParticipant
        {
            ParticipantCode = "PRT-0001",
            EventId = ev1.Id,
            ContactId = contact.Id,
            FullName = contact.FullName,
            FirstName = "Fabian",
            LastName = "Ong",
            LegalFullName = "Fabian Ong",
            Nationality = "Singapore",
            DateOfBirth = new DateTime(1990, 5, 1),
            IdentityDocumentName = "passport.pdf",
            Email = "fabian@example.com",
            Whatsapp = "+6590001111",
            DepartureCity = "Singapore",
            ReturnDestination = "Singapore",
            RoomPreference = "Single Room",
            DietaryRestrictions = "None",
            DataStatus = "Completed",
            PublicToken = "tok1"
        };
        var p2 = new EventParticipant
        {
            ParticipantCode = "PRT-0002",
            EventId = ev2.Id,
            ContactId = contact.Id,
            FullName = contact.FullName,
            DataStatus = "Not Requested",
            PublicToken = "tok2"
        };
        db.EventParticipants.AddRange(p1, p2);
        await db.SaveChangesAsync();

        // 1. GetParticipant hydrates Section 1 only and leaves status Incomplete (not Completed)
        var storage = new FakeIdentityDocumentStorageService();
        var ctrl = new ParticipantsController(db, new CodeGeneratorService(db), storage);
        var detailRes = await ctrl.GetParticipant(p2.Id);
        var okDetail = Assert.IsType<OkObjectResult>(detailRes.Result);
        var detail = Assert.IsType<ParticipantDetailDto>(okDetail.Value);
        Assert.Equal("Incomplete", detail.DataStatus);
        Assert.Equal("Fabian", detail.FirstName);
        Assert.Equal("Ong", detail.LastName);
        Assert.Equal("Fabian Ong", detail.LegalFullName);
        Assert.Equal("Singapore", detail.Nationality);
        Assert.Equal("passport.pdf", detail.IdentityDocumentName);
        Assert.Equal("fabian@example.com", detail.Email);
        Assert.Equal("+6590001111", detail.Whatsapp);
        // Sections 2, 3, and 4 remain empty for the new event
        Assert.Null(detail.DepartureCity);
        Assert.Null(detail.ReturnDestination);
        Assert.Null(detail.RoomPreference);
        Assert.Null(detail.DietaryRestrictions);

        // 2. Public form also hydrates Section 1 only
        var pubCtrl = new PublicParticipantController(db, storage);
        var formRes = await pubCtrl.GetForm("tok2");
        var okForm = Assert.IsType<OkObjectResult>(formRes.Result);
        var formDto = Assert.IsType<PublicParticipantFormDto>(okForm.Value);
        Assert.Equal("Fabian", formDto.FirstName);
        Assert.Equal("Ong", formDto.LastName);
        Assert.Equal("Singapore", formDto.Nationality);
        Assert.Null(formDto.DepartureCity);
        Assert.Null(formDto.RoomPreference);
        Assert.Null(formDto.DietaryRestrictions);
    }

    [Fact]
    public void BuildFormattedFileName_FollowsLockedConvention()
    {
        var withContact = IdentityDocumentStorageService.BuildFormattedFileName(
            "CT-ID0004", "PRT-0001", "Fabian Ong", "my passport.pdf");
        Assert.StartsWith("Identity-Document-CT-ID0004-Fabian-Ong-", withContact);
        Assert.EndsWith(".pdf", withContact);

        var withoutContactFallback = IdentityDocumentStorageService.BuildFormattedFileName(
            null, "PRT-0009", "Riana Alonge!", "scan.PNG");
        Assert.StartsWith("Identity-Document-PRT-0009-Riana-Alonge-", withoutContactFallback);
        Assert.EndsWith(".png", withoutContactFallback);
    }

    [Fact]
    public async Task IdentityDocument_StagesBeforeApprove_CommitsToDriveOnApprove_AndNotifiesOnReupload()
    {
        await using var db = CreateInMemoryContext(nameof(IdentityDocument_StagesBeforeApprove_CommitsToDriveOnApprove_AndNotifiesOnReupload));
        var role = new Role { RoleCode = "RL-ID0001", Name = "Admin", Status = "Active" };
        db.Roles.Add(role);
        await db.SaveChangesAsync();

        var pic = new User { UserCode = "BYO-0001", FullName = "PIC", Email = "pic@b.com", PasswordHash = "x", RoleId = role.Id, Status = "Active" };
        var contact = new Contact { ContactCode = "CT-ID0004", FullName = "Fabian Ong" };
        db.Users.Add(pic);
        db.Contacts.Add(contact);
        await db.SaveChangesAsync();

        var ev = new Event { EventCode = "PR-ID0001", Title = "AWF", StartDate = DateTime.UtcNow, EndDate = DateTime.UtcNow, PicUserId = pic.Id };
        db.Events.Add(ev);
        await db.SaveChangesAsync();

        var p = new EventParticipant
        {
            ParticipantCode = "PRT-0001",
            EventId = ev.Id,
            ContactId = contact.Id,
            FullName = "Fabian Ong",
            DataStatus = "Not Requested",
            PublicToken = "tokdoc1"
        };
        db.EventParticipants.Add(p);
        await db.SaveChangesAsync();

        var storage = new FakeIdentityDocumentStorageService();
        var pubCtrl = new PublicParticipantController(db, storage);

        // 1. Participant uploads file -> stored in Staging
        var file1 = new FormFile(new MemoryStream(Encoding.UTF8.GetBytes("pdf1")), 0, 4, "file", "passport.pdf");
        var uploadRes1 = await pubCtrl.UploadIdentityDocument("tokdoc1", file1);
        Assert.IsType<OkObjectResult>(uploadRes1);

        var afterStage = await db.EventParticipants.FirstAsync(x => x.Id == p.Id);
        Assert.Equal("Staging", afterStage.IdentityDocumentStorageType);
        Assert.StartsWith("Identity-Document-CT-ID0004-Fabian-Ong-", afterStage.IdentityDocumentName);
        Assert.Empty(storage.Approved);

        var req = new ParticipantPersonalInfoRequest(
            FirstName: "Fabian", LastName: "Ong", LegalFullName: null, Nationality: "Singapore",
            DateOfBirth: null, IdentityDocumentName: null, Email: null, Whatsapp: null,
            DepartureCity: null, ReturnDestination: null, PreferredArrival: null, PreferredDeparture: null,
            TravelPreferences: null, CheckIn: null, CheckOut: null, RoomPreference: null,
            DietaryRestrictions: null, AdditionalNotes: null, PrivacyAcknowledged: true);
        await pubCtrl.SubmitForm("tokdoc1", req);

        // 2. PIC approves -> commits from Staging to GoogleDrive
        var picCtrl = new ParticipantsController(db, new CodeGeneratorService(db), storage)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("sub", pic.Id.ToString()) }, "TestAuth"))
                }
            }
        };
        var approveRes = await picCtrl.ApprovePersonalInfo(p.Id, req);
        var okApprove = Assert.IsType<OkObjectResult>(approveRes.Result);
        var approvedDto = Assert.IsType<ParticipantDetailDto>(okApprove.Value);
        Assert.Equal("Completed", approvedDto.DataStatus);
        Assert.Equal("GoogleDrive", approvedDto.IdentityDocumentStorageType);
        Assert.StartsWith("BYO-Living-Tracker/Contacts-Directory/Identity-Document-CT-ID0004-Fabian-Ong-", approvedDto.IdentityDocumentPath);
        Assert.Single(storage.Approved);

        // Download works from Drive
        var dl = await picCtrl.DownloadIdentityDocument(p.Id);
        Assert.IsType<FileStreamResult>(dl);

        // 3. Participant re-uploads new document & submits even though status was Completed -> Staging + old Drive file trashed + Updated notification
        var file2 = new FormFile(new MemoryStream(Encoding.UTF8.GetBytes("jpg2")), 0, 4, "file", "new_id.jpg");
        await pubCtrl.UploadIdentityDocument("tokdoc1", file2);
        await pubCtrl.SubmitForm("tokdoc1", req);

        var afterReupload = await db.EventParticipants.FirstAsync(x => x.Id == p.Id);
        Assert.Equal("Pending Review", afterReupload.DataStatus);
        Assert.Equal("Staging", afterReupload.IdentityDocumentStorageType);
        Assert.Single(storage.TrashedDriveIds);

        var notifs = await db.Notifications.Where(n => n.ParticipantId == p.Id).OrderBy(n => n.Id).ToListAsync();
        Assert.Equal(2, notifs.Count);
        Assert.Equal("Updated Participant Form Submission", notifs[1].Title);
    }
}
