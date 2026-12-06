namespace ByoTracker.Api.Entities;

public class EventParticipant : BaseEntity
{
    public string ParticipantCode { get; set; } = string.Empty; // PRT-0001
    public string EventCode { get; set; } = string.Empty;
    public string? ContactCode { get; set; }

    // Contact snapshot / display info
    public string FullName { get; set; } = string.Empty;
    public string? Organization { get; set; }
    public string? Profession { get; set; }
    public string? Email { get; set; }
    public string? Whatsapp { get; set; }
    public string? BasedIn { get; set; }

    // Participation details
    public string EventRole { get; set; } = "Guest";             // Speaker | Collaborator | Guest | Moderator | Media
    public string InvitationScope { get; set; } = "Full Program"; // Full Program | Partial | Dinner Only
    public string ApprovalStatus { get; set; } = "Pending";      // Pending | Approved | Rejected
    public string ParticipantStatus { get; set; } = "Suggested"; // Suggested | Approved to Invite | Not Approved | Contacted | Tentative | Confirmed | No Response | Declined | Cancelled
    public string FundingType { get; set; } = "Full-Funded";     // Full-Funded | Partial-Funded | Self-Funded
    public string? CoverageDetails { get; set; }
    public string DataStatus { get; set; } = "Not Requested";    // Not Requested | Awaiting Submission | Incomplete | Pending Review | Complete
    public string PublicToken { get; set; } = Guid.NewGuid().ToString("N");
    public DateTime? FormSubmittedAt { get; set; }
    public string? FormSubmittedBy { get; set; }

    // Personal & Booking Information
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? LegalFullName { get; set; }
    public string? Gender { get; set; }
    public string? Nationality { get; set; }
    public DateTime? DateOfBirth { get; set; }
    public string? IdentityDocumentType { get; set; }
    public string? IdentityDocumentName { get; set; }
    public string? IdentityDocumentStorageType { get; set; } // Staging | GoogleDrive | Local
    public string? IdentityDocumentPath { get; set; }
    public string? IdentityDocumentDriveFileId { get; set; }
    public string? IdentityDocumentUrl { get; set; }
    public string? IdentityDocumentContentType { get; set; }

    // Travel Requirements (Inbound & Outbound)
    public bool RequiresInboundTravel { get; set; }
    public string? InboundTravelMode { get; set; }
    public string? DepartureCity { get; set; }
    public string? DepartureAirport { get; set; }
    public DateTime? PreferredArrival { get; set; }
    public string? PreferredArrivalTime { get; set; }
    public string? InboundTravelNotes { get; set; }

    public bool RequiresOutboundTravel { get; set; }
    public string? OutboundTravelMode { get; set; }
    public string? ReturnDestination { get; set; }
    public string? ArrivalAirport { get; set; }
    public DateTime? PreferredDeparture { get; set; }
    public string? PreferredDepartureTime { get; set; }
    public string? OutboundTravelNotes { get; set; }
    public string? TravelPreferences { get; set; }

    // Accommodation Requirements
    public bool RequiresAccommodation { get; set; }
    public DateTime? CheckIn { get; set; }
    public DateTime? CheckOut { get; set; }
    public string? RoomPreference { get; set; }
    public string? AccommodationNotes { get; set; }

    // Other Requirements
    public string? DietaryRestrictions { get; set; }
    public string? AdditionalNotes { get; set; }
    public bool PrivacyAcknowledged { get; set; }

    // Navigation
    public Event Event { get; set; } = null!;
    public Contact? Contact { get; set; }
}
