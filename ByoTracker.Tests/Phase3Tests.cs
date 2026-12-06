using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ByoTracker.Api.Controllers;
using ByoTracker.Api.Data;
using ByoTracker.Api.Dtos;
using ByoTracker.Api.Entities;
using Xunit;

namespace ByoTracker.Tests;

public class Phase3Tests
{
    private static AppDbContext CreateInMemoryContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public async Task DashboardSummary_ReflectsLiveContentPipelineCounts()
    {
        await using var db = CreateInMemoryContext(nameof(DashboardSummary_ReflectsLiveContentPipelineCounts));

        db.Contents.AddRange(
            new Content { ContentCode = "CNT-ID0001", Title = "C1", Status = "Planned" },
            new Content { ContentCode = "CNT-ID0002", Title = "C2", Status = "Production" },
            new Content { ContentCode = "CNT-ID0003", Title = "C3", Status = "In Review" },
            new Content { ContentCode = "CNT-ID0004", Title = "C4", Status = "Revision" },
            new Content { ContentCode = "CNT-ID0005", Title = "C5", Status = "Scheduled" },
            new Content { ContentCode = "CNT-ID0006", Title = "C6", Status = "Published" },
            new Content { ContentCode = "CNT-ID0007", Title = "C7", Status = "Published" }
        );
        await db.SaveChangesAsync();

        var controller = new DashboardController(db);
        var result = await controller.GetSummary();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<DashboardSummaryDto>(ok.Value);

        Assert.Equal(1, dto.ContentPipeline.Planned);
        Assert.Equal(1, dto.ContentPipeline.InProduction);
        Assert.Equal(2, dto.ContentPipeline.InReview);
        Assert.Equal(1, dto.ContentPipeline.Scheduled);
        Assert.Equal(2, dto.ContentPipeline.Published);
        Assert.Equal(2, dto.PendingApprovalCount);
    }
}
