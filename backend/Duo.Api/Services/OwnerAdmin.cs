using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Duo.Api.Helpers;

namespace Duo.Api.Services;

// Owner-only second factor. Production additionally requires AdminAccessGate on every request.
public sealed class OwnerAdmin(IConfiguration config, IWebHostEnvironment env)
{
    private readonly object gate = new();
    private readonly SemaphoreSlim auditGate = new(1, 1);
    private byte[]? sessionHash;
    private string? sessionJti;
    private string? sessionStamp;
    private DateTimeOffset expires;
    private long lastStep = -1;
    private DateTimeOffset window;
    private int attempts;
    private string auditPath => env.IsProduction() ? "/data/admin-audit/events.jsonl" : Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DUO", "admin-audit", "events.jsonl");
    public bool Enabled => (env.IsDevelopment() || (env.IsProduction() && config.GetValue<bool>("Duo:Admin:OnlineEnabled") && config["Duo:Admin:AuditDirectory"] == "/data/admin-audit")) && config.GetValue<bool>("Duo:Admin:Enabled") &&
        Guid.TryParse(config["Duo:Admin:OwnerUserId"], out var owner) && owner != Guid.Empty &&
        DecodeBase32(config["Duo:Admin:TotpSecret"]) is { Length: >= 20 };

    public bool IsOwner(ClaimsPrincipal principal) => Enabled &&
        Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id) &&
        id == Guid.Parse(config["Duo:Admin:OwnerUserId"]!) &&
        !string.IsNullOrEmpty(principal.FindFirstValue(JwtRegisteredClaimNames.Jti)) &&
        !string.IsNullOrEmpty(principal.FindFirstValue(AccountSession.ClaimType));

    public bool TakeAttempt()
    {
        lock (gate)
        {
            var now = DateTimeOffset.UtcNow;
            if (now >= window.AddMinutes(5)) { window = now; attempts = 0; }
            if (attempts >= 5) return false;
            attempts++;
            return true;
        }
    }

    public (string Token, DateTimeOffset Expires)? Unlock(ClaimsPrincipal principal, string code)
    {
        if (!IsOwner(principal) || code.Length != 6 || code.Any(c => c < '0' || c > '9')) return null;
        var secret = DecodeBase32(config["Duo:Admin:TotpSecret"]);
        if (secret == null) return null;
        lock (gate)
        {
            var step = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30;
            long accepted = -1;
            for (var i = step - 1; i <= step + 1; i++)
            {
                var expected = Totp(secret, i);
                if (CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(code)) && i > lastStep)
                    accepted = i;
            }
            CryptographicOperations.ZeroMemory(secret);
            if (accepted < 0) return null;
            lastStep = accepted;
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            sessionHash = SHA256.HashData(Encoding.ASCII.GetBytes(token));
            sessionJti = principal.FindFirstValue(JwtRegisteredClaimNames.Jti);
            sessionStamp = principal.FindFirstValue(AccountSession.ClaimType);
            expires = DateTimeOffset.UtcNow.AddMinutes(5);
            return (token, expires);
        }
    }

    public bool Authorized(ClaimsPrincipal principal, string? token)
    {
        if (!IsOwner(principal) || token is not { Length: 64 }) return false;
        lock (gate)
            return sessionHash != null && DateTimeOffset.UtcNow < expires &&
                sessionJti == principal.FindFirstValue(JwtRegisteredClaimNames.Jti) &&
                sessionStamp == principal.FindFirstValue(AccountSession.ClaimType) &&
                CryptographicOperations.FixedTimeEquals(sessionHash, SHA256.HashData(Encoding.ASCII.GetBytes(token)));
    }

    public void Close(ClaimsPrincipal principal, string? token)
    {
        lock (gate)
        {
            if (!Authorized(principal, token)) return;
            if (sessionHash != null) CryptographicOperations.ZeroMemory(sessionHash);
            sessionHash = null;
            sessionJti = null;
            sessionStamp = null;
            expires = default;
        }
    }

    // RFC 6238, HMAC-SHA1, 30-second steps, 6 digits; compatible with standard authenticators.
    public static string Totp(byte[] secret, long step)
    {
        Span<byte> counter = stackalloc byte[8];
        System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(counter, step);
        var hash = HMACSHA1.HashData(secret, counter);
        var offset = hash[^1] & 15;
        var value = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(offset, 4)) & 0x7fffffff;
        return (value % 1000000).ToString("D6", CultureInfo.InvariantCulture);
    }

    public static byte[]? DecodeBase32(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 128) return null;
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var output = new List<byte>();
        int bits = 0, buffer = 0;
        foreach (var ch in value.Trim().TrimEnd('=').ToUpperInvariant())
        {
            var digit = alphabet.IndexOf(ch);
            if (digit < 0) return null;
            buffer = (buffer << 5) | digit;
            bits += 5;
            if (bits >= 8) { bits -= 8; output.Add((byte)(buffer >> bits)); buffer &= (1 << bits) - 1; }
        }
        return output.ToArray();
    }

    // Local audit is append-only through this service, not tamper-resistant against host admins.
    // Fail closed: do not disclose data or perform support actions if an audit entry cannot be written.
    public async Task<bool> AuditAsync(ClaimsPrincipal principal, string action, Guid? target, string reason, CancellationToken ct, IReadOnlyCollection<Guid>? disclosed = null)
    {
        if (!IsOwner(principal)) return false;
        await auditGate.WaitAsync(ct);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(auditPath)!);
            if (File.Exists(auditPath) && new FileInfo(auditPath).Length >= 10 * 1024 * 1024) return false;
            var entry = JsonSerializer.Serialize(new { at = DateTimeOffset.UtcNow,
                actor = principal.FindFirstValue(JwtRegisteredClaimNames.Sub), action, target, reason, disclosed });
            await File.AppendAllTextAsync(auditPath, entry + Environment.NewLine, Encoding.UTF8, ct);
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        finally { auditGate.Release(); }
    }
}
