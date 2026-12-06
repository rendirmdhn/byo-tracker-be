using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace ByoTracker.Api.Services;

public static class OpaqueScope
{
    public const string Event = "evt";
    public const string Task = "tsk";
    public const string TaskUpdate = "tup";
    public const string TaskAttachment = "tat";
    public const string TaskMeeting = "tmt";
    public const string Milestone = "mst";
    public const string Participant = "prt";
    public const string Activity = "act";
    public const string ActivityParticipant = "acp";
    public const string Contact = "ctc";
    public const string Content = "cnt";
    public const string User = "usr";
    public const string Role = "rol";
    public const string Menu = "mnu";
    public const string Notification = "not";
}

public interface IOpaqueIdService
{
    string Encode(string scope, int id);
    string? EncodeNullable(string scope, int? id);
    bool TryDecode(string scope, string? token, out int id);
    int? Decode(string scope, string? token);
}

public sealed class OpaqueIdService : IOpaqueIdService
{
    private readonly byte[] _masterKey;

    public OpaqueIdService(IConfiguration config)
    {
        var secret = config["OpaqueId:Secret"];
        if (string.IsNullOrWhiteSpace(secret))
        {
            secret = config["Jwt:Key"] ?? throw new InvalidOperationException("OpaqueId secret key is not configured.");
        }
        _masterKey = Encoding.UTF8.GetBytes(secret);
    }

    public string Encode(string scope, int id)
    {
        var scopeKey = DeriveScopeKey(scope);
        Span<byte> payload = stackalloc byte[8];
        Span<byte> cipher = payload[..4];

        var feistel = Permute(scopeKey, unchecked((uint)id));
        BinaryPrimitives.WriteUInt32BigEndian(cipher, feistel);

        Span<byte> fullMac = stackalloc byte[32];
        HMACSHA256.HashData(scopeKey, cipher, fullMac);
        fullMac[..4].CopyTo(payload[4..8]);

        return ToBase64Url(payload);
    }

    public string? EncodeNullable(string scope, int? id) =>
        id.HasValue ? Encode(scope, id.Value) : null;

    public bool TryDecode(string scope, string? token, out int id)
    {
        id = 0;
        if (string.IsNullOrWhiteSpace(token) || !TryFromBase64Url(token.Trim(), out var payload) || payload.Length != 8)
            return false;

        var scopeKey = DeriveScopeKey(scope);
        Span<byte> expectedMac = stackalloc byte[32];
        HMACSHA256.HashData(scopeKey, payload.AsSpan(0, 4), expectedMac);

        if (!CryptographicOperations.FixedTimeEquals(payload.AsSpan(4, 4), expectedMac[..4]))
            return false;

        var permuted = BinaryPrimitives.ReadUInt32BigEndian(payload.AsSpan(0, 4));
        var raw = Unpermute(scopeKey, permuted);
        id = unchecked((int)raw);
        return id > 0;
    }

    public int? Decode(string scope, string? token) =>
        TryDecode(scope, token, out var id) ? id : null;

    private byte[] DeriveScopeKey(string scope) =>
        HMACSHA256.HashData(_masterKey, Encoding.UTF8.GetBytes($"byo-opaque:{scope}"));

    private static uint Permute(byte[] scopeKey, uint value)
    {
        ushort left = (ushort)(value >> 16);
        ushort right = (ushort)(value & 0xFFFF);
        for (byte round = 0; round < 4; round++)
        {
            var f = RoundFunc(scopeKey, round, right);
            var nextLeft = right;
            var nextRight = (ushort)(left ^ f);
            left = nextLeft;
            right = nextRight;
        }
        return ((uint)left << 16) | right;
    }

    private static uint Unpermute(byte[] scopeKey, uint value)
    {
        ushort left = (ushort)(value >> 16);
        ushort right = (ushort)(value & 0xFFFF);
        for (int round = 3; round >= 0; round--)
        {
            var prevRight = left;
            var f = RoundFunc(scopeKey, (byte)round, prevRight);
            var prevLeft = (ushort)(right ^ f);
            left = prevLeft;
            right = prevRight;
        }
        return ((uint)left << 16) | right;
    }

    private static ushort RoundFunc(byte[] scopeKey, byte round, ushort half)
    {
        Span<byte> input = stackalloc byte[3];
        input[0] = round;
        BinaryPrimitives.WriteUInt16BigEndian(input[1..], half);

        Span<byte> hash = stackalloc byte[32];
        HMACSHA256.HashData(scopeKey, input, hash);
        return BinaryPrimitives.ReadUInt16BigEndian(hash[..2]);
    }

    private static string ToBase64Url(ReadOnlySpan<byte> bytes) =>
        Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

    private static bool TryFromBase64Url(string input, out byte[] bytes)
    {
        bytes = Array.Empty<byte>();
        var padded = input.Replace('-', '+').Replace('_', '/');
        switch (padded.Length % 4)
        {
            case 2: padded += "=="; break;
            case 3: padded += "="; break;
            case 1: return false;
        }
        try
        {
            bytes = Convert.FromBase64String(padded);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
