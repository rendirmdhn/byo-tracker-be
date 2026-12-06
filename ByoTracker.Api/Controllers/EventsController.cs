using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ByoTracker.Api.Data;
using ByoTracker.Api.Dtos;
using ByoTracker.Api.Entities;
using ByoTracker.Api.Services;

namespace ByoTracker.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "Menu:events")]
public class EventsController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly CodeGeneratorService _codeGen;
    private readonly IOpaqueIdService _opaqueId;

    public EventsController(AppDbContext context, CodeGeneratorService codeGen, IOpaqueIdService opaqueId)
    {
        _context = context;
        _codeGen = codeGen;
        _opaqueId = opaqueId;
    }

    [HttpGet]
    public async Task<ActionResult<EventsPagedResponse>> GetEvents(
        [FromQuery] string? search,
        [FromQuery] int? year,
        [FromQuery] string? category,
        [FromQuery] string? status,
        [FromQuery] string? picUserId,
        [FromQuery] string? sortBy = "date_asc",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10)
    {
        var query = _context.Events
            .Include(e => e.PicUser)
            .Include(e => e.Tasks)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.ToLower();
            query = query.Where(e =>
                e.EventCode.ToLower().Contains(s) ||
                e.Title.ToLower().Contains(s) ||
                (e.Location != null && e.Location.ToLower().Contains(s)));
        }
        if (year.HasValue)
            query = query.Where(e => e.StartDate.Year == year.Value || e.EndDate.Year == year.Value);
        if (!string.IsNullOrWhiteSpace(category))
            query = query.Where(e => e.Category == category);
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(e => e.Status == status);
        if (!string.IsNullOrWhiteSpace(picUserId))
        {
            if (!_opaqueId.TryDecode(OpaqueScope.User, picUserId, out var decodedPicUserId))
            {
                return Ok(new EventsPagedResponse(
                    new List<EventListDto>(), 0, page, pageSize,
                    new EventSummaryMetricsDto(0, 0, 0, 0)));
            }
            query = query.Where(e => e.PicUser != null && e.PicUser.Id == decodedPicUserId);
        }

        query = sortBy == "date_desc"
            ? query.OrderByDescending(e => e.StartDate)
            : query.OrderBy(e => e.StartDate);

        var totalCount = await query.CountAsync();
        var pagedEvents = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var items = pagedEvents.Select(e => new EventListDto(
            _opaqueId.Encode(OpaqueScope.Event, e.Id),
            e.EventCode,
            e.Title,
            e.Category,
            e.StartDate,
            e.EndDate,
            EventWorkstreamHelper.ComputeActiveWorkstreams(e.Tasks),
            _opaqueId.EncodeNullable(OpaqueScope.User, e.PicUser?.Id),
            e.PicUser?.FullName ?? "Unassigned",
            ComputeProgress(e.Tasks),
            e.Status
        )).ToList();

        // Overall metrics
        var today = DateTime.UtcNow.Date;
        var totalEvents = await _context.Events.CountAsync();
        var upcomingEvents = await _context.Events.CountAsync(e => e.Status != "Completed" && e.StartDate >= today);
        var overdueTasks = await _context.EventTasks.CountAsync(t => t.Status != "Completed" && t.DueDate.HasValue && t.DueDate.Value.Date < today);
        var pendingApprovals = await _context.EventTasks.CountAsync(t => t.Status != "Completed" && (t.Status == "In Review" || t.RequiresReview));

        return Ok(new EventsPagedResponse(
            items, totalCount, page, pageSize,
            new EventSummaryMetricsDto(totalEvents, upcomingEvents, overdueTasks, pendingApprovals)));
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<EventDetailDto>> GetEvent(string id)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Event, id, out var eventId))
            return NotFound();

        return await GetEventByInternalId(eventId);
    }

    private async Task<ActionResult<EventDetailDto>> GetEventByInternalId(int eventId)
    {
        var ev = await _context.Events
            .Include(e => e.PicUser)
            .Include(e => e.Tasks)
            .Include(e => e.Milestones)
            .Include(e => e.Participants)
            .FirstOrDefaultAsync(e => e.Id == eventId);

        if (ev == null) return NotFound();

        var eventToken = _opaqueId.Encode(OpaqueScope.Event, ev.Id);

        var workstreams = EventWorkstreamHelper.DefaultWorkstreams.Select(ws =>
        {
            var wsTasks = ev.Tasks.Where(t => t.Workstream == ws).ToList();
            var completed = wsTasks.Count(t => t.Status == "Completed");
            var pct = wsTasks.Any() ? (int)Math.Round(completed * 100.0 / wsTasks.Count) : 0;
            return new WorkstreamProgressDto(ws, completed, wsTasks.Count, pct);
        }).ToList();

        var today = DateTime.UtcNow.Date;
        var attention = new List<DashboardAttentionItemDto>();
        foreach (var t in ev.Tasks.Where(t => t.Status != "Completed" && t.DueDate.HasValue && t.DueDate.Value.Date < today).Take(3))
            attention.Add(new DashboardAttentionItemDto(eventToken, $"Overdue: {t.TaskName}", t.Workstream, "high"));
        foreach (var t in ev.Tasks.Where(t => t.Status == "In Review" || (t.RequiresReview && t.Status != "Completed")).Take(3))
            attention.Add(new DashboardAttentionItemDto(eventToken, $"{t.TaskName} awaiting approval", t.Workstream, "medium"));

        var milestones = ev.Milestones
            .OrderBy(m => m.MilestoneDate)
            .Select(m => new MilestoneDto(_opaqueId.Encode(OpaqueScope.Milestone, m.Id), m.MilestoneDate, m.Title, m.IsCompleted))
            .ToList();

        return Ok(new EventDetailDto(
            eventToken, ev.EventCode, ev.Title, ev.Category, ev.Location,
            ev.EventType, ev.Status, ev.KickOffDate, ev.StartDate, ev.EndDate,
            _opaqueId.EncodeNullable(OpaqueScope.User, ev.PicUser?.Id), ev.PicUser?.FullName ?? "Unassigned",
            ev.Theme, ev.Description, ev.KeyObjectives,
            ev.EstimatedBudget, ev.CommittedBudget,
            ComputeProgress(ev.Tasks), workstreams, milestones, attention));
    }

    [HttpPost]
    public async Task<ActionResult<EventDetailDto>> CreateEvent([FromBody] CreateEventRequest req)
    {
        string? picUserCode = null;
        if (!string.IsNullOrWhiteSpace(req.PicUserId))
        {
            if (!_opaqueId.TryDecode(OpaqueScope.User, req.PicUserId, out var picId))
                return BadRequest(new { message = "Invalid Project Lead." });
            picUserCode = await _context.Users.Where(u => u.Id == picId).Select(u => u.UserCode).FirstOrDefaultAsync();
            if (picUserCode == null)
                return BadRequest(new { message = "Invalid Project Lead." });
        }

        var eventCode = await _codeGen.GenerateEventCodeAsync();

        var ev = new Event
        {
            EventCode       = eventCode,
            Title           = req.Title,
            Category        = req.Category,
            Location        = req.Location,
            EventType       = req.EventType,
            Phase           = string.Empty,
            Status          = req.Status,
            KickOffDate     = req.KickOffDate,
            StartDate       = req.StartDate,
            EndDate         = req.EndDate,
            PicUserCode     = picUserCode,
            Theme           = req.Theme,
            Description     = req.Description,
            KeyObjectives   = req.KeyObjectives,
            EstimatedBudget = req.EstimatedBudget,
            CommittedBudget = 0
        };

        _context.Events.Add(ev);
        await _context.SaveChangesAsync();

        return await GetEventByInternalId(ev.Id);
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<EventDetailDto>> UpdateEvent(string id, [FromBody] UpdateEventRequest req)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Event, id, out var eventId))
            return NotFound();

        var ev = await _context.Events.FindAsync(eventId);
        if (ev == null) return NotFound();

        string? picUserCode = null;
        if (!string.IsNullOrWhiteSpace(req.PicUserId))
        {
            if (!_opaqueId.TryDecode(OpaqueScope.User, req.PicUserId, out var picId))
                return BadRequest(new { message = "Invalid Project Lead." });
            picUserCode = await _context.Users.Where(u => u.Id == picId).Select(u => u.UserCode).FirstOrDefaultAsync();
            if (picUserCode == null)
                return BadRequest(new { message = "Invalid Project Lead." });
        }

        ev.Title           = req.Title;
        ev.Category        = req.Category;
        ev.Location        = req.Location;
        ev.EventType       = req.EventType;
        ev.Status          = req.Status;
        ev.KickOffDate     = req.KickOffDate;
        ev.StartDate       = req.StartDate;
        ev.EndDate         = req.EndDate;
        ev.PicUserCode     = picUserCode;
        ev.Theme           = req.Theme;
        ev.Description     = req.Description;
        ev.KeyObjectives   = req.KeyObjectives;
        ev.EstimatedBudget = req.EstimatedBudget;

        await _context.SaveChangesAsync();
        return await GetEventByInternalId(ev.Id);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteEvent(string id)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Event, id, out var eventId))
            return NotFound();

        var ev = await _context.Events.FindAsync(eventId);
        if (ev == null) return NotFound();

        _context.Events.Remove(ev);
        await _context.SaveChangesAsync();
        return NoContent();
    }

    // ---- Milestones ----
    [HttpPost("{id}/milestones")]
    public async Task<ActionResult<MilestoneDto>> CreateMilestone(string id, [FromBody] CreateMilestoneRequest req)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Event, id, out var eventId))
            return NotFound();

        var ev = await _context.Events.FirstOrDefaultAsync(e => e.Id == eventId);
        if (ev == null) return NotFound();

        var m = new EventMilestone
        {
            EventCode = ev.EventCode,
            MilestoneDate = req.MilestoneDate,
            Title = req.Title
        };
        _context.EventMilestones.Add(m);
        await _context.SaveChangesAsync();

        return Ok(new MilestoneDto(_opaqueId.Encode(OpaqueScope.Milestone, m.Id), m.MilestoneDate, m.Title, m.IsCompleted));
    }

    [HttpPatch("{id}/milestones/{milestoneId}/toggle")]
    public async Task<ActionResult<MilestoneDto>> ToggleMilestone(string id, string milestoneId)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Event, id, out var eventId) ||
            !_opaqueId.TryDecode(OpaqueScope.Milestone, milestoneId, out var decodedMilestoneId))
            return NotFound();

        var m = await _context.EventMilestones
            .FirstOrDefaultAsync(x => x.Id == decodedMilestoneId && x.Event.Id == eventId);
        if (m == null) return NotFound();

        m.IsCompleted = !m.IsCompleted;
        await _context.SaveChangesAsync();
        return Ok(new MilestoneDto(_opaqueId.Encode(OpaqueScope.Milestone, m.Id), m.MilestoneDate, m.Title, m.IsCompleted));
    }

    [HttpDelete("{id}/milestones/{milestoneId}")]
    public async Task<IActionResult> DeleteMilestone(string id, string milestoneId)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Event, id, out var eventId) ||
            !_opaqueId.TryDecode(OpaqueScope.Milestone, milestoneId, out var decodedMilestoneId))
            return NotFound();

        var m = await _context.EventMilestones
            .FirstOrDefaultAsync(x => x.Id == decodedMilestoneId && x.Event.Id == eventId);
        if (m == null) return NotFound();

        _context.EventMilestones.Remove(m);
        await _context.SaveChangesAsync();
        return NoContent();
    }

    private static int ComputeProgress(ICollection<EventTask> tasks) =>
        tasks.Any() ? (int)Math.Round(tasks.Count(t => t.Status == "Completed") * 100.0 / tasks.Count) : 0;
}
