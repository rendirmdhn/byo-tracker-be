namespace ByoTracker.Api.Entities;

public class RoleMenuPermission : IAuditable
{
    public string RoleCode { get; set; } = string.Empty;
    public string MenuCode { get; set; } = string.Empty;

    // Navigation
    public Role Role { get; set; } = null!;
    public Menu Menu { get; set; } = null!;

    // Audit columns
    public string CreatedBy { get; set; } = "SYSTEM";
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public string? ModifiedBy { get; set; }
    public DateTime? ModifiedDate { get; set; }
}
