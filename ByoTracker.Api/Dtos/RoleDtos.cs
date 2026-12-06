namespace ByoTracker.Api.Dtos;

public record RoleListDto(
    string Id,
    string RoleCode,
    string Name,
    string? Description,
    string Status,
    int UserCount
);

public record RoleDetailDto(
    string Id,
    string RoleCode,
    string Name,
    string? Description,
    string Status,
    List<string> MenuIds
);

public record CreateRoleRequest(
    string Name,
    string? Description,
    string Status,
    List<string> MenuIds
);

public record UpdateRoleRequest(
    string Name,
    string? Description,
    string Status,
    List<string> MenuIds
);
