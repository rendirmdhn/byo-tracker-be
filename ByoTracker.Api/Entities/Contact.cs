namespace ByoTracker.Api.Entities;

public class Contact : BaseEntity
{
    public string ContactCode { get; set; } = string.Empty;  // CT-ID0001
    public string FullName { get; set; } = string.Empty;
    public string? Organization { get; set; }
    public string? Profession { get; set; }
    public string? Email { get; set; }
    public string? Whatsapp { get; set; }
    public string? BasedIn { get; set; }
    public string? Notes { get; set; }

    // Navigation
    public ICollection<EventParticipant> EventParticipations { get; set; } = new List<EventParticipant>();
}
