namespace ByoTracker.Api.Entities;

public abstract class BaseEntity : IAuditable
{
    public int Id { get; set; }
    public string CreatedBy { get; set; } = "SYSTEM";
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public string? ModifiedBy { get; set; }
    public DateTime? ModifiedDate { get; set; }
}
