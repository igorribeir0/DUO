using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace Duo.Api.Services;

// All outgoing mail is transactional. No user-supplied destination URL or HTML.
public sealed class AccountEmail(HttpClient http, IConfiguration config, ILogger<AccountEmail> log)
{
    public bool Ready => config.GetValue<bool>("Duo:EmailEnabled") &&
        !string.IsNullOrWhiteSpace(config["Email:ApiKey"]) &&
        !string.IsNullOrWhiteSpace(config["Email:From"]) &&
        !string.IsNullOrWhiteSpace(config["DataProtection:KeyPath"]) &&
        Uri.TryCreate(config["Duo:PublicUrl"], UriKind.Absolute, out var url) &&
        url.Scheme == Uri.UriSchemeHttps && url.AbsolutePath == "/" &&
        string.IsNullOrEmpty(url.UserInfo) && string.IsNullOrEmpty(url.Query) &&
        string.IsNullOrEmpty(url.Fragment);

    public bool RequiresVerification => config.GetValue<bool>("Duo:RequireVerifiedEmail");

    private string? PilotEmail
    {
        get
        {
            var email = config["Duo:RegistrationPilotEmail"]?.Trim();
            return !string.IsNullOrWhiteSpace(email) &&
                System.Net.Mail.MailAddress.TryCreate(email, out var parsed) &&
                string.Equals(parsed.Address, email, StringComparison.OrdinalIgnoreCase)
                ? email : null;
        }
    }

    public bool RegistrationAllowed(IWebHostEnvironment env) =>
        PublicRegistrationAllowed(env) ||
        (RequiresVerification && Ready && PilotEmail != null);

    private bool PublicRegistrationAllowed(IWebHostEnvironment env) =>
        config.GetValue("Duo:AllowRegistration", env.IsDevelopment()) &&
        (env.IsDevelopment() && !RequiresVerification || RequiresVerification && Ready);

    // Do not expose the configured pilot address in public options.
    public bool RegistrationAllowed(IWebHostEnvironment env, string email) =>
        PublicRegistrationAllowed(env) ||
        (RequiresVerification && Ready && PilotEmail is { } pilot &&
            string.Equals(pilot, email.Trim(), StringComparison.OrdinalIgnoreCase));

    public async Task<bool> SendAsync(string email, string token, bool reset, CancellationToken ct = default)
    {
        if (!Ready) { log.LogWarning("Account email provider configuration unavailable."); return false; }
        // Fragments keep the token out of HTTP request URLs and ordinary access logs.
        var encoded = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var link = config["Duo:PublicUrl"]!.TrimEnd('/') + "/#auth=" +
            (reset ? "reset" : "verify") + "&email=" + Uri.EscapeDataString(email) +
            "&token=" + Uri.EscapeDataString(encoded);
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config["Email:ApiKey"]);
        var title = reset ? "Redefinir senha do DUO" : "Confirme seu e-mail no DUO";
        request.Content = JsonContent.Create(new
        {
            from = config["Email:From"],
            to = new[] { email },
            subject = title,
            text = title + "\n\nAbra o link abaixo para continuar:\n" + link +
                "\n\nO link expira em 30 minutos. Se nao solicitou a operacao, ignore esta mensagem."
        });
        try
        {
            using var response = await http.SendAsync(request, ct);
            if (response.IsSuccessStatusCode) { log.LogInformation("Account email provider accepted request."); return true; }
            log.LogWarning("Account email provider returned HTTP {StatusCode}.", (int)response.StatusCode);
        }
        catch (HttpRequestException)
        {
            log.LogWarning("Account email provider unavailable.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            log.LogWarning("Account email provider timed out.");
        }
        return false;
    }

    public static bool TryDecode(string encoded, out string token)
    {
        token = "";
        if (string.IsNullOrWhiteSpace(encoded) || encoded.Length > 4096) return false;
        try { token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(encoded)); }
        catch (FormatException) { return false; }
        catch (ArgumentException) { return false; }
        return token.Length > 0;
    }
}
