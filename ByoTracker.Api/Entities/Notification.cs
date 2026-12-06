namespace ByoTracker.Api.Entities;

public class Notification : BaseEntity
{
    public string UserCode { get; set; } = string.Empty;
    public string? EventCode { get; set; }
    public string? ParticipantCode { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string TargetUrl { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public DateTime? ReadAt { get; set; }

    // Navigation
    public User User { get; set; } = null!;
    public Event? Event { get; set; }
    public EventParticipant? Participant { get; set; }
}
