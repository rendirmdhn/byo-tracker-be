using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using ByoTracker.Api.Entities;

namespace ByoTracker.Api.Services;

public record GoogleCalendarSyncResult(
    bool Synced,
    bool IsSimulated,
    string? EventId,
    string? MeetLink,
    string? Warning = null
);

public interface IGoogleCalendarService
{
    bool IsSimulationActive { get; }
    bool IsOAuthConfigured { get; }
    Task<string> ExchangeAuthCodeForRefreshTokenAsync(string code, string redirectUri = "postmessage", CancellationToken ct = default);
    Task<GoogleCalendarSyncResult> UpsertMeetingEventAsync(User organizer, TaskMeeting meeting, Event? ev, CancellationToken ct = default);
    Task<bool> DeleteMeetingEventAsync(User organizer, string? googleCalendarEventId, CancellationToken ct = default);
}

public class GoogleCalendarService : IGoogleCalendarService
{
    private const string SimulatedTokenPrefix = "SIMULATED_REFRESH_TOKEN:";
    private const string SimulatedEventPrefix = "sim-cal-";
    private const string TokenEndpoint = "https://oauth2.googleapis.com/token";
    private const string CalendarEventsEndpoint = "https://www.googleapis.com/calendar/v3/calendars/primary/events";

    private readonly HttpClient _http;
    private readonly IConfiguration _config;
    private readonly ILogger<GoogleCalendarService> _logger;

    public GoogleCalendarService(
        HttpClient http,
        IConfiguration config,
        ILogger<GoogleCalendarService> logger)
    {
        _http = http;
        _config = config;
        _logger = logger;
    }

    private string ClientId => (_config["GoogleAuth:ClientId"] ?? string.Empty).Trim();
    private string ClientSecret => (_config["GoogleAuth:ClientSecret"] ?? string.Empty).Trim();

