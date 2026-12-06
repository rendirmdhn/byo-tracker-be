using System.Text.RegularExpressions;
using ByoTracker.Api.Entities;

namespace ByoTracker.Api.Services;

public record TaskDocumentSaveResult(
    string FileName,
    string ContentType,
    long FileSizeBytes,
    string StorageType,
    string StoredPath,
    string DriveFolderPath);

public interface ITaskDocumentStorageService
{
    Task<TaskDocumentSaveResult> SaveLocalAsync(
        IFormFile file,
        Event ev,
        EventTask task,
        string category,
        CancellationToken ct = default);

    Task<(Stream Stream, string FileName, string ContentType)?> OpenDownloadAsync(
        TaskAttachment attachment,
        CancellationToken ct = default);

    Task DeleteLocalAsync(string? storedPath, CancellationToken ct = default);
}

public class TaskDocumentStorageService : ITaskDocumentStorageService
{
    private static readonly Dictionary<string, string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"]  = "application/pdf",
        [".doc"]  = "application/msword",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".xls"]  = "application/vnd.ms-excel",
        [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        [".ppt"]  = "application/vnd.ms-powerpoint",
        [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
        [".csv"]  = "text/csv",
        [".txt"]  = "text/plain",
        [".jpg"]  = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"]  = "image/png",
        [".webp"] = "image/webp",
        [".zip"]  = "application/zip",
    };

    private const long MaxFileSizeBytes = 25 * 1024 * 1024; // 25 MB

    private readonly IConfiguration _config;
    private readonly IWebHostEnvironment _env;

    public TaskDocumentStorageService(IConfiguration config, IWebHostEnvironment env)
    {
        _config = config;
        _env = env;
    }

    public async Task<TaskDocumentSaveResult> SaveLocalAsync(
        IFormFile file,
        Event ev,
        EventTask task,
        string category,
        CancellationToken ct = default)
    {
        if (file == null || file.Length == 0)
            throw new InvalidOperationException("Uploaded file is empty.");

        if (file.Length > MaxFileSizeBytes)
            throw new InvalidOperationException("File size cannot exceed 25 MB.");

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedContentTypes.TryGetValue(ext, out var contentType))
            throw new InvalidOperationException("Unsupported file type. Allowed: PDF, Word, Excel, PowerPoint, CSV, TXT, JPG, PNG, WEBP, ZIP.");

        var eventFolder = $"{SanitizeSegment(ev.EventCode, "EVENT", 20)}_{SanitizeSegment(ev.Title, "Event", 60)}";
        var taskFolder = $"{SanitizeSegment(task.TaskCode, "TASK", 20)}_{SanitizeSegment(task.TaskName, "Task", 60)}";
        var subFolder = ResolveSubFolder(category);

        var driveRoot = (_config["GoogleDrive:EventInitiativesRootPath"] ?? "BYO-Living-Tracker/Event-Initiatives").TrimEnd('/');
        var driveFolderPath = $"{driveRoot}/{eventFolder}/{taskFolder}/{subFolder}/";

        var baseName = SanitizeSegment(Path.GetFileNameWithoutExtension(file.FileName), "document", 60);
        var stamp = GetWibNow().ToString("yyyyMMdd-HHmmss");
        var storedFileName = $"{baseName}-{stamp}{ext}";

        var relPath = Path.Combine("Event-Initiatives", eventFolder, taskFolder, subFolder, storedFileName)
            .Replace('\\', '/');
        var fullPath = Path.Combine(GetLocalRootDirectory(), "Event-Initiatives", eventFolder, taskFolder, subFolder, storedFileName);

        var dir = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(dir);

        await using (var fs = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            await file.CopyToAsync(fs, ct);
        }

        return new TaskDocumentSaveResult(
            storedFileName,
            contentType,
            file.Length,
            "Local",
            relPath,
            driveFolderPath);
    }

    public Task<(Stream Stream, string FileName, string ContentType)?> OpenDownloadAsync(
        TaskAttachment attachment,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(attachment.StoredPath))
            return Task.FromResult<(Stream, string, string)?>(null);

        var fullPath = Path.Combine(
            GetLocalRootDirectory(),
            attachment.StoredPath.Replace('/', Path.DirectorySeparatorChar));

        if (!File.Exists(fullPath))
            return Task.FromResult<(Stream, string, string)?>(null);

        Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var contentType = string.IsNullOrWhiteSpace(attachment.ContentType)
            ? "application/octet-stream"
            : attachment.ContentType;
        return Task.FromResult<(Stream, string, string)?>((stream, attachment.FileName, contentType));
    }

    public Task DeleteLocalAsync(string? storedPath, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(storedPath))
            return Task.CompletedTask;

        try
        {
            var fullPath = Path.Combine(
                GetLocalRootDirectory(),
                storedPath.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(fullPath))
                File.Delete(fullPath);
        }
        catch
        {
            // best-effort cleanup
        }
        return Task.CompletedTask;
    }

    private string ResolveSubFolder(string category) => category switch
    {
        "MeetingSupportingDoc" => _config["GoogleDrive:TaskMeetingSupportingDocFolder"] ?? "Supporting-Document-Meeting",
        "FinalDeliverable" => _config["GoogleDrive:TaskFinalDeliverableFolder"] ?? "Final-Deliverable-Document",
        _ => _config["GoogleDrive:TaskAttachmentFolder"] ?? "Attachments",
    };

    private string GetLocalRootDirectory()
    {
        var rel = _config["DocumentStorage:TaskDocumentsLocalPath"] ?? "Storage/TaskDocuments";
        return Path.IsPathRooted(rel) ? rel : Path.Combine(_env.ContentRootPath, rel);
    }

    private static DateTime GetWibNow()
    {
        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");
            return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
        }
        catch
        {
            return DateTime.UtcNow.AddHours(7);
        }
    }

    private static string SanitizeSegment(string? input, string fallback, int maxLen)
    {
        if (string.IsNullOrWhiteSpace(input)) return fallback;
        var cleaned = Regex.Replace(input.Trim(), @"[^a-zA-Z0-9\-_]+", "-").Trim('-');
        if (string.IsNullOrEmpty(cleaned)) return fallback;
        return cleaned.Length > maxLen ? cleaned[..maxLen].TrimEnd('-') : cleaned;
    }
}
