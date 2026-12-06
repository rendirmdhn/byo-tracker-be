using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ByoTracker.Api.Data;
using ByoTracker.Api.Dtos;
using ByoTracker.Api.Entities;
using ByoTracker.Api.Services;

namespace ByoTracker.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "Menu:users")]
public class UsersController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly CodeGeneratorService _codeGen;
    private readonly IOpaqueIdService _opaqueId;

    public UsersController(AppDbContext context, CodeGeneratorService codeGen, IOpaqueIdService opaqueId)
    {
        _context = context;
        _codeGen = codeGen;
        _opaqueId = opaqueId;
    }

    [HttpGet("options")]
    [Authorize]
    public async Task<ActionResult<List<UserOptionDto>>> GetUserOptions()
    {
        var rawItems = await _context.Users
            .Where(u => u.Status == "Active")
            .OrderBy(u => u.FullName)
            .Select(u => new { u.Id, u.UserCode, u.FullName, u.Email })
            .ToListAsync();

        var items = rawItems
            .Select(u => new UserOptionDto(_opaqueId.Encode(OpaqueScope.User, u.Id), u.UserCode, u.FullName, u.Email))
            .ToList();
        return Ok(items);
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<UserListDto>>> GetUsers(
        [FromQuery] string? search,
        [FromQuery] string? roleId,
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10)
    {
        var query = _context.Users.Include(u => u.Role).AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.ToLower();
            query = query.Where(u =>
                u.UserCode.ToLower().Contains(s) ||
                u.FullName.ToLower().Contains(s) ||
                u.Email.ToLower().Contains(s));
        }
        if (!string.IsNullOrWhiteSpace(roleId))
        {
            if (!_opaqueId.TryDecode(OpaqueScope.Role, roleId, out var decodedRoleId))
                return Ok(new PagedResult<UserListDto>(new List<UserListDto>(), 0, page, pageSize));
            query = query.Where(u => u.Role.Id == decodedRoleId);
        }
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(u => u.Status == status);

        var totalCount = await query.CountAsync();
        var rawItems = await query
            .OrderBy(u => u.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(u => new
            {
                u.Id,
                u.UserCode,
                u.FullName,
                u.Email,
                RoleName = u.Role.Name,
                u.Status
            })
            .ToListAsync();

        var items = rawItems
            .Select(u => new UserListDto(
                _opaqueId.Encode(OpaqueScope.User, u.Id),
                u.UserCode, u.FullName, u.Email, u.RoleName, u.Status))
            .ToList();

        return Ok(new PagedResult<UserListDto>(items, totalCount, page, pageSize));
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<UserDetailDto>> GetUser(string id)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.User, id, out var userId))
            return NotFound();

        var u = await _context.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == userId);
        if (u == null) return NotFound();

        return Ok(new UserDetailDto(
            _opaqueId.Encode(OpaqueScope.User, u.Id), u.UserCode, u.FullName, u.Email,
            _opaqueId.Encode(OpaqueScope.Role, u.Role.Id), u.Role.Name, u.Status, u.CreatedDate));
    }

    [HttpPost]
    public async Task<ActionResult<UserDetailDto>> CreateUser([FromBody] CreateUserRequest req)
    {
        var normalizedEmail = req.Email.Trim().ToLower();
        if (string.IsNullOrWhiteSpace(normalizedEmail))
            return BadRequest(new { message = "Email is required." });

        if (await _context.Users.AnyAsync(u => u.Email.ToLower() == normalizedEmail))
            return BadRequest(new { message = "Email already exists." });

        if (!_opaqueId.TryDecode(OpaqueScope.Role, req.RoleId, out var roleId))
            return BadRequest(new { message = "Invalid role." });

        var role = await _context.Roles.FindAsync(roleId);
        if (role == null) return BadRequest(new { message = "Invalid role." });

        var userCode = await _codeGen.GenerateUserCodeAsync();

        var user = new User
        {
            UserCode     = userCode,
            FullName     = req.FullName.Trim(),
            Email        = req.Email.Trim(),
            PasswordHash = string.IsNullOrWhiteSpace(req.Password)
                ? string.Empty
                : BCrypt.Net.BCrypt.HashPassword(req.Password),
            RoleCode     = role.RoleCode,
            Status       = req.Status
        };

        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        var userToken = _opaqueId.Encode(OpaqueScope.User, user.Id);
        return CreatedAtAction(nameof(GetUser), new { id = userToken },
            new UserDetailDto(userToken, user.UserCode, user.FullName, user.Email,
                _opaqueId.Encode(OpaqueScope.Role, role.Id), role.Name, user.Status, user.CreatedDate));
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<UserDetailDto>> UpdateUser(string id, [FromBody] UpdateUserRequest req)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.User, id, out var userId))
            return NotFound();

        var user = await _context.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == userId);
        if (user == null) return NotFound();

        var normalizedEmail = req.Email.Trim().ToLower();
        if (string.IsNullOrWhiteSpace(normalizedEmail))
            return BadRequest(new { message = "Email is required." });

        if (await _context.Users.AnyAsync(u => u.Email.ToLower() == normalizedEmail && u.Id != userId))
            return BadRequest(new { message = "Email already exists." });

        if (!_opaqueId.TryDecode(OpaqueScope.Role, req.RoleId, out var roleId))
            return BadRequest(new { message = "Invalid role." });

        var role = await _context.Roles.FindAsync(roleId);
        if (role == null) return BadRequest(new { message = "Invalid role." });

        user.FullName = req.FullName.Trim();
        user.Email    = req.Email.Trim();
        user.RoleCode = role.RoleCode;
        user.Status   = req.Status;

        if (!string.IsNullOrWhiteSpace(req.Password))
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password);

        await _context.SaveChangesAsync();

        var userToken = _opaqueId.Encode(OpaqueScope.User, user.Id);
        return Ok(new UserDetailDto(userToken, user.UserCode, user.FullName, user.Email,
            _opaqueId.Encode(OpaqueScope.Role, role.Id), role.Name, user.Status, user.CreatedDate));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteUser(string id)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.User, id, out var userId))
            return NotFound();

        var user = await _context.Users.FindAsync(userId);
        if (user == null) return NotFound();

        var currentUserCode = User.GetUserCode();
        if (!string.IsNullOrEmpty(currentUserCode) && user.UserCode == currentUserCode)
            return BadRequest(new { message = "Cannot delete your own account." });

        _context.Users.Remove(user);
        await _context.SaveChangesAsync();
        return NoContent();
    }
}
