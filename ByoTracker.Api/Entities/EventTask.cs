namespace ByoTracker.Api.Entities;

public class EventTask : BaseEntity
{
    public string TaskCode { get; set; } = string.Empty;     // TSK-0001
    public string EventCode { get; set; } = string.Empty;
    public string TaskName { get; set; } = string.Empty;
    public string Workstream { get; set; } = "Concept & Program";
    public string? AssigneeUserCode { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? DueDate { get; set; }
    public string Priority { get; set; } = "Medium";         // High | Medium | Low
    public string Status { get; set; } = "To Do";            // To Do | In Progress | In Review | Completed
    public int Progress { get; set; }                        // 0..100
    public string? Description { get; set; }
    public bool RequiresReview { get; set; }
    public string? ApproverRole { get; set; }
    public bool RequiresMeeting { get; set; }
    public string? CompletionSummary { get; set; }
    public DateTime? CompletedAt { get; set; }

    // Navigation
    public Event Event { get; set; } = null!;
    public User? AssigneeUser { get; set; }
    public ICollection<TaskUpdate> Updates { get; set; } = new List<TaskUpdate>();
    public ICollection<TaskAttachment> Attachments { get; set; } = new List<TaskAttachment>();
    public ICollection<TaskMeeting> Meetings { get; set; } = new List<TaskMeeting>();
}
