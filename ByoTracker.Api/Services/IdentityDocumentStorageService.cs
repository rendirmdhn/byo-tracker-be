using System.Text.RegularExpressions;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Auth.OAuth2.Responses;
using Google.Apis.Drive.v3;
using Google.Apis.Services;
using ByoTracker.Api.Entities;
using DriveFile = Google.Apis.Drive.v3.Data.File;

namespace ByoTracker.Api.Services;

public record StagingSaveResult(
    string FormattedFileName,
    string StagingRelativePath,
    string ContentType);

public record IdentityDocumentCommitResult(
    string StorageType,
    string StoredPath,
    string? DriveFileId,
    string? DriveUrl);

public interface IIdentityDocumentStorageService
{
    Task<StagingSaveResult> SaveStagingAsync(
        IFormFile file,
        string? contactCode,
        string participantCode,
        string contactName,
        CancellationToken ct = default);

    Task<IdentityDocumentCommitResult> CommitApprovedDocumentAsync(
        string stagingRelativePath,
        string fileName,
        string contentType,
        CancellationToken ct = default);

    Task<(Stream Stream, string FileName, string ContentType)?> OpenDownloadAsync(
        EventParticipant participant,
        CancellationToken ct = default);

    Task DeleteStagingOrLocalAsync(
        string? storageType,
        string? storedPath,
        CancellationToken ct = default);

    Task TrashDriveFileAsync(
        string? driveFileId,
        CancellationToken ct = default);
}

