using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;

namespace Duo.Api.Services;

// Origin-side gate: a Host header, unsigned email header or Cloudflare cookie is not proof.
public sealed class AdminAccessGate(HttpClient http, IConfiguration config, IWebHostEnvironment env)
{
    public const string AdminHost = "admin.duolei.com.br";
    private readonly SemaphoreSlim refresh = new(1,1);
    private JsonWebKeySet? keys;
    private DateTimeOffset fetched;
    private string? cachedIssuer;

    public static bool ValidIssuer(string? value) =>
        Uri.TryCreate(value,UriKind.Absolute,out var uri) &&
        uri.Scheme == "https" && uri.IsDefaultPort && uri.UserInfo == "" &&
        uri.AbsolutePath == "/" && uri.Query == "" && uri.Fragment == "" &&
        uri.Host.EndsWith(".cloudflareaccess.com",StringComparison.OrdinalIgnoreCase) &&
        uri.Host.Count(c => c == '.') == 2 &&
        string.Equals(value,"https://" + uri.Host,StringComparison.Ordinal);

    public bool OnlineConfigured => env.IsProduction() &&
        config.GetValue<bool>("Duo:Admin:OnlineEnabled") &&
        ValidIssuer(config["Duo:Admin:AccessIssuer"]) &&
        config["Duo:Admin:AccessAudience"] is { Length: 64 } audience &&
        audience.All(Uri.IsHexDigit) &&
        !string.IsNullOrWhiteSpace(config["Duo:Admin:AccessEmail"]) &&
        config["Duo:Admin:AuditDirectory"] == "/data/admin-audit";

    public async Task<bool> Allowed(HttpContext context)
    {
        if (env.IsDevelopment())
        {
            var remote = context.Connection.RemoteIpAddress;
            return remote != null && System.Net.IPAddress.IsLoopback(remote.IsIPv4MappedToIPv6 ? remote.MapToIPv4() : remote) &&
                (string.Equals(context.Request.Host.Host,"localhost",StringComparison.OrdinalIgnoreCase) ||
                context.Request.Host.Host is "127.0.0.1" or "[::1]");
        }
        if (!OnlineConfigured || !string.Equals(context.Request.Host.Host,AdminHost,StringComparison.OrdinalIgnoreCase))
            return false;
        var header = context.Request.Headers["Cf-Access-Jwt-Assertion"];
        if (header.Count != 1 || header[0] is not { Length: > 0 and <= 16384 } token) return false;
        var issuer = config["Duo:Admin:AccessIssuer"]!;
        var audience = config["Duo:Admin:AccessAudience"]!;
        var expectedEmail = config["Duo:Admin:AccessEmail"]!.Trim();
        try
        {
            await refresh.WaitAsync(context.RequestAborted);
            JsonWebKeySet current;
            try
            {
                if (keys == null || cachedIssuer != issuer || DateTimeOffset.UtcNow >= fetched.AddMinutes(5))
                {
                    var body = await http.GetStringAsync(issuer + "/cdn-cgi/access/certs",context.RequestAborted);
                    if (body.Length > 262144) return false;
                    var next = new JsonWebKeySet(body);
                    if (next.Keys.Count == 0) return false;
                    keys = next;
                    cachedIssuer = issuer;
                    fetched = DateTimeOffset.UtcNow;
                }
                current = keys;
            }
            finally { refresh.Release(); }
            var handler = new JwtSecurityTokenHandler { MapInboundClaims = false, MaximumTokenSizeInBytes = 16384 };
            var principal = handler.ValidateToken(token,new TokenValidationParameters
            {
                RequireSignedTokens = true, RequireExpirationTime = true,
                ValidateIssuer = true, ValidIssuer = issuer,
                ValidateAudience = true, ValidAudience = audience,
                ValidateIssuerSigningKey = true, IssuerSigningKeys = current.GetSigningKeys(),
                ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(15),
                ValidAlgorithms = new[] { SecurityAlgorithms.RsaSha256 }
            },out _);
            return principal.FindFirstValue("type") == "app" &&
                string.Equals(principal.FindFirstValue("email"),expectedEmail,StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(principal.FindFirstValue("sub"));
        }
        catch (Exception ex) when (ex is SecurityTokenException or ArgumentException or HttpRequestException or System.Text.Json.JsonException ||
            ex is OperationCanceledException && !context.RequestAborted.IsCancellationRequested)
        {
            return false;
        }
    }
}
