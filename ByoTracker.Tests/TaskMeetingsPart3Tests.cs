using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using ByoTracker.Api.Controllers;
using ByoTracker.Api.Data;
using ByoTracker.Api.Dtos;
using ByoTracker.Api.Entities;
using ByoTracker.Api.Services;
using Xunit;

namespace ByoTracker.Tests;

public class TaskMeetingsPart3Tests
{
    private sealed class StubTaskDocStorage : ITaskDocumentStorageService
    {
        public Task<TaskDocumentSaveResult> SaveLocalAsync(
            IFormFile file, Event ev, EventTask task, string category, CancellationToken ct = default)
            => Task.FromResult(new TaskDocumentSaveResult(file.FileName, "application/pdf", file.Length, "Local", "stub", "stub"));

        public Task<(Stream Stream, string FileName, string ContentType)?> OpenDownloadAsync(
            TaskAttachment attachment, CancellationToken ct = default)
            => Task.FromResult<(Stream, string, string)?>(null);

        public Task DeleteLocalAsync(string? storedPath, CancellationToken ct = default)
            => Task.CompletedTask;
    }

    private sealed class RecordingHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, string?, HttpResponseMessage> _responder;
        public List<(HttpMethod Method, string Url, string? Body)> Requests { get; } = new();

        public RecordingHttpMessageHandler(Func<HttpRequestMessage, string?, HttpResponseMessage> responder)
        {
            _responder = responder;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string? body = null;
            if (request.Content != null)
                body = await request.Content.ReadAsStringAsync(cancellationToken);

            Requests.Add((request.Method, request.RequestUri?.ToString() ?? string.Empty, body));
            return _responder(request, body);
        }
    }

    private static AppDbContext CreateInMemoryContext(string dbName, string userCode = "BYO-0001")
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        var accessor = new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                {
                    new Claim("userCode", userCode),
                    new Claim("sub", "opaque-user-1")
                }, "TestAuth"))
            }
        };

        return new AppDbContext(options, accessor);
    }

    private static IConfiguration BuildGoogleConfig(bool simulationMode, string clientSecret = "") =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "BYO-Tracker-Test-Secret-Key-Must-Be-32-Chars-Long!",
                ["GoogleAuth:ClientId"] = "test-client-id.apps.googleusercontent.com",
                ["GoogleAuth:ClientSecret"] = clientSecret,
                ["GoogleAuth:CalendarSimulationMode"] = simulationMode.ToString(),
            })
            .Build();

    private static ControllerContext CreateUserControllerContext(string userCode) => new()
    {
        HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim("userCode", userCode),
                new Claim("sub", "user-opaque")
            }, "TestAuth"))
        }
    };

    private static async Task<(User Organizer, Event Ev, EventTask Task)> SeedTaskAsync(
        AppDbContext db,
        bool calendarConnected = false,
        string? refreshToken = null)
    {
        var role = new Role { RoleCode = "RL-ID0001", Name = "Admin", Status = "Active" };
        db.Roles.Add(role);

        var user = new User
        {
            UserCode = "BYO-0001",
            FullName = "Nabilah Salma",
            Email = "nabilah@byoliving.com",
            PasswordHash = "x",
            RoleCode = role.RoleCode,
            Status = "Active",
            GoogleCalendarConnected = calendarConnected,
            GoogleRefreshToken = refreshToken
        };
        db.Users.Add(user);

        var ev = new Event
        {
            EventCode = "PR-ID0001",
            Title = "AWF 2027",
            StartDate = DateTime.UtcNow.Date.AddDays(10),
            EndDate = DateTime.UtcNow.Date.AddDays(12),
            PicUserCode = user.UserCode,
            Status = "Ongoing"
        };
        db.Events.Add(ev);

        var task = new EventTask
        {
            TaskCode = "TSK-0001",
            EventCode = ev.EventCode,
            TaskName = "Finalize Event Budget",
            Workstream = "Finance & Budget",
            AssigneeUserCode = user.UserCode,
            Priority = "High",
            Status = "In Progress"
        };
        db.EventTasks.Add(task);
        await db.SaveChangesAsync();

        return (user, ev, task);
    }

    [Fact]
    public async Task SimulationMode_ConnectAndCreateScheduledOnlineMeeting_GeneratesSimulatedEventAndMeetLink()
    {
        await using var db = CreateInMemoryContext(nameof(SimulationMode_ConnectAndCreateScheduledOnlineMeeting_GeneratesSimulatedEventAndMeetLink));
        var (organizer, _, task) = await SeedTaskAsync(db);
        var opaqueId = new OpaqueIdService(BuildGoogleConfig(simulationMode: true));
        var calendarService = new GoogleCalendarService(
            new HttpClient(),
            BuildGoogleConfig(simulationMode: true),
            NullLogger<GoogleCalendarService>.Instance);

        var calController = new GoogleCalendarController(db, calendarService)
        {
            ControllerContext = CreateUserControllerContext(organizer.UserCode)
        };

        var initialStatusResult = await calController.GetStatus();
        var initialStatus = Assert.IsType<GoogleCalendarStatusResponse>(
            Assert.IsType<OkObjectResult>(initialStatusResult.Result).Value);
        Assert.False(initialStatus.Connected);
        Assert.True(initialStatus.SimulationMode);

        var connectResult = await calController.Connect(new ConnectGoogleCalendarRequest());
        var connectedStatus = Assert.IsType<GoogleCalendarStatusResponse>(
            Assert.IsType<OkObjectResult>(connectResult.Result).Value);
        Assert.True(connectedStatus.Connected);
        Assert.Equal(organizer.Email, connectedStatus.ConnectedEmail);
        Assert.StartsWith("SIMULATED_REFRESH_TOKEN:", organizer.GoogleRefreshToken);

        var meetingsController = new TaskMeetingsController(
            db,
            new CodeGeneratorService(db),
            opaqueId,
            new StubTaskDocStorage(),
            calendarService)
        {
            ControllerContext = CreateUserControllerContext(organizer.UserCode)
        };

        var encodedTaskId = opaqueId.Encode(OpaqueScope.Task, task.Id);
        var createRes = await meetingsController.CreateMeeting(encodedTaskId, new SaveTaskMeetingRequest(
            Title: "Initial Budget Discussion",
            MeetingDate: DateTime.UtcNow.Date.AddDays(5),
            StartTime: "10:00",
            EndTime: "11:00",
            Timezone: "Asia/Jakarta (WIB)",
            MeetingType: "Online",
            GenerateGoogleMeet: true,
            GoogleMeetLink: null,
            LocationName: null,
            VenueAddress: null,
            GoogleMapsLink: null,
            Agenda: "Review budget",
            Attendees: new List<SaveTaskMeetingAttendeeItem>
            {
                new("External", null, null, "Vendor A", "vendor@example.com")
            }));

        var dto = Assert.IsType<TaskMeetingDto>(Assert.IsType<OkObjectResult>(createRes.Result).Value);
        Assert.Equal("Scheduled", dto.Status);
        Assert.NotNull(dto.GoogleCalendarEventId);
        Assert.StartsWith("sim-cal-", dto.GoogleCalendarEventId);
        Assert.NotNull(dto.GoogleMeetLink);
        Assert.StartsWith("https://meet.google.com/", dto.GoogleMeetLink);
        Assert.Null(dto.CalendarSyncWarning);

        var disconnectRes = await calController.Disconnect();
        var disconnectedStatus = Assert.IsType<GoogleCalendarStatusResponse>(
            Assert.IsType<OkObjectResult>(disconnectRes.Result).Value);
        Assert.False(disconnectedStatus.Connected);
        Assert.Null(organizer.GoogleRefreshToken);
    }

    [Fact]
    public async Task NotScheduledMeeting_SkipsCalendarSync_UntilScheduledViaUpdateMeeting()
    {
        await using var db = CreateInMemoryContext(nameof(NotScheduledMeeting_SkipsCalendarSync_UntilScheduledViaUpdateMeeting));
        var (organizer, _, task) = await SeedTaskAsync(db, calendarConnected: true, refreshToken: "SIMULATED_REFRESH_TOKEN:test");
        var opaqueId = new OpaqueIdService(BuildGoogleConfig(simulationMode: true));
        var calendarService = new GoogleCalendarService(
            new HttpClient(),
            BuildGoogleConfig(simulationMode: true),
            NullLogger<GoogleCalendarService>.Instance);

        var meetingsController = new TaskMeetingsController(
            db,
            new CodeGeneratorService(db),
            opaqueId,
            new StubTaskDocStorage(),
            calendarService)
        {
            ControllerContext = CreateUserControllerContext(organizer.UserCode)
        };

        var encodedTaskId = opaqueId.Encode(OpaqueScope.Task, task.Id);
        var createRes = await meetingsController.CreateMeeting(encodedTaskId, new SaveTaskMeetingRequest(
            Title: "Final Budget Approval",
            MeetingDate: null,
            StartTime: null,
            EndTime: null,
            Timezone: "Asia/Jakarta (WIB)",
            MeetingType: "Online",
            GenerateGoogleMeet: true,
            GoogleMeetLink: null,
            LocationName: null,
            VenueAddress: null,
            GoogleMapsLink: null,
            Agenda: "Approval",
            Attendees: new List<SaveTaskMeetingAttendeeItem>()));

        var created = Assert.IsType<TaskMeetingDto>(Assert.IsType<OkObjectResult>(createRes.Result).Value);
        Assert.Equal("Not Scheduled", created.Status);
        Assert.Null(created.GoogleCalendarEventId);
        Assert.Null(created.GoogleMeetLink);

        var updateRes = await meetingsController.UpdateMeeting(created.Id, new SaveTaskMeetingRequest(
            Title: "Final Budget Approval",
            MeetingDate: DateTime.UtcNow.Date.AddDays(3),
            StartTime: "14:00",
            EndTime: "15:00",
            Timezone: "Asia/Jakarta (WIB)",
            MeetingType: "Online",
            GenerateGoogleMeet: true,
            GoogleMeetLink: null,
            LocationName: null,
            VenueAddress: null,
            GoogleMapsLink: null,
            Agenda: "Approval",
            Attendees: new List<SaveTaskMeetingAttendeeItem>()));

        var updated = Assert.IsType<TaskMeetingDto>(Assert.IsType<OkObjectResult>(updateRes.Result).Value);
        Assert.Equal("Scheduled", updated.Status);
        Assert.NotNull(updated.GoogleCalendarEventId);
        Assert.StartsWith("https://meet.google.com/", updated.GoogleMeetLink);
    }

    [Fact]
    public async Task UnconnectedUser_SavesMeetingAndReturnsWarning()
    {
        await using var db = CreateInMemoryContext(nameof(UnconnectedUser_SavesMeetingAndReturnsWarning));
        var (organizer, _, task) = await SeedTaskAsync(db, calendarConnected: false, refreshToken: null);
        var opaqueId = new OpaqueIdService(BuildGoogleConfig(simulationMode: true));
        var calendarService = new GoogleCalendarService(
            new HttpClient(),
            BuildGoogleConfig(simulationMode: true),
            NullLogger<GoogleCalendarService>.Instance);

        var meetingsController = new TaskMeetingsController(
            db,
            new CodeGeneratorService(db),
            opaqueId,
            new StubTaskDocStorage(),
            calendarService)
        {
            ControllerContext = CreateUserControllerContext(organizer.UserCode)
        };

        var encodedTaskId = opaqueId.Encode(OpaqueScope.Task, task.Id);
        var createRes = await meetingsController.CreateMeeting(encodedTaskId, new SaveTaskMeetingRequest(
            Title: "Vendor Kickoff",
            MeetingDate: DateTime.UtcNow.Date.AddDays(4),
            StartTime: "09:00",
            EndTime: "10:00",
            Timezone: "Asia/Jakarta (WIB)",
            MeetingType: "Online",
            GenerateGoogleMeet: true,
            GoogleMeetLink: null,
            LocationName: null,
            VenueAddress: null,
            GoogleMapsLink: null,
            Agenda: null,
            Attendees: new List<SaveTaskMeetingAttendeeItem>()));

        var dto = Assert.IsType<TaskMeetingDto>(Assert.IsType<OkObjectResult>(createRes.Result).Value);
        Assert.Equal("Scheduled", dto.Status);
        Assert.Null(dto.GoogleCalendarEventId);
        Assert.False(string.IsNullOrWhiteSpace(dto.CalendarSyncWarning));
    }

    [Fact]
    public async Task LiveMode_WithMockHttp_ExchangesTokenAndPerformsCreatePatchDeleteCalendarEvent()
    {
        var handler = new RecordingHttpMessageHandler((req, _) =>
        {
            var url = req.RequestUri!.ToString();
            if (url.Contains("oauth2.googleapis.com/token"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        JsonSerializer.Serialize(new { access_token = "live-access-tok", refresh_token = "live-refresh-1" }),
                        Encoding.UTF8,
                        "application/json")
                };
            }

            if (req.Method == HttpMethod.Post && url.Contains("/calendar/v3/calendars/primary/events"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        JsonSerializer.Serialize(new
                        {
                            id = "gcal-live-123",
                            hangoutLink = "https://meet.google.com/live-meet-xyz"
                        }),
                        Encoding.UTF8,
                        "application/json")
                };
            }

            if (req.Method == HttpMethod.Patch && url.Contains("/events/gcal-live-123"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        JsonSerializer.Serialize(new
                        {
                            id = "gcal-live-123",
                            hangoutLink = "https://meet.google.com/live-meet-xyz"
                        }),
                        Encoding.UTF8,
                        "application/json")
                };
            }

            if (req.Method == HttpMethod.Delete && url.Contains("/events/gcal-live-123"))
            {
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }

            return new HttpResponseMessage(HttpStatusCode.BadRequest);
        });

        var svc = new GoogleCalendarService(
            new HttpClient(handler),
            BuildGoogleConfig(simulationMode: false, clientSecret: "secret-123"),
            NullLogger<GoogleCalendarService>.Instance);

        Assert.False(svc.IsSimulationActive);
        Assert.True(svc.IsOAuthConfigured);

        var refreshToken = await svc.ExchangeAuthCodeForRefreshTokenAsync("code-abc");
        Assert.Equal("live-refresh-1", refreshToken);

        var organizer = new User
        {
            UserCode = "BYO-0001",
            Email = "nabilah@byoliving.com",
            GoogleCalendarConnected = true,
            GoogleRefreshToken = refreshToken
        };
        var ev = new Event { EventCode = "PR-ID0001", Title = "AWF 2027" };
        var meeting = new TaskMeeting
        {
            MeetingCode = "MTG-ID0001",
            Title = "Live Sync Test",
            MeetingDate = new DateTime(2027, 10, 12),
            StartTime = "10:00",
            EndTime = "11:00",
            MeetingType = "Online",
            Status = "Scheduled",
            GenerateGoogleMeet = true,
            Attendees = new List<TaskMeetingAttendee>
            {
                new() { DisplayName = "Guest", Email = "guest@example.com" }
            }
        };

        var createSync = await svc.UpsertMeetingEventAsync(organizer, meeting, ev);
        Assert.True(createSync.Synced);
        Assert.False(createSync.IsSimulated);
        Assert.Equal("gcal-live-123", createSync.EventId);
        Assert.Equal("https://meet.google.com/live-meet-xyz", createSync.MeetLink);

        var createCall = handler.Requests.First(r => r.Method == HttpMethod.Post && r.Url.Contains("calendar/v3"));
        Assert.Contains("conferenceDataVersion=1", createCall.Url);
        Assert.Contains("sendUpdates=all", createCall.Url);
        Assert.Contains("Asia/Jakarta", createCall.Body);
        Assert.Contains("hangoutsMeet", createCall.Body);
        Assert.Contains("guest@example.com", createCall.Body);

        meeting.GoogleCalendarEventId = createSync.EventId;
        meeting.GoogleMeetLink = createSync.MeetLink;
        var patchSync = await svc.UpsertMeetingEventAsync(organizer, meeting, ev);
        Assert.True(patchSync.Synced);
        Assert.Contains(handler.Requests, r => r.Method == HttpMethod.Patch && r.Url.Contains("/events/gcal-live-123"));

        var deleted = await svc.DeleteMeetingEventAsync(organizer, meeting.GoogleCalendarEventId);
        Assert.True(deleted);
        Assert.Contains(handler.Requests, r => r.Method == HttpMethod.Delete && r.Url.Contains("/events/gcal-live-123"));
    }

    [Fact]
    public async Task LiveMode_WhenRefreshTokenRevoked_ReturnsWarningWithoutThrowing()
    {
        var handler = new RecordingHttpMessageHandler((req, _) =>
            new HttpResponseMessage(HttpStatusCode.BadRequest)
            {
                Content = new StringContent("{\"error\":\"invalid_grant\"}", Encoding.UTF8, "application/json")
            });

        var svc = new GoogleCalendarService(
            new HttpClient(handler),
            BuildGoogleConfig(simulationMode: false, clientSecret: "secret-123"),
            NullLogger<GoogleCalendarService>.Instance);

        var organizer = new User
        {
            UserCode = "BYO-0001",
            Email = "nabilah@byoliving.com",
            GoogleCalendarConnected = true,
            GoogleRefreshToken = "revoked-token"
        };
        var meeting = new TaskMeeting
        {
            MeetingCode = "MTG-ID0002",
            Title = "Revoked Token Meeting",
            MeetingDate = new DateTime(2027, 10, 13),
            StartTime = "13:00",
            EndTime = "14:00",
            MeetingType = "Online",
            Status = "Scheduled",
            GenerateGoogleMeet = true
        };

        var result = await svc.UpsertMeetingEventAsync(organizer, meeting, null);
        Assert.False(result.Synced);
        Assert.False(string.IsNullOrWhiteSpace(result.Warning));
    }
}
