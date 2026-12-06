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
[Authorize]
public class RolesController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly CodeGeneratorService _codeGen;
    private readonly IOpaqueIdService _opaqueId;

    public RolesController(AppDbContext context, CodeGeneratorService codeGen, IOpaqueIdService opaqueId)
    {
        _context = context;
        _codeGen = codeGen;
        _opaqueId = opaqueId;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<RoleListDto>>> GetRoles(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10)
    {
        var query = _context.Roles.AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.ToLower();
            query = query.Where(r =>
                r.RoleCode.ToLower().Contains(s) || r.Name.ToLower().Contains(s));
        }

        var totalCount = await query.CountAsync();
        var rawItems = await query
            .OrderBy(r => r.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(r => new
            {
                r.Id,
                r.RoleCode,
                r.Name,
                r.Description,
                r.Status,
                UserCount = r.Users.Count
            })
            .ToListAsync();

        var items = rawItems
            .Select(r => new RoleListDto(
                _opaqueId.Encode(OpaqueScope.Role, r.Id),
                r.RoleCode, r.Name, r.Description, r.Status, r.UserCount))
            .ToList();

        return Ok(new PagedResult<RoleListDto>(items, totalCount, page, pageSize));
    }

    [HttpGet("{id}")]
    [Authorize(Policy = "Menu:roles")]
    public async Task<ActionResult<RoleDetailDto>> GetRole(string id)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Role, id, out var roleId))
            return NotFound();

        var role = await _context.Roles
            .Include(r => r.RoleMenuPermissions)
                .ThenInclude(rmp => rmp.Menu)
            .FirstOrDefaultAsync(r => r.Id == roleId);
        if (role == null) return NotFound();

        var roleToken = _opaqueId.Encode(OpaqueScope.Role, role.Id);
        return Ok(new RoleDetailDto(
            roleToken, role.RoleCode, role.Name, role.Description, role.Status,
            role.RoleMenuPermissions.Select(rmp => _opaqueId.Encode(OpaqueScope.Menu, rmp.Menu.Id)).ToList()));
    }

    [HttpPost]
    [Authorize(Policy = "Menu:roles")]
    public async Task<ActionResult<RoleDetailDto>> CreateRole([FromBody] CreateRoleRequest req)
    {
        var validMenus = await FilterValidMenusAsync(req.MenuIds);
        var roleCode = await _codeGen.GenerateRoleCodeAsync();

        var role = new Role
        {
            RoleCode    = roleCode,
            Name        = req.Name,
            Description = req.Description,
            Status      = req.Status,
            RoleMenuPermissions = validMenus
                .Select(m => new RoleMenuPermission { RoleCode = roleCode, MenuCode = m.MenuCode })
                .ToList()
        };
        _context.Roles.Add(role);
        await _context.SaveChangesAsync();

        var roleToken = _opaqueId.Encode(OpaqueScope.Role, role.Id);
        return CreatedAtAction(nameof(GetRole), new { id = roleToken },
            new RoleDetailDto(
                roleToken, role.RoleCode, role.Name, role.Description, role.Status,
                validMenus.Select(m => _opaqueId.Encode(OpaqueScope.Menu, m.Id)).ToList()));
    }

    [HttpPut("{id}")]
    [Authorize(Policy = "Menu:roles")]
    public async Task<ActionResult<RoleDetailDto>> UpdateRole(string id, [FromBody] UpdateRoleRequest req)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Role, id, out var roleId))
            return NotFound();

        var role = await _context.Roles
            .Include(r => r.RoleMenuPermissions)
            .FirstOrDefaultAsync(r => r.Id == roleId);
        if (role == null) return NotFound();

        var validMenus = await FilterValidMenusAsync(req.MenuIds);

        role.Name        = req.Name;
        role.Description = req.Description;
        role.Status      = req.Status;

        // Replace menu permissions
        _context.RoleMenuPermissions.RemoveRange(role.RoleMenuPermissions);
        foreach (var menu in validMenus)
        {
            _context.RoleMenuPermissions.Add(new RoleMenuPermission
            {
                RoleCode = role.RoleCode,
                MenuCode = menu.MenuCode
            });
        }
        await _context.SaveChangesAsync();

        var roleToken = _opaqueId.Encode(OpaqueScope.Role, role.Id);
        return Ok(new RoleDetailDto(
            roleToken, role.RoleCode, role.Name, role.Description, role.Status,
            validMenus.Select(m => _opaqueId.Encode(OpaqueScope.Menu, m.Id)).ToList()));
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = "Menu:roles")]
    public async Task<IActionResult> DeleteRole(string id)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Role, id, out var roleId))
            return NotFound();

        var role = await _context.Roles
            .Include(r => r.Users)
            .FirstOrDefaultAsync(r => r.Id == roleId);
        if (role == null) return NotFound();

        if (role.Users.Any())
            return BadRequest(new { message = $"Cannot delete role '{role.Name}'. It is assigned to {role.Users.Count} user(s)." });

        _context.Roles.Remove(role);
        await _context.SaveChangesAsync();
        return NoContent();
    }

    private async Task<List<(int Id, string MenuCode)>> FilterValidMenusAsync(IEnumerable<string> menuIds)
    {
        var decodedIds = new HashSet<int>();
        foreach (var token in menuIds)
        {
            if (_opaqueId.TryDecode(OpaqueScope.Menu, token, out var menuId))
                decodedIds.Add(menuId);
        }

        if (decodedIds.Count == 0)
            return new List<(int Id, string MenuCode)>();

        var menus = await _context.Menus
            .Where(m => decodedIds.Contains(m.Id))
            .Select(m => new { m.Id, m.MenuCode })
            .ToListAsync();
        return menus.Select(m => (m.Id, m.MenuCode)).ToList();
    }
}
