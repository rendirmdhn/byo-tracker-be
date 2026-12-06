namespace ByoTracker.Api.Entities;

public class Event : BaseEntity
{
    public string EventCode { get; set; } = string.Empty;    // PR-ID0001
    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = "Exhibition";
    public string? Location { get; set; }
    public string EventType { get; set; } = "Invitation Only";
    public string Phase { get; set; } = string.Empty;
    public string Status { get; set; } = "Upcoming";         // Upcoming | Ongoing | At Risk | On Hold | Completed
    public DateTime? KickOffDate { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string? PicUserCode { get; set; }
    public string? Theme { get; set; }
    public string? Description { get; set; }
    public string? KeyObjectives { get; set; }
    public decimal EstimatedBudget { get; set; }
    public decimal CommittedBudget { get; set; }

    // Navigation
    public User? PicUser { get; set; }
    public ICollection<EventTask> Tasks { get; set; } = new List<EventTask>();
    public ICollection<EventMilestone> Milestones { get; set; } = new List<EventMilestone>();
    public ICollection<EventParticipant> Participants { get; set; } = new List<EventParticipant>();
    public ICollection<EventActivity> Activities { get; set; } = new List<EventActivity>();
}