    public bool IsOAuthConfigured =>
        !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);

    public bool IsSimulationActive =>
        _config.GetValue("GoogleAuth:CalendarSimulationMode", true) || !IsOAuthConfigured;

    public async Task<string> ExchangeAuthCodeForRefreshTokenAsync(
        string code,
        string redirectUri = "postmessage",
        CancellationToken ct = default)
    {
        if (IsSimulationActive)
        {
            return $"{SimulatedTokenPrefix}{Guid.NewGuid():N}";
        }

        if (string.IsNullOrWhiteSpace(code))
            throw new InvalidOperationException("Authorization code is required.");

        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["code"] = code.Trim(),
            ["client_id"] = ClientId,
            ["client_secret"] = ClientSecret,
            ["redirect_uri"] = string.IsNullOrWhiteSpace(redirectUri) ? "postmessage" : redirectUri.Trim(),
            ["grant_type"] = "authorization_code",
        });

        using var res = await _http.PostAsync(TokenEndpoint, content, ct);
        var json = await res.Content.ReadAsStringAsync(ct);

        if (!res.IsSuccessStatusCode)
        {
            _logger.LogWarning("Google OAuth token exchange failed ({Status}): {Body}", (int)res.StatusCode, json);
            throw new InvalidOperationException("Failed to exchange Google authorization code.");
        }

        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.TryGetProperty("refresh_token", out var rt) && !string.IsNullOrWhiteSpace(rt.GetString()))
            return rt.GetString()!;

        throw new InvalidOperationException(
            "Google did not return a refresh token. Please revoke prior consent or retry connecting Google Calendar.");
    }

    public async Task<GoogleCalendarSyncResult> UpsertMeetingEventAsync(
        User organizer,
        TaskMeeting meeting,
        Event? ev,
        CancellationToken ct = default)
    {
        if (meeting.Status != "Scheduled" ||
            !meeting.MeetingDate.HasValue ||
            string.IsNullOrWhiteSpace(meeting.StartTime) ||
            string.IsNullOrWhiteSpace(meeting.EndTime))
        {
            return new GoogleCalendarSyncResult(false, IsSimulationActive, meeting.GoogleCalendarEventId, meeting.GoogleMeetLink);
        }

        if (!organizer.GoogleCalendarConnected || string.IsNullOrWhiteSpace(organizer.GoogleRefreshToken))
        {
            return new GoogleCalendarSyncResult(
                false,
                IsSimulationActive,
                meeting.GoogleCalendarEventId,
                meeting.GoogleMeetLink,
                "Meeting saved, but Google Calendar is not connected for your account. Connect Google Calendar to sync calendar invites and auto-generate Meet links.");
        }

        var useSimulatedToken = IsSimulationActive ||
            organizer.GoogleRefreshToken.StartsWith(SimulatedTokenPrefix, StringComparison.Ordinal);

        if (useSimulatedToken)
        {
            var simEventId = !string.IsNullOrWhiteSpace(meeting.GoogleCalendarEventId)
                ? meeting.GoogleCalendarEventId
                : $"{SimulatedEventPrefix}{meeting.MeetingCode.ToLowerInvariant()}-{Guid.NewGuid().ToString("N")[..6]}";

            var simMeetLink = meeting.GoogleMeetLink;
            if (meeting.MeetingType is "Online" or "Hybrid" &&
                meeting.GenerateGoogleMeet &&
                string.IsNullOrWhiteSpace(simMeetLink))
            {
                simMeetLink = GenerateSimulatedMeetLink();
            }

            return new GoogleCalendarSyncResult(true, true, simEventId, simMeetLink);
        }

        try
        {
            var accessToken = await RefreshAccessTokenAsync(organizer.GoogleRefreshToken, ct);
            if (string.IsNullOrWhiteSpace(accessToken))
            {
                return new GoogleCalendarSyncResult(
                    false,
                    false,
                    meeting.GoogleCalendarEventId,
                    meeting.GoogleMeetLink,
                    "Meeting saved, but your Google Calendar access expired or was revoked. Please reconnect Google Calendar.");
            }

            var wantsMeet = meeting.MeetingType is "Online" or "Hybrid" &&
                            meeting.GenerateGoogleMeet &&
                            string.IsNullOrWhiteSpace(meeting.GoogleMeetLink);

            var payload = BuildCalendarEventPayload(meeting, ev, wantsMeet);
            var jsonBody = JsonSerializer.Serialize(payload);

            HttpResponseMessage? res = null;
            var existingId = meeting.GoogleCalendarEventId;
            if (!string.IsNullOrWhiteSpace(existingId) && !existingId.StartsWith(SimulatedEventPrefix, StringComparison.Ordinal))
            {
                var patchUrl = $"{CalendarEventsEndpoint}/{Uri.EscapeDataString(existingId)}?conferenceDataVersion=1&sendUpdates=all";
                using var patchReq = new HttpRequestMessage(HttpMethod.Patch, patchUrl)
                {
                    Content = new StringContent(jsonBody, Encoding.UTF8, "application/json")
                };
                patchReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
                res = await _http.SendAsync(patchReq, ct);

                if (res.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
                {
                    res.Dispose();
                    res = null;
                }
            }

            if (res == null)
            {
                var postUrl = $"{CalendarEventsEndpoint}?conferenceDataVersion=1&sendUpdates=all";
                using var postReq = new HttpRequestMessage(HttpMethod.Post, postUrl)
                {
                    Content = new StringContent(jsonBody, Encoding.UTF8, "application/json")
                };
                postReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
                res = await _http.SendAsync(postReq, ct);
            }

            using (res)
            {
                var responseJson = await res.Content.ReadAsStringAsync(ct);
                if (!res.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Google Calendar upsert failed ({Status}): {Body}", (int)res.StatusCode, responseJson);
                    var warning = res.StatusCode == HttpStatusCode.Unauthorized
                        ? "Meeting saved, but your Google Calendar authorization expired. Please reconnect Google Calendar."
                        : "Meeting saved, but Google Calendar sync failed. You can retry by editing and saving the meeting.";
                    return new GoogleCalendarSyncResult(false, false, meeting.GoogleCalendarEventId, meeting.GoogleMeetLink, warning);
                }

                using var doc = JsonDocument.Parse(responseJson);
                var eventId = doc.RootElement.TryGetProperty("id", out var idProp)
                    ? idProp.GetString()
                    : meeting.GoogleCalendarEventId;

                var meetLink = ExtractMeetLink(doc.RootElement) ?? meeting.GoogleMeetLink;
                return new GoogleCalendarSyncResult(true, false, eventId, meetLink);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            _logger.LogWarning(ex, "Google Calendar sync error for meeting {MeetingCode}", meeting.MeetingCode);
            return new GoogleCalendarSyncResult(
                false,
                false,
                meeting.GoogleCalendarEventId,
                meeting.GoogleMeetLink,
                "Meeting saved, but failed to reach Google Calendar API.");
        }
    }

    public async Task<bool> DeleteMeetingEventAsync(
        User organizer,
        string? googleCalendarEventId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(googleCalendarEventId) ||
            !organizer.GoogleCalendarConnected ||
            string.IsNullOrWhiteSpace(organizer.GoogleRefreshToken))
        {
            return false;
        }

        if (IsSimulationActive ||
            organizer.GoogleRefreshToken.StartsWith(SimulatedTokenPrefix, StringComparison.Ordinal) ||
            googleCalendarEventId.StartsWith(SimulatedEventPrefix, StringComparison.Ordinal))
        {
            return true;
        }

        try
        {
            var accessToken = await RefreshAccessTokenAsync(organizer.GoogleRefreshToken, ct);
            if (string.IsNullOrWhiteSpace(accessToken)) return false;

            var url = $"{CalendarEventsEndpoint}/{Uri.EscapeDataString(googleCalendarEventId)}?sendUpdates=all";
            using var req = new HttpRequestMessage(HttpMethod.Delete, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            using var res = await _http.SendAsync(req, ct);
            return res.IsSuccessStatusCode || res.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            _logger.LogWarning(ex, "Failed to delete Google Calendar event {EventId}", googleCalendarEventId);
            return false;
        }
    }

    // ---- Helpers ----

    private async Task<string?> RefreshAccessTokenAsync(string refreshToken, CancellationToken ct)
    {
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = ClientId,
            ["client_secret"] = ClientSecret,
            ["refresh_token"] = refreshToken,
            ["grant_type"] = "refresh_token",
        });

        using var res = await _http.PostAsync(TokenEndpoint, content, ct);
        var json = await res.Content.ReadAsStringAsync(ct);

        if (!res.IsSuccessStatusCode)
        {
            _logger.LogWarning("Google token refresh failed ({Status}): {Body}", (int)res.StatusCode, json);
            return null;
        }

        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.TryGetProperty("access_token", out var at) ? at.GetString() : null;
    }

    internal static Dictionary<string, object?> BuildCalendarEventPayload(
        TaskMeeting meeting,
        Event? ev,
        bool createGoogleMeetConference)
    {
        var date = meeting.MeetingDate!.Value.Date;
        var startTs = TimeSpan.TryParse(meeting.StartTime, out var s) ? s : new TimeSpan(9, 0, 0);
        var endTs = TimeSpan.TryParse(meeting.EndTime, out var e) ? e : startTs.Add(TimeSpan.FromHours(1));
        if (endTs <= startTs)
            endTs = startTs.Add(TimeSpan.FromHours(1));

        var wibOffset = TimeSpan.FromHours(7);
        var startDto = new DateTimeOffset(date.Add(startTs), wibOffset);
        var endDto = new DateTimeOffset(date.Add(endTs), wibOffset);

        var summary = ev != null && !string.IsNullOrWhiteSpace(ev.Title)
            ? $"[{ev.Title}] {meeting.Title}"
            : meeting.Title;

        var descriptionParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(meeting.Agenda))
            descriptionParts.Add($"Agenda:\n{meeting.Agenda}");
        if (!string.IsNullOrWhiteSpace(meeting.GoogleMeetLink) && !createGoogleMeetConference)
            descriptionParts.Add($"Meeting Link: {meeting.GoogleMeetLink}");
        if (!string.IsNullOrWhiteSpace(meeting.GoogleMapsLink))
            descriptionParts.Add($"Google Maps: {meeting.GoogleMapsLink}");
        descriptionParts.Add($"Managed by BYO Living Tracker ({meeting.MeetingCode})");

        var locationParts = new[] { meeting.LocationName, meeting.VenueAddress }
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToArray();

        var attendees = meeting.Attendees
            .Select(a => a.Email?.Trim())
            .Where(email => !string.IsNullOrWhiteSpace(email) && email.Contains('@'))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(email => new Dictionary<string, object?> { ["email"] = email })
            .ToList();

        var payload = new Dictionary<string, object?>
        {
            ["summary"] = summary,
            ["description"] = string.Join("\n\n", descriptionParts),
            ["start"] = new Dictionary<string, string>
            {
                ["dateTime"] = startDto.ToString("yyyy-MM-dd'T'HH:mm:sszzz"),
                ["timeZone"] = "Asia/Jakarta",
            },
            ["end"] = new Dictionary<string, string>
            {
                ["dateTime"] = endDto.ToString("yyyy-MM-dd'T'HH:mm:sszzz"),
                ["timeZone"] = "Asia/Jakarta",
            },
        };

        if (locationParts.Length > 0)
            payload["location"] = string.Join(", ", locationParts);

        if (attendees.Count > 0)
            payload["attendees"] = attendees;

        if (createGoogleMeetConference)
        {
            payload["conferenceData"] = new Dictionary<string, object>
            {
                ["createRequest"] = new Dictionary<string, object>
                {
                    ["requestId"] = $"{meeting.MeetingCode}-{Guid.NewGuid():N}",
                    ["conferenceSolutionKey"] = new Dictionary<string, string>
                    {
                        ["type"] = "hangoutsMeet",
                    },
                },
            };
        }

        return payload;
    }

    private static string? ExtractMeetLink(JsonElement root)
    {
        if (root.TryGetProperty("hangoutLink", out var hl) && !string.IsNullOrWhiteSpace(hl.GetString()))
            return hl.GetString();

        if (root.TryGetProperty("conferenceData", out var cd) &&
            cd.TryGetProperty("entryPoints", out var eps) &&
            eps.ValueKind == JsonValueKind.Array)
        {
            foreach (var ep in eps.EnumerateArray())
            {
                var isVideo = ep.TryGetProperty("entryPointType", out var et) && et.GetString() == "video";
                if (isVideo && ep.TryGetProperty("uri", out var uri) && !string.IsNullOrWhiteSpace(uri.GetString()))
                    return uri.GetString();
            }
        }

        return null;
    }

    private static string GenerateSimulatedMeetLink()
    {
        const string alphabet = "abcdefghijkmnopqrstuvwxyz";
        static string Segment(int len)
        {
            var chars = new char[len];
            for (var i = 0; i < len; i++)
                chars[i] = alphabet[Random.Shared.Next(alphabet.Length)];
            return new string(chars);
        }

        return $"https://meet.google.com/{Segment(3)}-{Segment(4)}-{Segment(3)}";
    }
}
