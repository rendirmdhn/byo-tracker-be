using Google.Apis.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ByoTracker.Api.Data;
using ByoTracker.Api.Dtos;
using ByoTracker.Api.Entities;
using ByoTracker.Api.Services;

namespace ByoTracker.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IConfiguration _config;
    private readonly IOpaqueIdService _opaqueId;

    public AuthController(AppDbContext context, IConfiguration config, IOpaqueIdService opaqueId)
    {
        _context = context;
        _config = config;
        _opaqueId = opaqueId;
    }

    [HttpGet("google-config")]
    [AllowAnonymous]
    public ActionResult<GoogleAuthConfigResponse> GetGoogleConfig()
    {
        var clientId = _config["GoogleAuth:ClientId"] ?? string.Empty;
        return Ok(new GoogleAuthConfigResponse(clientId));
    }

    [HttpPost("google")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResponse>> GoogleLogin([FromBody] GoogleLoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.IdToken))
            return BadRequest(new { message = "Google ID token is required." });

        var clientId = _config["GoogleAuth:ClientId"];
        if (string.IsNullOrWhiteSpace(clientId))
            return StatusCode(500, new { message = "Google authentication is not configured on the server." });

        GoogleJsonWebSignature.Payload payload;
        try
        {
            payload = await GoogleJsonWebSignature.ValidateAsync(
                request.IdToken,
                new GoogleJsonWebSignature.ValidationSettings
                {
                    Audience = new[] { clientId }
                });
        }
        catch (InvalidJwtException)
        {
            return Unauthorized(new { message = "Invalid or expired Google sign-in token." });
        }

        if (!payload.EmailVerified || string.IsNullOrWhiteSpace(payload.Email))
            return Unauthorized(new { message = "Google account email is not verified." });

        var normalizedEmail = payload.Email.Trim().ToLower();
        var user = await _context.Users
            .Include(u => u.Role)
                .ThenInclude(r => r.RoleMenuPermissions)
            .FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail);

        if (user == null)
            return Unauthorized(new { message = $"Access denied. Email '{payload.Email}' is not registered. Contact administrator." });

        if (user.Status != "Active")
            return Unauthorized(new { message = "Your account is inactive. Contact administrator." });

        if (user.Role.Status != "Active")
            return Unauthorized(new { message = "Your role is inactive. Contact administrator." });

        return Ok(await BuildLoginResponse(user));
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResponse>> CredentialsLogin([FromBody] CredentialsLoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.UserCode) || string.IsNullOrWhiteSpace(request.Password))
            return BadRequest(new { message = "User ID and password are required." });

        var normalizedCode = request.UserCode.Trim().ToUpper();
        var user = await _context.Users
            .Include(u => u.Role)
                .ThenInclude(r => r.RoleMenuPermissions)
            .FirstOrDefaultAsync(u => u.UserCode.ToUpper() == normalizedCode);

        if (user == null ||
            string.IsNullOrWhiteSpace(user.PasswordHash) ||
            !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            return Unauthorized(new { message = "Invalid User ID or password." });
        }

        if (!string.Equals(user.Role.Name, "Super Admin", StringComparison.OrdinalIgnoreCase))
            return Unauthorized(new { message = "Password login is restricted to Super Admin accounts. Please sign in with Google." });

        if (user.Status != "Active")
            return Unauthorized(new { message = "Your account is inactive. Contact administrator." });

        if (user.Role.Status != "Active")
            return Unauthorized(new { message = "Your role is inactive. Contact administrator." });

        return Ok(await BuildLoginResponse(user));
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<LoginResponse>> GetMe()
    {
        var userCode = User.FindFirst("userCode")?.Value;
        if (string.IsNullOrEmpty(userCode)) return Unauthorized();

        var user = await _context.Users
            .Include(u => u.Role)
                .ThenInclude(r => r.RoleMenuPermissions)
            .FirstOrDefaultAsync(u => u.UserCode == userCode);

        if (user == null || user.Status != "Active" || user.Role.Status != "Active")
            return Unauthorized();

        return Ok(await BuildLoginResponse(user));
    }

    // ---- helpers ----

    private async Task<LoginResponse> BuildLoginResponse(Entities.User user)
    {
        var allowedMenuCodes = user.Role.RoleMenuPermissions
            .Select(rmp => rmp.MenuCode).ToHashSet();

        var allMenus = await _context.Menus.OrderBy(m => m.SortOrder).ToListAsync();
        var idByCode = allMenus.ToDictionary(m => m.MenuCode, m => m.Id);

        var allowedMenuKeys = allMenus
            .Where(m => allowedMenuCodes.Contains(m.MenuCode))
            .Select(m => m.Key).ToList();

        var menuTree = BuildMenuTree(allMenus, null, allowedMenuCodes, idByCode);
        var token = GenerateJwtToken(user, allowedMenuKeys);

        return new LoginResponse(token, user.UserCode, user.FullName, user.Role.Name, menuTree, user.GoogleCalendarConnected);
    }

    private string GenerateJwtToken(Entities.User user, List<string> allowedMenuKeys)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var expires = int.Parse(_config["Jwt:ExpireMinutes"] ?? "480");

        var claims = new List<Claim>
        {
            new("sub",      _opaqueId.Encode(OpaqueScope.User, user.Id)),
            new("userCode", user.UserCode),
            new("fullName", user.FullName),
            new("email",    user.Email),
            new("roleId",   _opaqueId.Encode(OpaqueScope.Role, user.Role.Id)),
            new("roleCode", user.RoleCode),
            new("roleName", user.Role.Name),
        };

        foreach (var menuKey in allowedMenuKeys)
            claims.Add(new Claim("menu", menuKey));

        var token = new JwtSecurityToken(
            issuer:             _config["Jwt:Issuer"],
            audience:           _config["Jwt:Audience"],
            claims:             claims,
            expires:            DateTime.UtcNow.AddMinutes(expires),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private List<MenuDto> BuildMenuTree(
        List<Menu> allMenus,
        string? parentCode,
        HashSet<string> allowed,
        Dictionary<string, int> idByCode)
    {
        var result = new List<MenuDto>();
        int? parentId = parentCode != null && idByCode.TryGetValue(parentCode, out var pid) ? pid : null;
        string? encodedParentId = _opaqueId.EncodeNullable(OpaqueScope.Menu, parentId);
        foreach (var m in allMenus.Where(m => m.ParentCode == parentCode).OrderBy(m => m.SortOrder))
        {
            var children = BuildMenuTree(allMenus, m.MenuCode, allowed, idByCode);
            if (allowed.Contains(m.MenuCode) || children.Count > 0)
            {
                result.Add(new MenuDto(
                    _opaqueId.Encode(OpaqueScope.Menu, m.Id),
                    m.Key, m.Label, m.Icon, m.Route, encodedParentId, m.SortOrder, children));
            }
        }
        return result;
    }
}
