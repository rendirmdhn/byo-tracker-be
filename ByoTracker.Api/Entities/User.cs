namespace ByoTracker.Api.Entities;

public class User : BaseEntity
{
    public string UserCode { get; set; } = string.Empty;   // BYO-0001
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string RoleCode { get; set; } = string.Empty;
    public string Status { get; set; } = "Active";          // Active | Inactive
    public string? GoogleRefreshToken { get; set; }
    public bool GoogleCalendarConnected { get; set; }

    // Navigation
    public Role Role { get; set; } = null!;
}
