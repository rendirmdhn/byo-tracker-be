using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ByoTracker.Api.Data;
using ByoTracker.Api.Dtos;
using ByoTracker.Api.Services;

namespace ByoTracker.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class DashboardController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IOpaqueIdService _opaqueId;

    public DashboardController(AppDbContext context, IOpaqueIdService opaqueId)
    {
        _context = context;
        _opaqueId = opaqueId;
    }

    [HttpGet]
    public async Task<ActionResult<DashboardSummaryDto>> GetSummary()
    {
        var currentUserCode = User.GetUserCode();
        var today = DateTime.UtcNow.Date;
        var weekEnd = today.AddDays(7);

        var events = await _context.Events
            .Include(e => e.Tasks)
            .ToListAsync();

        var allTasks = await _context.EventTasks
            .Include(t => t.Event)
            .ToListAsync();

        var contents = await _context.Contents
            .Include(c => c.RelatedEvent)
            .ToListAsync();

        var activeEvents = events.Where(e => e.Status != "Completed").ToList();
        var openTasks = allTasks.Where(t => t.Status != "Completed").ToList();
        var myOpenTasks = openTasks.Where(t => t.AssigneeUserCode == currentUserCode).ToList();
        var myDueThisWeek = myOpenTasks.Count(t => t.DueDate.HasValue && t.DueDate.Value.Date <= weekEnd);
        var overdueTasks = openTasks.Where(t => t.DueDate.HasValue && t.DueDate.Value.Date < today).ToList();
        var reviewTasks = openTasks.Where(t => t.Status == "In Review" || t.RequiresReview).ToList();
        var reviewContents = contents.Where(c => c.Status == "In Review" || c.Status == "Revision").ToList();

        var pendingApprovalCount = reviewTasks.Count + reviewContents.Count;

        var myTaskItems = (myOpenTasks.Any() ? myOpenTasks : openTasks)
            .OrderBy(t => t.DueDate ?? DateTime.MaxValue)
            .Take(5)
            .Select(t => new DashboardTaskItemDto(
                _opaqueId.Encode(OpaqueScope.Task, t.Id),
                _opaqueId.Encode(OpaqueScope.Event, t.Event.Id),
                t.TaskName, t.Event.Title, t.DueDate, t.Status))
            .ToList();

        var upcomingEvents = events
            .Where(e => e.Status != "Completed")
            .OrderBy(e => e.StartDate)
            .Take(4)
            .Select(e => new DashboardEventItemDto(
                _opaqueId.Encode(OpaqueScope.Event, e.Id),
                e.EventCode,
                e.Title,
                EventWorkstreamHelper.ComputeActiveWorkstreams(e.Tasks),
                e.StartDate))
            .ToList();

        var activeProjects = activeEvents
            .OrderByDescending(e => e.Tasks.Count)
            .ThenBy(e => e.StartDate)
            .Take(4)
            .Select(e => new DashboardProjectItemDto(
                _opaqueId.Encode(OpaqueScope.Event, e.Id),
                e.Title,
                EventWorkstreamHelper.ComputeActiveWorkstreams(e.Tasks),
                e.Tasks.Any() ? (int)Math.Round(e.Tasks.Count(t => t.Status == "Completed") * 100.0 / e.Tasks.Count) : 0))
            .ToList();

        var attention = new List<DashboardAttentionItemDto>();
        foreach (var t in overdueTasks.Take(3))
        {
            attention.Add(new DashboardAttentionItemDto(
                _opaqueId.Encode(OpaqueScope.Event, t.Event.Id),
                $"Overdue: {t.TaskName}",
                t.Event.Title,
                "high"));
        }
        foreach (var t in reviewTasks.Where(r => !overdueTasks.Contains(r)).Take(2))
        {
            attention.Add(new DashboardAttentionItemDto(
                _opaqueId.Encode(OpaqueScope.Event, t.Event.Id),
                $"Awaiting review: {t.TaskName}",
                t.Event.Title,
                "medium"));
        }
        foreach (var c in reviewContents.Take(2))
        {
            attention.Add(new DashboardAttentionItemDto(
                _opaqueId.EncodeNullable(OpaqueScope.Event, c.RelatedEvent?.Id),
                $"Content {c.Status}: {c.Title}",
                $"Online Branding ({c.Platform})",
                "medium"));
        }

        var pipeline = new ContentPipelineCountsDto(
            contents.Count(c => c.Status == "Planned"),
            contents.Count(c => c.Status == "Production"),
            contents.Count(c => c.Status == "In Review" || c.Status == "Revision"),
            contents.Count(c => c.Status == "Scheduled"),
            contents.Count(c => c.Status == "Published")
        );

        return Ok(new DashboardSummaryDto(
            activeEvents.Count,
            myOpenTasks.Count,
            myDueThisWeek,
            overdueTasks.Count,
            pendingApprovalCount,
            myTaskItems,
            upcomingEvents,
            activeProjects,
            attention.Take(5).ToList(),
            pipeline
        ));
    }
}
