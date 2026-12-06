using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using ByoTracker.Api.Controllers;
using ByoTracker.Api.Data;
using ByoTracker.Api.Dtos;
using ByoTracker.Api.Entities;
using ByoTracker.Api.Services;
using Xunit;

namespace ByoTracker.Tests;

public class ParticipantFormV2Tests
{
    private sealed class TestHostEnv : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "ByoTracker.Tests";
        public string ContentRootPath { get; set; } = @"c:\Users\Rendi Ramadan\Documents\GBB\BYO_TRACKER\api\ByoTracker.Api";
        public IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    private sealed class StubStorage : IIdentityDocumentStorageService
    {
        public Task<StagingSaveResult> SaveStagingAsync(
            Microsoft.AspNetCore.Http.IFormFile file, string? contactCode, string participantCode, string contactName, CancellationToken ct = default)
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
        => new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(name).Options);

    private static IOpaqueIdService CreateOpaque() =>
        new OpaqueIdService(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "BYO-Tracker-Test-Super-Secret-Key-At-Least-32-Chars!",
            })
            .Build());

    [Fact]
    public void LocationsController_SearchesWorldwideAirportsAndCities()
    {
        var lookup = new AirportLookupService(new TestHostEnv());
        var ctrl = new LocationsController(lookup);

        var sinRes = Assert.IsType<OkObjectResult>(ctrl.GetAirports("SIN", null).Result);
        var sinAirports = Assert.IsType<List<AirportOptionDto>>(sinRes.Value);
        Assert.Contains(sinAirports, a => a.Code == "SIN" && a.Label.StartsWith("SIN -"));

        var cityRes = Assert.IsType<OkObjectResult>(ctrl.GetCities("Salatiga").Result);
        var cities = Assert.IsType<List<CityOptionDto>>(cityRes.Value);
        Assert.Contains(cities, c => c.City == "Salatiga" && c.Country == "Indonesia");
    }

    [Fact]
    public async Task PersonalInfo_SyncsContactDirectory_ClearsNoSections_AndCarriesOverOnlyContactAndPersonalInfo()
    {
        await using var db = CreateDbContext(nameof(PersonalInfo_SyncsContactDirectory_ClearsNoSections_AndCarriesOverOnlyContactAndPersonalInfo));
        var opaque = CreateOpaque();
        var storage = new StubStorage();

        var contact = new Contact
        {
            ContactCode = "CT-ID0001",
            FullName = "Fabian Ong",
            Email = "old@fabian.sg",
            Whatsapp = "+650000",
            BasedIn = "Singapore"
        };
        var ev1 = new Event { EventCode = "PR-ID0001", Title = "Event 1", StartDate = DateTime.UtcNow, EndDate = DateTime.UtcNow.AddDays(2), Status = "Ongoing" };
        var ev2 = new Event { EventCode = "PR-ID0002", Title = "Event 2", StartDate = DateTime.UtcNow.AddDays(20), EndDate = DateTime.UtcNow.AddDays(22), Status = "Ongoing" };
        db.Contacts.Add(contact);
        db.Events.AddRange(ev1, ev2);

        var p1 = new EventParticipant
        {
            ParticipantCode = "PRT-0001",
            EventCode = ev1.EventCode,
            ContactCode = contact.ContactCode,
            FullName = contact.FullName,
            Email = contact.Email,
            Whatsapp = contact.Whatsapp,
            BasedIn = contact.BasedIn,
            InvitationScope = "Full Program",
            ParticipantStatus = "Confirmed",
            DataStatus = "Not Requested",
            PublicToken = "tok1"
        };
        var p2 = new EventParticipant
        {
            ParticipantCode = "PRT-0002",
            EventCode = ev2.EventCode,
            ContactCode = contact.ContactCode,
            FullName = contact.FullName,
            InvitationScope = "Full Program",
            ParticipantStatus = "Suggested",
            DataStatus = "Not Requested",
            PublicToken = "tok2"
        };
        db.EventParticipants.AddRange(p1, p2);
        await db.SaveChangesAsync();

        var ctrl = new ParticipantsController(db, new CodeGeneratorService(db), storage, opaque);
        var p1Token = opaque.Encode(OpaqueScope.Participant, p1.Id);

        // First save with Inbound = Yes, Outbound = No, Accommodation = Yes
        await ctrl.UpdatePersonalInfo(p1Token, new ParticipantPersonalInfoRequest(
            FirstName: "Fabian",
            LastName: "Ong",
            LegalFullName: "Fabian Ong Legal",
            Nationality: "Singapore",
            DateOfBirth: new DateTime(1992, 3, 15),
            IdentityDocumentName: "passport.pdf",
            Email: "new@fabian.sg",
            Whatsapp: "+6591234567",
            DepartureCity: "Singapore",
            ReturnDestination: "ShouldBeCleared",
            PreferredArrival: new DateTime(2027, 11, 11),
            PreferredDeparture: new DateTime(2027, 11, 16),
            TravelPreferences: null,
            CheckIn: new DateTime(2027, 11, 11),
            CheckOut: new DateTime(2027, 11, 15),
            RoomPreference: "Single Bed",
            DietaryRestrictions: "No pork",
            AdditionalNotes: "Wheelchair",
            PrivacyAcknowledged: false,
            BasedIn: "Singapore, SG",
            Gender: "Male",
            IdentityDocumentType: "Passport",
            RequiresInboundTravel: true,
            InboundTravelMode: "Flight",
            DepartureAirport: "SIN - Singapore Changi Airport",
            PreferredArrivalTime: "Morning (06:00–12:00)",
            InboundTravelNotes: "Prefer a direct flight.",
            RequiresOutboundTravel: false,
            OutboundTravelMode: "Flight",
            ArrivalAirport: "ShouldBeCleared",
            PreferredDepartureTime: "Flexible",
            OutboundTravelNotes: "ShouldBeCleared",
            RequiresAccommodation: true,
            AccommodationNotes: "High floor"
        ));

        // Master Contact Directory was updated
        var updatedContact = await db.Contacts.FirstAsync(c => c.Id == contact.Id);
        Assert.Equal("new@fabian.sg", updatedContact.Email);
        Assert.Equal("+6591234567", updatedContact.Whatsapp);
        Assert.Equal("Singapore, SG", updatedContact.BasedIn);

        // Outbound = false cleared outbound details on p1
        var updatedP1 = await db.EventParticipants.FirstAsync(x => x.Id == p1.Id);
        Assert.False(updatedP1.RequiresOutboundTravel);
        Assert.Null(updatedP1.ReturnDestination);
        Assert.Null(updatedP1.ArrivalAirport);
        Assert.Null(updatedP1.OutboundTravelMode);
        Assert.Equal("Male", updatedP1.Gender);
        Assert.Equal("Passport", updatedP1.IdentityDocumentType);

        // Carryover to Event 2 brings Contact + Personal & Booking ONLY (Travel/Accommodation/Dietary stay clean)
        var p2DetailRes = Assert.IsType<OkObjectResult>((await ctrl.GetParticipant(opaque.Encode(OpaqueScope.Participant, p2.Id))).Result);
        var p2Dto = Assert.IsType<ParticipantDetailDto>(p2DetailRes.Value);
        Assert.Equal("new@fabian.sg", p2Dto.Email);
        Assert.Equal("+6591234567", p2Dto.Whatsapp);
        Assert.Equal("Singapore, SG", p2Dto.BasedIn);
        Assert.Equal("Fabian Ong Legal", p2Dto.LegalFullName);
        Assert.Equal("Male", p2Dto.Gender);
        Assert.Equal("Passport", p2Dto.IdentityDocumentType);
        Assert.False(p2Dto.RequiresInboundTravel);
        Assert.Null(p2Dto.DepartureCity);
        Assert.Null(p2Dto.DepartureAirport);
        Assert.False(p2Dto.RequiresAccommodation);
        Assert.Null(p2Dto.DietaryRestrictions);
    }

    [Fact]
    public async Task PublicForm_RequiresPrivacyNotice_AndAllowsOtherFieldsOptional()
    {
        await using var db = CreateDbContext(nameof(PublicForm_RequiresPrivacyNotice_AndAllowsOtherFieldsOptional));
        var opaque = CreateOpaque();
        var storage = new StubStorage();

        var ev = new Event { EventCode = "PR-ID0001", Title = "AWF", StartDate = DateTime.UtcNow, EndDate = DateTime.UtcNow.AddDays(1), Status = "Ongoing" };
        db.Events.Add(ev);
        db.EventParticipants.Add(new EventParticipant
        {
            ParticipantCode = "PRT-0001",
            EventCode = ev.EventCode,
            FullName = "Guest Name",
            DataStatus = "Awaiting Submission",
            PublicToken = "opt-token"
        });
        await db.SaveChangesAsync();

        var pub = new PublicParticipantController(db, storage, opaque);

        // Cannot submit when PrivacyAcknowledged is false
        var blocked = await pub.SubmitForm("opt-token", new ParticipantPersonalInfoRequest(
            FirstName: null,
            LastName: null,
            LegalFullName: null,
            Nationality: null,
            DateOfBirth: null,
            IdentityDocumentName: null,
            Email: null,
            Whatsapp: null,
            DepartureCity: null,
            ReturnDestination: null,
            PreferredArrival: null,
            PreferredDeparture: null,
            TravelPreferences: null,
            CheckIn: null,
            CheckOut: null,
            RoomPreference: null,
            DietaryRestrictions: "Vegetarian",
            AdditionalNotes: null,
            PrivacyAcknowledged: false
        ));
        Assert.IsType<BadRequestObjectResult>(blocked);

        // Succeeds when PrivacyAcknowledged is true even if other fields are blank
        var res = await pub.SubmitForm("opt-token", new ParticipantPersonalInfoRequest(
            FirstName: null,
            LastName: null,
            LegalFullName: null,
            Nationality: null,
            DateOfBirth: null,
            IdentityDocumentName: null,
            Email: null,
            Whatsapp: null,
            DepartureCity: null,
            ReturnDestination: null,
            PreferredArrival: null,
            PreferredDeparture: null,
            TravelPreferences: null,
            CheckIn: null,
            CheckOut: null,
            RoomPreference: null,
            DietaryRestrictions: "Vegetarian",
            AdditionalNotes: null,
            PrivacyAcknowledged: true
        ));

        Assert.IsType<OkObjectResult>(res);
        var p = await db.EventParticipants.FirstAsync();
        Assert.Equal("Pending Review", p.DataStatus);
        Assert.Equal("Vegetarian", p.DietaryRestrictions);
    }
}
