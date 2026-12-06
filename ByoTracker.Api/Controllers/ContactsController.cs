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
public class ContactsController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly CodeGeneratorService _codeGen;
    private readonly IOpaqueIdService _opaqueId;

    public ContactsController(AppDbContext context, CodeGeneratorService codeGen, IOpaqueIdService opaqueId)
    {
        _context = context;
        _codeGen = codeGen;
        _opaqueId = opaqueId;
    }

    [HttpGet]
    public async Task<ActionResult<List<ContactDto>>> GetContacts([FromQuery] string? search)
    {
        var query = _context.Contacts.AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.ToLower();
            query = query.Where(c =>
                c.FullName.ToLower().Contains(s) ||
                (c.Organization != null && c.Organization.ToLower().Contains(s)) ||
                (c.Profession != null && c.Profession.ToLower().Contains(s)) ||
                c.ContactCode.ToLower().Contains(s));
        }

        var rawItems = await query
            .OrderBy(c => c.FullName)
            .Select(c => new
            {
                c.Id,
                c.ContactCode,
                c.FullName,
                c.Organization,
                c.Profession,
                c.Email,
                c.Whatsapp,
                c.BasedIn,
                c.Notes
            })
            .ToListAsync();

        var items = rawItems
            .Select(c => new ContactDto(
                _opaqueId.Encode(OpaqueScope.Contact, c.Id),
                c.ContactCode, c.FullName, c.Organization,
                c.Profession, c.Email, c.Whatsapp, c.BasedIn, c.Notes))
            .ToList();

        return Ok(items);
    }

    [HttpPost]
    public async Task<ActionResult<ContactDto>> CreateContact([FromBody] SaveContactRequest req)
    {
        var code = await _codeGen.GenerateContactCodeAsync();
        var contact = new Contact
        {
            ContactCode  = code,
            FullName     = req.FullName,
            Organization = req.Organization,
            Profession   = req.Profession,
            Email        = req.Email,
            Whatsapp     = req.Whatsapp,
            BasedIn      = req.BasedIn,
            Notes        = req.Notes
        };
        _context.Contacts.Add(contact);
        await _context.SaveChangesAsync();

        return Ok(new ContactDto(
            _opaqueId.Encode(OpaqueScope.Contact, contact.Id),
            contact.ContactCode, contact.FullName, contact.Organization,
            contact.Profession, contact.Email, contact.Whatsapp, contact.BasedIn, contact.Notes));
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<ContactDto>> UpdateContact(string id, [FromBody] SaveContactRequest req)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Contact, id, out var contactId))
            return NotFound();

        var c = await _context.Contacts.FindAsync(contactId);
        if (c == null) return NotFound();

        c.FullName     = req.FullName;
        c.Organization = req.Organization;
        c.Profession   = req.Profession;
        c.Email        = req.Email;
        c.Whatsapp     = req.Whatsapp;
        c.BasedIn      = req.BasedIn;
        c.Notes        = req.Notes;
        await _context.SaveChangesAsync();

        return Ok(new ContactDto(
            _opaqueId.Encode(OpaqueScope.Contact, c.Id),
            c.ContactCode, c.FullName, c.Organization,
            c.Profession, c.Email, c.Whatsapp, c.BasedIn, c.Notes));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteContact(string id)
    {
        if (!_opaqueId.TryDecode(OpaqueScope.Contact, id, out var contactId))
            return NotFound();

        var c = await _context.Contacts.FindAsync(contactId);
        if (c == null) return NotFound();

        _context.Contacts.Remove(c);
        await _context.SaveChangesAsync();
        return NoContent();
    }
}
