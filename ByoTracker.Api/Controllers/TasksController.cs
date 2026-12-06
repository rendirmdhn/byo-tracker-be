using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ByoTracker.Api.Data;
using ByoTracker.Api.Dtos;
using ByoTracker.Api.Entities;
using ByoTracker.Api.Services;

namespace ByoTracker.Api.Controllers;

[ApiController]
[Authorize]
public class TasksController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly CodeGeneratorService _codeGen;
    private readonly IOpaqueIdService _opaqueId;
    private readonly ITaskDocumentStorageService _docStorage;

    public TasksController(
        AppDbContext context,
        CodeGeneratorService codeGen,
        IOpaqueIdService opaqueId,
        ITaskDocumentStorageService docStorage)
    {
        _context = context;
        _codeGen = codeGen;
        _opaqueId = opaqueId;
        _docStorage = docStorage;
    }

    [HttpGet("api/events/{eventId}/tasks")]
    [Authorize(Policy = "Menu:events")]
    public async Task<ActionResult<List<EventTaskDto>>> GetEventTasks(
        string eventId,
        [FromQuery] string? search,
        [FromQuery] string? assigneeId,
        [FromQuery] string? status,
        [FromQuery] string? priority,
        [FromQuery] string? workstream)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Event, eventId, out var decodedEventId))
            return NotFound();

        var query = _context.EventTasks
            .Include(t => t.Event)
            .Include(t => t.AssigneeUser)
            .Include(t => t.Updates)
            .Include(t => t.Attachments)
            .Include(t => t.Meetings)
            .Where(t => t.Event.Id == decodedEventId);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.ToLower();
            query = query.Where(t => t.TaskName.ToLower().Contains(s) || t.TaskCode.ToLower().Contains(s));
        }
        if (!string.IsNullOrWhiteSpace(assigneeId))
        {
            if (!_opaqueId.TryDecode(OpaqueScope.User, assigneeId, out var decodedAssigneeId))
                return Ok(new List<EventTaskDto>());
            query = query.Where(t => t.AssigneeUser != null && t.AssigneeUser.Id == decodedAssigneeId);
        }
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(t => t.Status == status);
        if (!string.IsNullOrWhiteSpace(priority))
            query = query.Where(t => t.Priority == priority);
        if (!string.IsNullOrWhiteSpace(workstream))
            query = query.Where(t => t.Workstream == workstream);

        var entities = await query
            .OrderBy(t => t.DueDate ?? DateTime.MaxValue)
            .ThenBy(t => t.Id)
            .ToListAsync();

        return Ok(entities.Select(ToDto).ToList());
    }

    [HttpGet("api/my-tasks")]
    public async Task<ActionResult<List<EventTaskDto>>> GetMyTasks()
    {
        var currentUserCode = User.GetUserCode();
        var entities = await _context.EventTasks
            .Include(t => t.Event)
            .Include(t => t.AssigneeUser)
            .Include(t => t.Updates)
            .Include(t => t.Attachments)
            .Include(t => t.Meetings)
            .Where(t => t.AssigneeUserCode == currentUserCode)
            .OrderBy(t => t.Status == "Completed")
            .ThenBy(t => t.DueDate ?? DateTime.MaxValue)
            .ToListAsync();

        return Ok(entities.Select(ToDto).ToList());
    }

    [HttpPost("api/events/{eventId}/tasks")]
    [Authorize(Policy = "Menu:events")]
    public async Task<ActionResult<EventTaskDto>> CreateTask(string eventId, [FromBody] SaveTaskRequest req)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Event, eventId, out var decodedEventId))
            return NotFound();

        var ev = await _context.Events.FindAsync(decodedEventId);
        if (ev == null) return NotFound();

        string? assigneeUserCode = null;
        if (!string.IsNullOrWhiteSpace(req.AssigneeUserId))
        {
            if (!_opaqueId.TryDecode(OpaqueScope.User, req.AssigneeUserId, out var decodedAssigneeId))
                return BadRequest(new { message = "Invalid assignee." });
            assigneeUserCode = await _context.Users.Where(u => u.Id == decodedAssigneeId).Select(u => u.UserCode).FirstOrDefaultAsync();
            if (assigneeUserCode == null)
                return BadRequest(new { message = "Invalid assignee." });
        }

        var taskCode = await _codeGen.GenerateTaskCodeAsync();
        var progress = ProgressForStatus(req.Status);

        var task = new EventTask
        {
            TaskCode         = taskCode,
            EventCode        = ev.EventCode,
            TaskName         = req.TaskName,
            Workstream       = req.Workstream,
            AssigneeUserCode = assigneeUserCode,
            StartDate        = req.StartDate,
            DueDate          = req.DueDate,
            Priority         = req.Priority,
            Status           = req.Status,
            Progress         = progress,
            Description      = req.Description,
            RequiresReview   = req.RequiresReview,
            ApproverRole     = req.RequiresReview ? req.ApproverRole : null,
            RequiresMeeting  = req.RequiresMeeting
        };

        _context.EventTasks.Add(task);
        await _context.SaveChangesAsync();

        var created = await _context.EventTasks
            .Include(t => t.Event)
            .Include(t => t.AssigneeUser)
            .Include(t => t.Updates)
            .Include(t => t.Attachments)
            .Include(t => t.Meetings)
            .FirstAsync(t => t.Id == task.Id);

        return Ok(ToDto(created));
    }

    [HttpPut("api/tasks/{id}")]
    [Authorize(Policy = "Menu:events")]
    public async Task<ActionResult<EventTaskDto>> UpdateTask(string id, [FromBody] SaveTaskRequest req)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Task, id, out var taskId))
            return NotFound();

        var task = await _context.EventTasks
            .Include(t => t.Event)
            .Include(t => t.AssigneeUser)
            .Include(t => t.Updates)
            .Include(t => t.Attachments)
            .Include(t => t.Meetings)
            .FirstOrDefaultAsync(t => t.Id == taskId);
        if (task == null) return NotFound();

        string? assigneeUserCode = null;
        if (!string.IsNullOrWhiteSpace(req.AssigneeUserId))
        {
            if (!_opaqueId.TryDecode(OpaqueScope.User, req.AssigneeUserId, out var decodedAssigneeId))
                return BadRequest(new { message = "Invalid assignee." });
            assigneeUserCode = await _context.Users.Where(u => u.Id == decodedAssigneeId).Select(u => u.UserCode).FirstOrDefaultAsync();
            if (assigneeUserCode == null)
                return BadRequest(new { message = "Invalid assignee." });
        }

        task.TaskName         = req.TaskName;
        task.Workstream       = req.Workstream;
        task.AssigneeUserCode = assigneeUserCode;
        task.StartDate        = req.StartDate;
        task.DueDate          = req.DueDate;
        task.Priority         = req.Priority;
        task.Status           = req.Status;
        task.Progress         = ProgressForStatus(req.Status);
        task.Description      = req.Description;
        task.RequiresReview   = req.RequiresReview;
        task.ApproverRole     = req.RequiresReview ? req.ApproverRole : null;
        task.RequiresMeeting  = req.RequiresMeeting;
        if (task.Status == "Completed" && !task.CompletedAt.HasValue)
            task.CompletedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        await _context.Entry(task).Reference(t => t.AssigneeUser).LoadAsync();
        return Ok(ToDto(task));
    }

    [HttpGet("api/tasks/{id}/details")]
    public async Task<ActionResult<TaskDetailDto>> GetTaskDetails(string id)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Task, id, out var taskId))
            return NotFound();

        var task = await LoadTaskDetailsQuery()
            .FirstOrDefaultAsync(t => t.Id == taskId);
        if (task == null) return NotFound();

        var creatorName = await ResolveUserFullNameAsync(task.CreatedBy);
        return Ok(ToDetailDto(task, creatorName));
    }

    [HttpPost("api/tasks/{id}/updates")]
    public async Task<ActionResult<TaskUpdateDto>> AddTaskUpdate(string id, [FromBody] AddTaskUpdateRequest req)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Task, id, out var taskId))
            return NotFound();

        if (string.IsNullOrWhiteSpace(req.Content))
            return BadRequest(new { message = "Progress update text is required." });

        var task = await _context.EventTasks.FirstOrDefaultAsync(t => t.Id == taskId);
        if (task == null) return NotFound();

        var currentUserCode = User.GetUserCode();
        var author = !string.IsNullOrWhiteSpace(currentUserCode)
            ? await _context.Users.FirstOrDefaultAsync(u => u.UserCode == currentUserCode)
            : null;

        var update = new TaskUpdate
        {
            TaskCode       = task.TaskCode,
            AuthorUserCode = author?.UserCode,
            Content        = req.Content.Trim()
        };

        _context.TaskUpdates.Add(update);
        task.ModifiedDate = DateTime.UtcNow;
        task.ModifiedBy = currentUserCode ?? "SYSTEM";
        await _context.SaveChangesAsync();

        var authorName = author?.FullName ?? User.FindFirst("fullName")?.Value ?? "System";
        return Ok(new TaskUpdateDto(
            _opaqueId.Encode(OpaqueScope.TaskUpdate, update.Id),
            authorName,
            GetInitials(authorName),
            update.Content,
            update.CreatedDate
        ));
    }

    [HttpPost("api/tasks/{id}/attachments")]
    [RequestSizeLimit(25 * 1024 * 1024)]
    public async Task<ActionResult<TaskAttachmentDto>> UploadTaskAttachment(
        string id,
        IFormFile file,
        [FromForm] string? title,
        [FromForm] string? category)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Task, id, out var taskId))
            return NotFound();

        var task = await _context.EventTasks
            .Include(t => t.Event)
            .FirstOrDefaultAsync(t => t.Id == taskId);
        if (task == null) return NotFound();

        var normalizedCategory = category is "FinalDeliverable" or "MeetingSupportingDoc"
            ? category
            : "Attachment";

        try
        {
            var saved = await _docStorage.SaveLocalAsync(file, task.Event, task, normalizedCategory);
            var code = await _codeGen.GenerateAttachmentCodeAsync();

            var attachment = new TaskAttachment
            {
                AttachmentCode  = code,
                TaskCode        = task.TaskCode,
                Category        = normalizedCategory,
                Title           = string.IsNullOrWhiteSpace(title) ? Path.GetFileNameWithoutExtension(file.FileName) : title.Trim(),
                FileName        = saved.FileName,
                ContentType     = saved.ContentType,
                FileSizeBytes   = saved.FileSizeBytes,
                StorageType     = saved.StorageType,
                StoredPath      = saved.StoredPath,
                DriveFolderPath = saved.DriveFolderPath
            };

            _context.TaskAttachments.Add(attachment);
            task.ModifiedDate = DateTime.UtcNow;
            task.ModifiedBy = User.GetUserCode() ?? "SYSTEM";
            await _context.SaveChangesAsync();

            return Ok(ToAttachmentDto(attachment));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("api/task-attachments/{attachmentId}/download")]
    public async Task<IActionResult> DownloadTaskAttachment(string attachmentId)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.TaskAttachment, attachmentId, out var decodedId))
            return NotFound();

        var attachment = await _context.TaskAttachments.FirstOrDefaultAsync(a => a.Id == decodedId);
        if (attachment == null) return NotFound();

        var doc = await _docStorage.OpenDownloadAsync(attachment);
        if (doc == null) return NotFound(new { message = "Attachment file not found on storage." });

        return File(doc.Value.Stream, doc.Value.ContentType, doc.Value.FileName);
    }

    [HttpDelete("api/task-attachments/{attachmentId}")]
    [Authorize(Policy = "Menu:events")]
    public async Task<IActionResult> DeleteTaskAttachment(string attachmentId)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.TaskAttachment, attachmentId, out var decodedId))
            return NotFound();

        var attachment = await _context.TaskAttachments.FindAsync(decodedId);
        if (attachment == null) return NotFound();

        await _docStorage.DeleteLocalAsync(attachment.StoredPath);
        _context.TaskAttachments.Remove(attachment);
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("api/tasks/{id}/complete")]
    public async Task<ActionResult<TaskDetailDto>> CompleteTask(string id, [FromBody] CompleteTaskRequest req)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Task, id, out var taskId))
            return NotFound();

        if (string.IsNullOrWhiteSpace(req.CompletionSummary))
            return BadRequest(new { message = "Completion Summary is required." });

        var task = await LoadTaskDetailsQuery()
            .FirstOrDefaultAsync(t => t.Id == taskId);
        if (task == null) return NotFound();

        task.Status = "Completed";
        task.Progress = 100;
        task.CompletionSummary = req.CompletionSummary.Trim();
        task.CompletedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        var creatorName = await ResolveUserFullNameAsync(task.CreatedBy);
        return Ok(ToDetailDto(task, creatorName));
    }

    [HttpPatch("api/tasks/{id}/toggle")]
    public async Task<ActionResult<EventTaskDto>> ToggleTask(string id)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Task, id, out var taskId))
            return NotFound();

        var task = await _context.EventTasks
            .Include(t => t.Event)
            .Include(t => t.AssigneeUser)
            .Include(t => t.Updates)
            .Include(t => t.Attachments)
            .Include(t => t.Meetings)
            .FirstOrDefaultAsync(t => t.Id == taskId);
        if (task == null) return NotFound();

        if (task.Status == "Completed")
        {
            task.Status = "In Progress";
            task.Progress = 50;
        }
        else
        {
            task.Status = "Completed";
            task.Progress = 100;
            task.CompletedAt ??= DateTime.UtcNow;
        }

        await _context.SaveChangesAsync();
        return Ok(ToDto(task));
    }

    [HttpDelete("api/tasks/{id}")]
    [Authorize(Policy = "Menu:events")]
    public async Task<IActionResult> DeleteTask(string id)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Task, id, out var taskId))
            return NotFound();

        var task = await _context.EventTasks
            .Include(t => t.Attachments)
            .FirstOrDefaultAsync(t => t.Id == taskId);
        if (task == null) return NotFound();

        foreach (var att in task.Attachments)
            await _docStorage.DeleteLocalAsync(att.StoredPath);

        _context.EventTasks.Remove(task);
        await _context.SaveChangesAsync();
        return NoContent();
    }

    private IQueryable<EventTask> LoadTaskDetailsQuery() =>
        _context.EventTasks
            .Include(t => t.Event)
            .Include(t => t.AssigneeUser)
            .Include(t => t.Updates)
                .ThenInclude(u => u.AuthorUser)
            .Include(t => t.Attachments)
            .Include(t => t.Meetings)
                .ThenInclude(m => m.Attendees)
                    .ThenInclude(a => a.User)
            .Include(t => t.Meetings)
                .ThenInclude(m => m.Attendees)
                    .ThenInclude(a => a.Contact)
            .Include(t => t.Meetings)
                .ThenInclude(m => m.SupportingAttachments);

    private async Task<string> ResolveUserFullNameAsync(string? userCode)
    {
        if (string.IsNullOrWhiteSpace(userCode) || userCode == "SYSTEM")
            return "System";
        return await _context.Users
            .Where(u => u.UserCode == userCode)
            .Select(u => u.FullName)
            .FirstOrDefaultAsync() ?? userCode;
    }

    private static int ProgressForStatus(string status) => status switch
    {
        "Completed" => 100,
        "In Review" => 80,
        "In Progress" => 50,
        _ => 0,
    };

    private EventTaskDto ToDto(EventTask t) => new(
        _opaqueId.Encode(OpaqueScope.Task, t.Id),
        t.TaskCode,
        _opaqueId.Encode(OpaqueScope.Event, t.Event.Id),
        t.Event.Title,
        t.TaskName,
        t.Workstream,
        _opaqueId.EncodeNullable(OpaqueScope.User, t.AssigneeUser?.Id),
        t.AssigneeUser?.FullName ?? "Unassigned",
        t.StartDate,
        t.DueDate,
        t.Priority,
        t.Status,
        t.Progress,
        t.Description,
        t.RequiresReview,
        t.ApproverRole,
        t.RequiresMeeting,
        t.CompletionSummary,
        t.CompletedAt,
        t.Updates.Count,
        t.Attachments.Count,
        t.Meetings.Count
    );

    private TaskAttachmentDto ToAttachmentDto(TaskAttachment a) =>
        TaskMeetingsController.ToAttachmentDto(a, _opaqueId);

    private TaskDetailDto ToDetailDto(EventTask t, string createdByName)
    {
        var assigneeName = t.AssigneeUser?.FullName ?? "Unassigned";
        return new TaskDetailDto(
            _opaqueId.Encode(OpaqueScope.Task, t.Id),
            t.TaskCode,
            _opaqueId.Encode(OpaqueScope.Event, t.Event.Id),
            t.Event.EventCode,
            t.Event.Title,
            t.TaskName,
            t.Workstream,
            _opaqueId.EncodeNullable(OpaqueScope.User, t.AssigneeUser?.Id),
            assigneeName,
            GetInitials(t.AssigneeUser?.FullName),
            t.StartDate,
            t.DueDate,
            t.Priority,
            t.Status,
            t.Progress,
            t.Description,
            t.RequiresReview,
            t.ApproverRole,
            t.RequiresMeeting,
            t.CompletionSummary,
            t.CompletedAt,
            createdByName,
            t.CreatedDate,
            t.ModifiedDate,
            t.Updates
                .OrderByDescending(u => u.CreatedDate)
                .ThenByDescending(u => u.Id)
                .Select(u =>
                {
                    var authorName = u.AuthorUser?.FullName ?? "System";
                    return new TaskUpdateDto(
                        _opaqueId.Encode(OpaqueScope.TaskUpdate, u.Id),
                        authorName,
                        GetInitials(authorName),
                        u.Content,
                        u.CreatedDate
                    );
                })
                .ToList(),
            t.Attachments
                .OrderByDescending(a => a.CreatedDate)
                .ThenByDescending(a => a.Id)
                .Select(ToAttachmentDto)
                .ToList(),
            t.Meetings
                .OrderBy(m => m.MeetingDate ?? DateTime.MaxValue)
                .ThenBy(m => m.StartTime)
                .ThenBy(m => m.Id)
                .Select(m => TaskMeetingsController.ToMeetingDto(m, _opaqueId))
                .ToList()
        );
    }

    private static string GetInitials(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName)) return "--";
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 1) return parts[0][..Math.Min(2, parts[0].Length)].ToUpperInvariant();
        return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[^1][0])}";
    }
}