public class IdentityDocumentStorageService : IIdentityDocumentStorageService
{
    private static readonly Dictionary<string, string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
    };

    private const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB

    private readonly IConfiguration _config;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<IdentityDocumentStorageService> _logger;

    public IdentityDocumentStorageService(
        IConfiguration config,
        IWebHostEnvironment env,
        ILogger<IdentityDocumentStorageService> logger)
    {
        _config = config;
        _env = env;
        _logger = logger;
    }

    public static string BuildFormattedFileName(
        string? contactCode,
        string participantCode,
        string contactName,
        string originalFileName)
    {
        var ext = Path.GetExtension(originalFileName).ToLowerInvariant();
        if (!AllowedContentTypes.ContainsKey(ext))
            throw new InvalidOperationException("Only PDF, JPG, and PNG files are allowed.");

        var idPart = !string.IsNullOrWhiteSpace(contactCode) ? contactCode.Trim() : participantCode.Trim();
        var cleanName = SanitizeSegment(contactName, fallback: "Participant", maxLen: 60);
        var wibNow = GetWibNow();
        var stamp = wibNow.ToString("yyyyMMdd-HHmmss");

        return $"Identity-Document-{idPart}-{cleanName}-{stamp}{ext}";
    }

    public async Task<StagingSaveResult> SaveStagingAsync(
        IFormFile file,
        string? contactCode,
        string participantCode,
        string contactName,
        CancellationToken ct = default)
    {
        if (file == null || file.Length == 0)
            throw new InvalidOperationException("Uploaded file is empty.");

        if (file.Length > MaxFileSizeBytes)
            throw new InvalidOperationException("File size cannot exceed 10 MB.");

        var formattedName = BuildFormattedFileName(contactCode, participantCode, contactName, file.FileName);
        var ext = Path.GetExtension(formattedName);
        var contentType = AllowedContentTypes[ext];

        var stagingDir = GetStagingDirectory();
        Directory.CreateDirectory(stagingDir);

        var fullPath = Path.Combine(stagingDir, formattedName);
        await using (var fs = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            await file.CopyToAsync(fs, ct);
        }

        return new StagingSaveResult(formattedName, formattedName, contentType);
    }

    public async Task<IdentityDocumentCommitResult> CommitApprovedDocumentAsync(
        string stagingRelativePath,
        string fileName,
        string contentType,
        CancellationToken ct = default)
    {
        var stagingFullPath = Path.Combine(GetStagingDirectory(), Path.GetFileName(stagingRelativePath));
        if (!System.IO.File.Exists(stagingFullPath))
            throw new FileNotFoundException("Pending staging document was not found on disk.", stagingFullPath);

        var rootFolderPath = (_config["GoogleDrive:RootFolderPath"] ?? "BYO-Living-Tracker/Contacts-Directory")
            .Trim('/');

        var driveEnabled = _config.GetValue<bool>("GoogleDrive:Enabled");
        if (driveEnabled)
        {
            var service = CreateDriveService();
            var sharedDriveId = _config["GoogleDrive:SharedDriveId"];
            var folderId = await EnsureFolderPathAsync(service, rootFolderPath, sharedDriveId, ct);

            var metadata = new DriveFile
            {
                Name = fileName,
                Parents = new List<string> { folderId }
            };

            DriveFile uploaded;
            await using (var stream = new FileStream(stagingFullPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var uploadReq = service.Files.Create(metadata, stream, contentType);
                uploadReq.SupportsAllDrives = true;
                uploadReq.Fields = "id, name, webViewLink";
                var progress = await uploadReq.UploadAsync(ct);
                if (progress.Exception != null)
                    throw progress.Exception;
                uploaded = uploadReq.ResponseBody
                    ?? throw new InvalidOperationException("Google Drive upload succeeded without returning file metadata.");
            }

            TryDeleteFile(stagingFullPath);

            var storedDrivePath = string.IsNullOrEmpty(rootFolderPath) ? fileName : $"{rootFolderPath}/{fileName}";
            return new IdentityDocumentCommitResult("GoogleDrive", storedDrivePath, uploaded.Id, uploaded.WebViewLink);
        }

        // Local fallback when Google Drive integration is disabled / credentials not yet configured
        _logger.LogInformation("GoogleDrive:Enabled is false; archiving approved document {FileName} locally under path {Path}.", fileName, rootFolderPath);
        var approvedDir = GetApprovedLocalDirectory();
        Directory.CreateDirectory(approvedDir);
        var destPath = Path.Combine(approvedDir, fileName);
        if (System.IO.File.Exists(destPath))
            System.IO.File.Delete(destPath);
        System.IO.File.Move(stagingFullPath, destPath);

        var displayPath = string.IsNullOrEmpty(rootFolderPath) ? fileName : $"{rootFolderPath}/{fileName}";
        return new IdentityDocumentCommitResult("Local", displayPath, null, null);
    }

    public async Task<(Stream Stream, string FileName, string ContentType)?> OpenDownloadAsync(
        EventParticipant participant,
        CancellationToken ct = default)
    {
        var fileName = !string.IsNullOrWhiteSpace(participant.IdentityDocumentName)
            ? participant.IdentityDocumentName
            : "identity-document";
        var contentType = !string.IsNullOrWhiteSpace(participant.IdentityDocumentContentType)
            ? participant.IdentityDocumentContentType
            : ResolveContentType(fileName);

        if (participant.IdentityDocumentStorageType == "Staging" &&
            !string.IsNullOrWhiteSpace(participant.IdentityDocumentPath))
        {
            var stagingFile = Path.Combine(GetStagingDirectory(), Path.GetFileName(participant.IdentityDocumentPath));
            if (System.IO.File.Exists(stagingFile))
            {
                return (new FileStream(stagingFile, FileMode.Open, FileAccess.Read, FileShare.Read), fileName, contentType);
            }
        }

        if (participant.IdentityDocumentStorageType == "Local" &&
            !string.IsNullOrWhiteSpace(participant.IdentityDocumentName))
        {
            var localFile = Path.Combine(GetApprovedLocalDirectory(), Path.GetFileName(participant.IdentityDocumentName));
            if (System.IO.File.Exists(localFile))
            {
                return (new FileStream(localFile, FileMode.Open, FileAccess.Read, FileShare.Read), fileName, contentType);
            }
        }

        if (participant.IdentityDocumentStorageType == "GoogleDrive" &&
            !string.IsNullOrWhiteSpace(participant.IdentityDocumentDriveFileId))
        {
            var service = CreateDriveService();
            var ms = new MemoryStream();
            var getReq = service.Files.Get(participant.IdentityDocumentDriveFileId);
            getReq.SupportsAllDrives = true;
            await getReq.DownloadAsync(ms, ct);
            ms.Position = 0;
            return (ms, fileName, contentType);
        }

        return null;
    }

    public Task DeleteStagingOrLocalAsync(string? storageType, string? storedPath, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(storedPath)) return Task.CompletedTask;

        if (storageType == "Staging")
        {
            var path = Path.Combine(GetStagingDirectory(), Path.GetFileName(storedPath));
            TryDeleteFile(path);
        }
        else if (storageType == "Local")
        {
            var path = Path.Combine(GetApprovedLocalDirectory(), Path.GetFileName(storedPath));
            TryDeleteFile(path);
        }

        return Task.CompletedTask;
    }

    public async Task TrashDriveFileAsync(string? driveFileId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(driveFileId)) return;
        if (!_config.GetValue<bool>("GoogleDrive:Enabled")) return;

        try
        {
            var service = CreateDriveService();
            var updateReq = service.Files.Update(new DriveFile { Trashed = true }, driveFileId);
            updateReq.SupportsAllDrives = true;
            await updateReq.ExecuteAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to trash superseded Google Drive file {FileId}.", driveFileId);
        }
    }

    private DriveService CreateDriveService()
    {
        var serviceAccountPath = _config["GoogleDrive:ServiceAccountJsonPath"];
        if (!string.IsNullOrWhiteSpace(serviceAccountPath))
        {
            var resolvedPath = Path.IsPathRooted(serviceAccountPath)
                ? serviceAccountPath
                : Path.Combine(_env.ContentRootPath, serviceAccountPath);

            var credential = CredentialFactory.FromFile<ServiceAccountCredential>(resolvedPath)
                .ToGoogleCredential()
                .CreateScoped(DriveService.ScopeConstants.Drive);

            return new DriveService(new BaseClientService.Initializer
            {
                HttpClientInitializer = credential,
                ApplicationName = "BYO Tracker"
            });
        }

        var clientId = _config["GoogleDrive:OAuthClientId"];
        var clientSecret = _config["GoogleDrive:OAuthClientSecret"];
        var refreshToken = _config["GoogleDrive:OAuthRefreshToken"];

        if (!string.IsNullOrWhiteSpace(clientId) &&
            !string.IsNullOrWhiteSpace(clientSecret) &&
            !string.IsNullOrWhiteSpace(refreshToken))
        {
            var flow = new GoogleAuthorizationCodeFlow(new GoogleAuthorizationCodeFlow.Initializer
            {
                ClientSecrets = new ClientSecrets
                {
                    ClientId = clientId,
                    ClientSecret = clientSecret
                },
                Scopes = new[] { DriveService.ScopeConstants.Drive }
            });
            var userCred = new UserCredential(flow, "byo-tracker-uploader", new TokenResponse
            {
                RefreshToken = refreshToken
            });

            return new DriveService(new BaseClientService.Initializer
            {
                HttpClientInitializer = userCred,
                ApplicationName = "BYO Tracker"
            });
        }

        throw new InvalidOperationException(
            "GoogleDrive:Enabled is true, but neither ServiceAccountJsonPath nor OAuth credentials (OAuthClientId, OAuthClientSecret, OAuthRefreshToken) are configured.");
    }

    private static async Task<string> EnsureFolderPathAsync(
        DriveService service,
        string rootFolderPath,
        string? sharedDriveId,
        CancellationToken ct)
    {
        var segments = rootFolderPath
            .Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var currentParentId = string.IsNullOrWhiteSpace(sharedDriveId) ? "root" : sharedDriveId.Trim();

        foreach (var segment in segments)
        {
            var escapedName = segment.Replace("'", "\\'");
            var listReq = service.Files.List();
            listReq.Q = $"mimeType = 'application/vnd.google-apps.folder' and name = '{escapedName}' and '{currentParentId}' in parents and trashed = false";
            listReq.Fields = "files(id, name)";
            listReq.SupportsAllDrives = true;
            listReq.IncludeItemsFromAllDrives = true;
            if (!string.IsNullOrWhiteSpace(sharedDriveId))
            {
                listReq.Corpora = "drive";
                listReq.DriveId = sharedDriveId.Trim();
            }

            var existing = await listReq.ExecuteAsync(ct);
            var folder = existing.Files?.FirstOrDefault();
            if (folder != null)
            {
                currentParentId = folder.Id;
                continue;
            }

            var createMeta = new DriveFile
            {
                Name = segment,
                MimeType = "application/vnd.google-apps.folder",
                Parents = new List<string> { currentParentId }
            };
            var createReq = service.Files.Create(createMeta);
            createReq.SupportsAllDrives = true;
            createReq.Fields = "id";
            var created = await createReq.ExecuteAsync(ct);
            currentParentId = created.Id;
        }

        return currentParentId;
    }

    private string GetStagingDirectory()
    {
        var rel = _config["DocumentStorage:StagingPath"] ?? "Storage/PendingIdentityDocs";
        return Path.IsPathRooted(rel) ? rel : Path.Combine(_env.ContentRootPath, rel);
    }

    private string GetApprovedLocalDirectory()
    {
        var rel = _config["DocumentStorage:ApprovedLocalPath"] ?? "Storage/ApprovedIdentityDocs";
        return Path.IsPathRooted(rel) ? rel : Path.Combine(_env.ContentRootPath, rel);
    }

    private static string ResolveContentType(string fileName)
    {
        var ext = Path.GetExtension(fileName);
        return AllowedContentTypes.TryGetValue(ext, out var ct) ? ct : "application/octet-stream";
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

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (System.IO.File.Exists(path))
                System.IO.File.Delete(path);
        }
        catch
        {
            // best-effort cleanup
        }
    }
}
