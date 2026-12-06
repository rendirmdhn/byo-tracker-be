namespace ByoTracker.Api.Entities;

public class TaskMeeting : BaseEntity
{
    public string MeetingCode { get; set; } = string.Empty;     // MTG-ID0001
    public string TaskCode { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public DateTime? MeetingDate { get; set; }
    public string? StartTime { get; set; }                      // HH:mm
    public string? EndTime { get; set; }                        // HH:mm
    public string Timezone { get; set; } = "Asia/Jakarta (WIB)";
    public string MeetingType { get; set; } = "Online";         // Offline | Online | Hybrid
    public string Status { get; set; } = "Not Scheduled";       // Not Scheduled | Scheduled | Completed
    public bool GenerateGoogleMeet { get; set; }
    public string? GoogleMeetLink { get; set; }
    public string? GoogleCalendarEventId { get; set; }
    public string? LocationName { get; set; }
    public string? VenueAddress { get; set; }
    public string? GoogleMapsLink { get; set; }
    public string? Agenda { get; set; }
    public string? Outcome { get; set; }
    public string? SupportingDocLink { get; set; }

    // Navigation
    public EventTask Task { get; set; } = null!;
    public ICollection<TaskMeetingAttendee> Attendees { get; set; } = new List<TaskMeetingAttendee>();
    public ICollection<TaskAttachment> SupportingAttachments { get; set; } = new List<TaskAttachment>();
}
