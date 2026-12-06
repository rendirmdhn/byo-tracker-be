namespace ByoTracker.Api.Entities;

public class EventActivity : BaseEntity
{
    public string ActivityCode { get; set; } = string.Empty; // ACT-ID0001
    public string EventCode { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public DateTime ActivityDate { get; set; }
    public string StartTime { get; set; } = "09:00";         // HH:mm
    public string EndTime { get; set; } = "10:00";           // HH:mm
    public string ActivityType { get; set; } = "Talk Session";
    public string? PicUserCode { get; set; }
    public string Status { get; set; } = "Tentative";        // Tentative | Confirmed | Cancelled
    public string? Location { get; set; }
    public string? Address { get; set; }
    public string? GoogleMapsLink { get; set; }
    public bool RsvpEnabled { get; set; }
    public string? Notes { get; set; }

    // Invitation & RSVP configuration (Tahap 2)
    public string InvitationStatus { get; set; } = "Not Prepared"; // Not Prepared | Draft | Active | Closed
    public string? InvitationTitle { get; set; }
    public DateTime? RsvpDeadline { get; set; }
    public int MaxAttendeesPerInvitation { get; set; } = 1;       // 1 | 2
    public string? InvitationArtworkName { get; set; }
    public string? InvitationArtworkStorageType { get; set; }
    public string? InvitationArtworkPath { get; set; }
    public string? InvitationArtworkDriveFileId { get; set; }
    public string? InvitationArtworkUrl { get; set; }
    public string? InvitationMessage { get; set; }

    // Navigation
    public Event Event { get; set; } = null!;
    public User? PicUser { get; set; }
    public ICollection<EventActivityParticipant> Participants { get; set; } = new List<EventActivityParticipant>();
}
