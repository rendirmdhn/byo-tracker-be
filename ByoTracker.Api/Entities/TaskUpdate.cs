namespace ByoTracker.Api.Entities;

public class TaskUpdate : BaseEntity
{
    public string TaskCode { get; set; } = string.Empty;
    public string? AuthorUserCode { get; set; }
    public string Content { get; set; } = string.Empty;

    // Navigation
    public EventTask Task { get; set; } = null!;
    public User? AuthorUser { get; set; }
}
