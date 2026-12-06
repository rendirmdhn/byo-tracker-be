using ByoTracker.Api.Data;

namespace ByoTracker.Api.Services;

public class CodeGeneratorService
{
    private readonly AppDbContext _context;

    public CodeGeneratorService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<string> GenerateUserCodeAsync()
    {
        var nextVal = await _context.GetNextSequenceValueAsync("UserCodeSeq");
        return $"BYO-{nextVal:D4}";
    }

    public async Task<string> GenerateRoleCodeAsync()
    {
        var nextVal = await _context.GetNextSequenceValueAsync("RoleCodeSeq");
        return $"RL-ID{nextVal:D4}";
    }

    public async Task<string> GenerateMenuCodeAsync()
    {
        var nextVal = await _context.GetNextSequenceValueAsync("MenuCodeSeq");
        return $"MNU-{nextVal:D4}";
    }

    public async Task<string> GenerateEventCodeAsync()
    {
        var nextVal = await _context.GetNextSequenceValueAsync("EventCodeSeq");
        return $"PR-ID{nextVal:D4}";
    }

    public async Task<string> GenerateTaskCodeAsync()
    {
        var nextVal = await _context.GetNextSequenceValueAsync("TaskCodeSeq");
        return $"TSK-{nextVal:D4}";
    }

    public async Task<string> GenerateContactCodeAsync()
    {
        var nextVal = await _context.GetNextSequenceValueAsync("ContactCodeSeq");
        return $"CT-ID{nextVal:D4}";
    }

    public async Task<string> GenerateParticipantCodeAsync()
    {
        var nextVal = await _context.GetNextSequenceValueAsync("ParticipantCodeSeq");
        return $"PRT-{nextVal:D4}";
    }

    public async Task<string> GenerateContentCodeAsync()
    {
        var nextVal = await _context.GetNextSequenceValueAsync("ContentCodeSeq");
        return $"CNT-ID{nextVal:D4}";
    }

    public async Task<string> GenerateActivityCodeAsync()
    {
        var nextVal = await _context.GetNextSequenceValueAsync("ActivityCodeSeq");
        return $"ACT-ID{nextVal:D4}";
    }

    public async Task<string> GenerateAttachmentCodeAsync()
    {
        var nextVal = await _context.GetNextSequenceValueAsync("AttachmentCodeSeq");
        return $"ATT-ID{nextVal:D4}";
    }

    public async Task<string> GenerateMeetingCodeAsync()
    {
        var nextVal = await _context.GetNextSequenceValueAsync("MeetingCodeSeq");
        return $"MTG-ID{nextVal:D4}";
    }
}
