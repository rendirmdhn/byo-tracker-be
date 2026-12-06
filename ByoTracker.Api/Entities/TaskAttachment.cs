namespace ByoTracker.Api.Entities;

public class TaskAttachment : BaseEntity
{
    public string AttachmentCode { get; set; } = string.Empty;  // ATT-ID0001
    public string TaskCode { get; set; } = string.Empty;
    public string Category { get; set; } = "Attachment";        // Attachment | FinalDeliverable | MeetingSupportingDoc
    public string? MeetingCode { get; set; }
    public string Title { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = "application/octet-stream";
    public long FileSizeBytes { get; set; }
    public string StorageType { get; set; } = "Local";          // Local | GoogleDrive
    public string StoredPath { get; set; } = string.Empty;
    public string DriveFolderPath { get; set; } = string.Empty;
    public string? DriveFileId { get; set; }
    public string? DriveUrl { get; set; }

    // Navigation
    public EventTask Task { get; set; } = null!;
    public TaskMeeting? Meeting { get; set; }
}
