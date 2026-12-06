namespace ByoTracker.Api.Entities;

public class EventMilestone : BaseEntity
{
    public string EventCode { get; set; } = string.Empty;
    public DateTime MilestoneDate { get; set; }
    public string Title { get; set; } = string.Empty;
    public bool IsCompleted { get; set; }

    // Navigation
    public Event Event { get; set; } = null!;
}
