namespace ByoTracker.Api.Entities;

public class Role : BaseEntity
{
    public string RoleCode { get; set; } = string.Empty;    // RL-ID0001
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Status { get; set; } = "Active";

    // Navigation
    public ICollection<User> Users { get; set; } = new List<User>();
    public ICollection<RoleMenuPermission> RoleMenuPermissions { get; set; } = new List<RoleMenuPermission>();
}
