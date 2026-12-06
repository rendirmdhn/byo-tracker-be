namespace ByoTracker.Api.Entities;

public class EventActivityParticipant : BaseEntity
{
    public string ActivityCode { get; set; } = string.Empty;
    public string ContactCode { get; set; } = string.Empty;
    public string Scope { get; set; } = "Others";            // Full Program | Partial Program | Dinner Only | Others
    public string RsvpStatus { get; set; } = "Pending";      // Pending | Attending | Declined | Cancelled

    // Invitation & RSVP response fields (Tahap 2)
    public string RsvpToken { get; set; } = Guid.NewGuid().ToString("N");
    public bool IsInvitedRecipient { get; set; }
    public DateTime? InvitationSentAt { get; set; }
    public int ConfirmedPax { get; set; }
    public string? DietaryRequirements { get; set; }
    public string? AdditionalGuestName { get; set; }
    public string? AdditionalGuestDietary { get; set; }
    public DateTime? RespondedAt { get; set; }
    public string? RespondedBy { get; set; }

    // Navigation
    public EventActivity Activity { get; set; } = null!;
    public Contact Contact { get; set; } = null!;
}
