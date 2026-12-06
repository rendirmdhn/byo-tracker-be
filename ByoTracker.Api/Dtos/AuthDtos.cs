namespace ByoTracker.Api.Dtos;

public record GoogleLoginRequest(string IdToken);

public record CredentialsLoginRequest(string UserCode, string Password);

public record GoogleAuthConfigResponse(string ClientId);

public record GoogleCalendarStatusResponse(
    bool Connected,
    string? ConnectedEmail,
    bool SimulationMode,
    bool OAuthConfigured
);

public record ConnectGoogleCalendarRequest(
    string? Code = null,
    string? RedirectUri = null
);

public record LoginResponse(
    string Token,
    string UserCode,
    string FullName,
    string RoleName,
    List<MenuDto> AllowedMenus,
    bool GoogleCalendarConnected = false
);

public record MenuDto(
    string Id,
    string Key,
    string Label,
    string? Icon,
    string? Route,
    string? ParentId,
    int SortOrder,
    List<MenuDto> Children
);
