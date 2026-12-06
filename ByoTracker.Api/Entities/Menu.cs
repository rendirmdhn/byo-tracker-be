namespace ByoTracker.Api.Entities;

public class Menu : BaseEntity
{
    public string MenuCode { get; set; } = string.Empty;   // MNU-0001
    public string Key { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string? Icon { get; set; }
    public string? Route { get; set; }
    public string? GroupName { get; set; }
    public string? ParentCode { get; set; }
    public int SortOrder { get; set; }

    // Navigation
    public Menu? Parent { get; set; }
    public ICollection<Menu> Children { get; set; } = new List<Menu>();
    public ICollection<RoleMenuPermission> RoleMenuPermissions { get; set; } = new List<RoleMenuPermission>();
}
