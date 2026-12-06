using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ByoTracker.Api.Data;
using ByoTracker.Api.Dtos;
using ByoTracker.Api.Services;

namespace ByoTracker.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class MenusController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IOpaqueIdService _opaqueId;

    public MenusController(AppDbContext context, IOpaqueIdService opaqueId)
    {
        _context = context;
        _opaqueId = opaqueId;
    }

    [HttpGet("tree")]
    public async Task<ActionResult<List<MenuDto>>> GetMenuTree()
    {
        var allMenus = await _context.Menus
            .OrderBy(m => m.SortOrder)
            .ToListAsync();

        var idByCode = allMenus.ToDictionary(m => m.MenuCode, m => m.Id);
        return Ok(BuildTree(allMenus, null, idByCode));
    }

    private List<MenuDto> BuildTree(List<Entities.Menu> all, string? parentCode, Dictionary<string, int> idByCode)
    {
        int? parentId = parentCode != null && idByCode.TryGetValue(parentCode, out var pid) ? pid : null;
        string? encodedParentId = _opaqueId.EncodeNullable(OpaqueScope.Menu, parentId);
        return all
            .Where(m => m.ParentCode == parentCode)
            .OrderBy(m => m.SortOrder)
            .Select(m => new MenuDto(
                _opaqueId.Encode(OpaqueScope.Menu, m.Id),
                m.Key, m.Label, m.Icon, m.Route,
                encodedParentId, m.SortOrder,
                BuildTree(all, m.MenuCode, idByCode)))
            .ToList();
    }
}
