namespace ByoTracker.Api.Entities;

public class TaskMeetingAttendee : BaseEntity
{
    public string MeetingCode { get; set; } = string.Empty;
    public string AttendeeType { get; set; } = "External";      // User | Contact | External
    public string? UserCode { get; set; }
    public string? ContactCode { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    // Navigation
    public TaskMeeting Meeting { get; set; } = null!;
    public User? User { get; set; }
    public Contact? Contact { get; set; }
}
