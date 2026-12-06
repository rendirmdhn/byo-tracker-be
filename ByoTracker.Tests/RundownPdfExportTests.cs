using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ByoTracker.Api.Controllers;
using ByoTracker.Api.Data;
using ByoTracker.Api.Entities;
using ByoTracker.Api.Services;
using Xunit;

namespace ByoTracker.Tests;

public class RundownPdfExportTests
{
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
    public async Task ExportRundownPdf_InternalIncludesPic_ExternalOmitsPic_AndRespectsDateFilter()
    {
        await using var db = CreateDbContext(nameof(ExportRundownPdf_InternalIncludesPic_ExternalOmitsPic_AndRespectsDateFilter));
        var opaque = CreateOpaque();

        var role = new Role { RoleCode = "ROLE-01", Name = "Super Admin" };
        var pic = new User
        {
            UserCode = "BYO-0001",
            FullName = "Nabilah Salma Salsabila",
            Email = "nabilah@byoliving.com",
            PasswordHash = "hash",
            RoleCode = role.RoleCode,
        };
        var ev = new Event
        {
            EventCode = "PR-ID0001",
            Title = "Architecture Writers Festival 2027",
            Location = "Yogyakarta",
            StartDate = new DateTime(2027, 11, 12, 0, 0, 0, DateTimeKind.Utc),
            EndDate = new DateTime(2027, 11, 15, 0, 0, 0, DateTimeKind.Utc),
            Status = "Ongoing",
        };
        var actDay1 = new EventActivity
        {
            ActivityCode = "ACT-ID0001",
            EventCode = ev.EventCode,
            Title = "Opening Architecture Talk",
            ActivityDate = new DateTime(2027, 11, 12, 0, 0, 0, DateTimeKind.Utc),
            StartTime = "10:00",
            EndTime = "13:00",
            Location = "Selojene",
            PicUserCode = pic.UserCode,
            Status = "Confirmed",
            Notes = "Prepare stage mics",
        };
        var actDay2 = new EventActivity
        {
            ActivityCode = "ACT-ID0002",
            EventCode = ev.EventCode,
            Title = "Gathering Dinner",
            ActivityDate = new DateTime(2027, 11, 13, 0, 0, 0, DateTimeKind.Utc),
            StartTime = "18:30",
            EndTime = "21:00",
            Location = "Orlen Heritage",
            PicUserCode = pic.UserCode,
            Status = "Tentative",
            Notes = "VIP seating chart",
        };

        db.Roles.Add(role);
        db.Users.Add(pic);
        db.Events.Add(ev);
        db.EventActivities.AddRange(actDay1, actDay2);
        await db.SaveChangesAsync();

        var ctrl = new ActivitiesController(db, new CodeGeneratorService(db), opaque);
        var eventOpaqueId = opaque.Encode(OpaqueScope.Event, ev.Id);

        // 1. Internal PDF includes PIC, status, notes
        var internalAction = await ctrl.ExportRundownPdf(eventOpaqueId, type: "internal");
        var internalFile = Assert.IsType<FileContentResult>(internalAction);
        Assert.Equal("application/pdf", internalFile.ContentType);
        Assert.Equal("rundown-internal-PR-ID0001.pdf", internalFile.FileDownloadName);

        var internalPdf = Encoding.Latin1.GetString(internalFile.FileContents);
        Assert.StartsWith("%PDF-1.4", internalPdf);
        Assert.EndsWith("%%EOF\n", internalPdf);
        Assert.Contains("Opening Architecture Talk", internalPdf);
        Assert.Contains("Gathering Dinner", internalPdf);
        Assert.Contains("PIC: Nabilah Salma Salsabila", internalPdf);
        Assert.Contains("Notes: Prepare stage mics", internalPdf);

        // 2. External PDF omits PIC, status, notes
        var externalAction = await ctrl.ExportRundownPdf(eventOpaqueId, type: "external");
        var externalFile = Assert.IsType<FileContentResult>(externalAction);
        Assert.Equal("application/pdf", externalFile.ContentType);
        Assert.Equal("rundown-external-PR-ID0001.pdf", externalFile.FileDownloadName);

        var externalPdf = Encoding.Latin1.GetString(externalFile.FileContents);
        Assert.StartsWith("%PDF-1.4", externalPdf);
        Assert.EndsWith("%%EOF\n", externalPdf);
        Assert.Contains("Opening Architecture Talk", externalPdf);
        Assert.Contains("Selojene", externalPdf);
        Assert.DoesNotContain("PIC:", externalPdf);
        Assert.DoesNotContain("Nabilah Salma Salsabila", externalPdf);
        Assert.DoesNotContain("Prepare stage mics", externalPdf);

        // 3. Single-day date filter
        var filteredAction = await ctrl.ExportRundownPdf(eventOpaqueId, type: "external", date: "2027-11-12");
        var filteredFile = Assert.IsType<FileContentResult>(filteredAction);
        var filteredPdf = Encoding.Latin1.GetString(filteredFile.FileContents);
        Assert.Contains("Opening Architecture Talk", filteredPdf);
        Assert.DoesNotContain("Gathering Dinner", filteredPdf);
    }
}
