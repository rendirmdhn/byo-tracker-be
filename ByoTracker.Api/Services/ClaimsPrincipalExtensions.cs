using System.Security.Claims;

namespace ByoTracker.Api.Services;

public static class ClaimsPrincipalExtensions
{
    public static int GetUserId(this ClaimsPrincipal? user)
    {
        var raw = user?.FindFirst("sub")?.Value
            ?? user?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(raw, out var uid) ? uid : 0;
    }

    public static string? GetUserCode(this ClaimsPrincipal? user)
    {
        var val = user?.FindFirst("userCode")?.Value;
        return string.IsNullOrWhiteSpace(val) ? null : val;
    }
}
