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
[Authorize(Policy = "Menu:content")]
public class ContentsController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly CodeGeneratorService _codeGen;
    private readonly IOpaqueIdService _opaqueId;

    public ContentsController(AppDbContext context, CodeGeneratorService codeGen, IOpaqueIdService opaqueId)
    {
        _context = context;
        _codeGen = codeGen;
        _opaqueId = opaqueId;
    }

    [HttpGet("event-options")]
    public async Task<ActionResult<List<EventOptionDto>>> GetEventOptions()
    {
        var rawItems = await _context.Events
            .OrderBy(e => e.StartDate)
            .Select(e => new { e.Id, e.EventCode, e.Title })
            .ToListAsync();

        var items = rawItems
            .Select(e => new EventOptionDto(_opaqueId.Encode(OpaqueScope.Event, e.Id), e.EventCode, e.Title))
            .ToList();
        return Ok(items);
    }

    [HttpGet]
    public async Task<ActionResult<ContentsPagedResponse>> GetContents(
        [FromQuery] string? search,
        [FromQuery] int? year,
        [FromQuery] int? month,
        [FromQuery] string? platform,
        [FromQuery] string? pillar,
        [FromQuery] string? format,
        [FromQuery] string? picUserId,
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10)
    {
        var query = _context.Contents
            .Include(c => c.PicUser)
            .Include(c => c.RelatedEvent)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.ToLower();
            query = query.Where(c =>
                c.ContentCode.ToLower().Contains(s) ||
                c.Title.ToLower().Contains(s) ||
                (c.RelatedProjectName != null && c.RelatedProjectName.ToLower().Contains(s)));
        }
        if (year.HasValue)
            query = query.Where(c => c.PublishDate.HasValue && c.PublishDate.Value.Year == year.Value);
        if (month.HasValue)
            query = query.Where(c => c.PublishDate.HasValue && c.PublishDate.Value.Month == month.Value);
        if (!string.IsNullOrWhiteSpace(platform))
            query = query.Where(c => c.Platform == platform);
        if (!string.IsNullOrWhiteSpace(pillar))
            query = query.Where(c => c.Pillar == pillar);
        if (!string.IsNullOrWhiteSpace(format))
            query = query.Where(c => c.Format == format);
        if (!string.IsNullOrWhiteSpace(picUserId))
        {
            if (!_opaqueId.TryDecode(OpaqueScope.User, picUserId, out var decodedPicId))
            {
                return Ok(new ContentsPagedResponse(
                    new List<ContentListDto>(), 0, page, pageSize,
                    new ContentSummaryMetricsDto(0, 0, 0, 0)));
            }
            query = query.Where(c => c.PicUser != null && c.PicUser.Id == decodedPicId);
        }
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(c => c.Status == status);

        var totalCount = await query.CountAsync();
        var rawItems = await query
            .OrderBy(c => c.PublishDate ?? DateTime.MaxValue)
            .ThenBy(c => c.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new
            {
                c.Id,
                c.ContentCode,
                c.Title,
                c.Platform,
                c.Pillar,
                c.Format,
                c.ContentSource,
                RelatedEventId = c.RelatedEvent != null ? (int?)c.RelatedEvent.Id : null,
                RelatedEventTitle = c.RelatedEvent != null ? c.RelatedEvent.Title : c.RelatedProjectName,
                c.PublishDate,
                PicUserId = c.PicUser != null ? (int?)c.PicUser.Id : null,
                PicName = c.PicUser != null ? c.PicUser.FullName : "Unassigned",
                c.Status
            })
            .ToListAsync();

        var items = rawItems
            .Select(c => new ContentListDto(
                _opaqueId.Encode(OpaqueScope.Content, c.Id),
                c.ContentCode,
                c.Title,
                c.Platform,
                c.Pillar,
                c.Format,
                c.ContentSource,
                _opaqueId.EncodeNullable(OpaqueScope.Event, c.RelatedEventId),
                c.RelatedEventTitle,
                c.PublishDate,
                _opaqueId.EncodeNullable(OpaqueScope.User, c.PicUserId),
                c.PicName,
                c.Status
            ))
            .ToList();

        var allContents = await _context.Contents.ToListAsync();
        var metrics = new ContentSummaryMetricsDto(
            allContents.Count(c => c.Status == "Planned"),
            allContents.Count(c => c.Status == "Production"),
            allContents.Count(c => c.Status == "In Review" || c.Status == "Revision"),
            allContents.Count(c => c.Status == "Published")
        );

        return Ok(new ContentsPagedResponse(items, totalCount, page, pageSize, metrics));
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<ContentDetailDto>> GetContent(string id)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Content, id, out var contentId))
            return NotFound();

        var c = await _context.Contents
            .Include(x => x.PicUser)
            .Include(x => x.RelatedEvent)
            .FirstOrDefaultAsync(x => x.Id == contentId);
        if (c == null) return NotFound();

        return Ok(ToDetailDto(c));
    }

    [HttpPost]
    public async Task<ActionResult<ContentDetailDto>> CreateContent([FromBody] SaveContentRequest req)
    {
        string? relatedEventCode = null;
        if (!string.IsNullOrWhiteSpace(req.RelatedEventId))
        {
            if (!_opaqueId.TryDecode(OpaqueScope.Event, req.RelatedEventId, out var decodedEventId))
                return BadRequest(new { message = "Invalid related event." });
            relatedEventCode = await _context.Events.Where(e => e.Id == decodedEventId).Select(e => e.EventCode).FirstOrDefaultAsync();
            if (relatedEventCode == null)
                return BadRequest(new { message = "Invalid related event." });
        }

        string? picUserCode = null;
        if (!string.IsNullOrWhiteSpace(req.PicUserId))
        {
            if (!_opaqueId.TryDecode(OpaqueScope.User, req.PicUserId, out var decodedPicId))
                return BadRequest(new { message = "Invalid PIC user." });
            picUserCode = await _context.Users.Where(u => u.Id == decodedPicId).Select(u => u.UserCode).FirstOrDefaultAsync();
            if (picUserCode == null)
                return BadRequest(new { message = "Invalid PIC user." });
        }

        var code = await _codeGen.GenerateContentCodeAsync();

        var content = new Content
        {
            ContentCode        = code,
            Title              = req.Title,
            Platform           = req.Platform,
            Pillar             = req.Pillar,
            Format             = req.Format,
            ContentSource      = req.ContentSource,
            RelatedEventCode   = relatedEventCode,
            RelatedProjectName = req.RelatedProjectName,
            PublishDate        = req.PublishDate,
            PicUserCode        = picUserCode,
            Brief              = req.Brief,
            Status             = req.Status
        };

        _context.Contents.Add(content);
        await _context.SaveChangesAsync();

        var created = await _context.Contents
            .Include(x => x.PicUser)
            .Include(x => x.RelatedEvent)
            .FirstAsync(x => x.Id == content.Id);
        var contentToken = _opaqueId.Encode(OpaqueScope.Content, created.Id);
        return CreatedAtAction(nameof(GetContent), new { id = contentToken }, ToDetailDto(created));
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<ContentDetailDto>> UpdateContent(string id, [FromBody] SaveContentRequest req)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Content, id, out var contentId))
            return NotFound();

        var content = await _context.Contents
            .Include(x => x.PicUser)
            .Include(x => x.RelatedEvent)
            .FirstOrDefaultAsync(x => x.Id == contentId);
        if (content == null) return NotFound();

        string? relatedEventCode = null;
        if (!string.IsNullOrWhiteSpace(req.RelatedEventId))
        {
            if (!_opaqueId.TryDecode(OpaqueScope.Event, req.RelatedEventId, out var decodedEventId))
                return BadRequest(new { message = "Invalid related event." });
            relatedEventCode = await _context.Events.Where(e => e.Id == decodedEventId).Select(e => e.EventCode).FirstOrDefaultAsync();
            if (relatedEventCode == null)
                return BadRequest(new { message = "Invalid related event." });
        }

        string? picUserCode = null;
        if (!string.IsNullOrWhiteSpace(req.PicUserId))
        {
            if (!_opaqueId.TryDecode(OpaqueScope.User, req.PicUserId, out var decodedPicId))
                return BadRequest(new { message = "Invalid PIC user." });
            picUserCode = await _context.Users.Where(u => u.Id == decodedPicId).Select(u => u.UserCode).FirstOrDefaultAsync();
            if (picUserCode == null)
                return BadRequest(new { message = "Invalid PIC user." });
        }

        content.Title              = req.Title;
        content.Platform           = req.Platform;
        content.Pillar             = req.Pillar;
        content.Format             = req.Format;
        content.ContentSource      = req.ContentSource;
        content.RelatedEventCode   = relatedEventCode;
        content.RelatedProjectName = req.RelatedProjectName;
        content.PublishDate        = req.PublishDate;
        content.PicUserCode        = picUserCode;
        content.Brief              = req.Brief;
        content.Status             = req.Status;

        await _context.SaveChangesAsync();
        await _context.Entry(content).Reference(x => x.PicUser).LoadAsync();
        await _context.Entry(content).Reference(x => x.RelatedEvent).LoadAsync();
        return Ok(ToDetailDto(content));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteContent(string id)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Content, id, out var contentId))
            return NotFound();

        var content = await _context.Contents.FindAsync(contentId);
        if (content == null) return NotFound();

        _context.Contents.Remove(content);
        await _context.SaveChangesAsync();
        return NoContent();
    }

    private ContentDetailDto ToDetailDto(Content c) => new(
        _opaqueId.Encode(OpaqueScope.Content, c.Id),
        c.ContentCode,
        c.Title,
        c.Platform,
        c.Pillar,
        c.Format,
        c.ContentSource,
        _opaqueId.EncodeNullable(OpaqueScope.Event, c.RelatedEvent?.Id),
        c.RelatedEvent?.Title ?? c.RelatedProjectName,
        c.PublishDate,
        _opaqueId.EncodeNullable(OpaqueScope.User, c.PicUser?.Id),
        c.PicUser?.FullName ?? "Unassigned",
        c.Brief,
        c.Status
    );
}
