namespace ByoTracker.Api.Dtos;

public record UserListDto(
    string Id,
    string UserCode,
    string FullName,
    string Email,
    string RoleName,
    string Status
);

public record UserDetailDto(
    string Id,
    string UserCode,
    string FullName,
    string Email,
    string RoleId,
    string RoleName,
    string Status,
    DateTime CreatedDate
);

public record CreateUserRequest(
    string FullName,
    string Email,
    string RoleId,
    string Status,
    string? Password = null
);

public record UpdateUserRequest(
    string FullName,
    string Email,
    string? Password,
    string RoleId,
    string Status
);

public record PagedResult<T>(
    List<T> Items,
    int TotalCount,
    int Page,
    int PageSize
);
