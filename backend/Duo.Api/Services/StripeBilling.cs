using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Duo.Api.Helpers;
using Duo.Domain.Entities;

namespace Duo.Api.Services;

// Hosted Checkout. No card data, bank credentials or Stripe secret is returned to the browser.
// Pinned API version: subscription-level billing periods and invoice.payment_intent.
public sealed class StripeBilling(HttpClient http, IConfiguration config)
{
    public bool Live => config.GetValue<bool>("Duo:Billing:LiveMode");
    public bool Required => config.GetValue<bool>("Duo:Billing:RequireSubscription");
    public int Individual => config.GetValue<int>("Duo:Billing:IndividualMonthlyCents");
    public int Couple => config.GetValue<int>("Duo:Billing:CoupleMonthlyCents");
    private string Key => config["Stripe:SecretKey"] ?? "";
    private string WebhookSecret => config["Stripe:WebhookSecret"] ?? "";
    private string PublicUrl => (config["Duo:PublicUrl"] ?? "").TrimEnd('/');
    public string PriceId(string plan) => config[plan == "couple" ? "Stripe:CouplePriceId" : "Stripe:IndividualPriceId"] ?? "";
    public int Price(string plan) => plan == "couple" ? Couple : Individual;
    public bool Ready => config.GetValue<bool>("Duo:Billing:Enabled") &&
        (!Live || config.GetValue<bool>("Duo:Billing:AllowLivePayments")) &&
        (Key.StartsWith(Live ? "sk_live_" : "sk_test_", StringComparison.Ordinal) ||
         Key.StartsWith(Live ? "rk_live_" : "rk_test_", StringComparison.Ordinal)) &&
        WebhookSecret.StartsWith("whsec_", StringComparison.Ordinal) &&
        SafeId(PriceId("individual"), "price_") && SafeId(PriceId("couple"), "price_") &&
        PriceId("individual") != PriceId("couple") &&
        MembershipRules.ValidPrices(Individual, Couple) &&
        Uri.TryCreate(PublicUrl, UriKind.Absolute, out var uri) && uri.Scheme == "https" &&
        uri.AbsolutePath == "/" && uri.UserInfo == "" && uri.Query == "" && uri.Fragment == "";

    public static bool SafeId(string? id, string prefix) => id != null && id.StartsWith(prefix, StringComparison.Ordinal) &&
        id.Length <= 128 && id.Length > prefix.Length && id.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    private async Task<JsonElement> Send(HttpMethod method, string path, Dictionary<string,string>? fields,
        string? idempotency, CancellationToken ct)
    {
        if (!Ready) throw new InvalidOperationException("Billing unavailable.");
        using var req = new HttpRequestMessage(method, "https://api.stripe.com/v1/" + path);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Key);
        req.Headers.TryAddWithoutValidation("Stripe-Version", "2024-06-20");
        if (idempotency != null) req.Headers.TryAddWithoutValidation("Idempotency-Key", idempotency);
        if (fields != null) req.Content = new FormUrlEncodedContent(fields);
        using var response = await http.SendAsync(req, ct);
        // Do not surface provider response bodies or request credentials in logs.
        if (!response.IsSuccessStatusCode) throw new HttpRequestException("Billing provider rejected request.", null, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
    }

    public static JsonElement Field(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) ? v : default;
    public static string? Str(JsonElement e, string name) => Field(e, name) is { ValueKind: JsonValueKind.String } v ? v.GetString() : null;
    public static long Num(JsonElement e, string name) => Field(e, name) is { ValueKind: JsonValueKind.Number } v && v.TryGetInt64(out var n) ? n : -1;
    public static bool True(JsonElement e, string name) => Field(e,name).ValueKind == JsonValueKind.True;
    public static bool False(JsonElement e, string name) => Field(e,name).ValueKind == JsonValueKind.False;
    public bool ModeMatches(JsonElement e) => Live ? True(e, "livemode") : False(e, "livemode");

    public static string? HostedUrl(JsonElement e, string host) =>
        Uri.TryCreate(Str(e, "url"), UriKind.Absolute, out var uri) && uri.Scheme == "https" &&
        uri.Host.Equals(host, StringComparison.OrdinalIgnoreCase) && uri.IsDefaultPort && uri.UserInfo == "" ? uri.AbsoluteUri : null;

    public async Task<bool> CheckPrice(string id, int cents, CancellationToken ct)
    {
        if (!SafeId(id,"price_")) return false;
        var price = await Send(HttpMethod.Get, "prices/" + id, null, null, ct);
        var recurring = Field(price,"recurring");
        return Str(price,"id") == id && ModeMatches(price) && True(price,"active") &&
            Str(price,"currency") == "brl" && Num(price,"unit_amount") == cents &&
            Str(price,"billing_scheme") == "per_unit" && Str(recurring,"interval") == "month" &&
            Num(recurring,"interval_count") == 1 && Str(recurring,"usage_type") == "licensed";
    }

    public Task<JsonElement> CreateCheckout(PaidMembership order, string email, CancellationToken ct) =>
        Send(HttpMethod.Post,"checkout/sessions", new()
        {
            ["mode"] = "subscription", ["payment_method_types[0]"] = "card",
            ["line_items[0][price]"] = order.PriceId, ["line_items[0][quantity]"] = "1",
            ["client_reference_id"] = order.Id.ToString("N"),
            ["metadata[duo_order]"] = order.Id.ToString("N"),
            ["subscription_data[metadata][duo_order]"] = order.Id.ToString("N"),
            ["customer_email"] = email, ["locale"] = "pt-BR",
            ["success_url"] = PublicUrl + "/?billing=return", ["cancel_url"] = PublicUrl + "/?billing=cancel",
            ["expires_at"] = order.CheckoutExpiresAt.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)
        }, "duo-checkout-" + order.Id.ToString("N"), ct);

    public Task<JsonElement> Checkout(string id, CancellationToken ct) =>
        SafeId(id,"cs_") ? Send(HttpMethod.Get,"checkout/sessions/" + id,null,null,ct) : throw new ArgumentException("Invalid checkout.");
    public Task<JsonElement> Subscription(string id, CancellationToken ct) =>
        SafeId(id,"sub_") ? Send(HttpMethod.Get,"subscriptions/" + id +
        "?expand%5B%5D=latest_invoice.payment_intent.latest_charge",null,null,ct) : throw new ArgumentException("Invalid subscription.");
    public Task<JsonElement> Invoice(string id, CancellationToken ct) =>
        SafeId(id,"in_") ? Send(HttpMethod.Get,"invoices/" + id,null,null,ct) : throw new ArgumentException("Invalid invoice.");
    public Task<JsonElement> Charge(string id, CancellationToken ct) =>
        SafeId(id,"ch_") ? Send(HttpMethod.Get,"charges/" + id,null,null,ct) : throw new ArgumentException("Invalid charge.");

    public Task<JsonElement> Portal(string customer, CancellationToken ct) =>
        SafeId(customer,"cus_") ? Send(HttpMethod.Post,"billing_portal/sessions",new()
        { ["customer"] = customer, ["return_url"] = PublicUrl + "/?billing=return" },null,ct) : throw new ArgumentException("Invalid customer.");

    public bool ValidSignature(byte[] body, string header, DateTimeOffset now) =>
        Ready && VerifySignature(body, header, WebhookSecret, now);

    public static bool VerifySignature(byte[] body, string header, string secret, DateTimeOffset now)
    {
        if (body.Length > 262144 || header.Length > 4096 || secret.Length < 12) return false;
        var parts = header.Split(',');
        var times = parts.Where(p => p.StartsWith("t=", StringComparison.Ordinal)).ToArray();
        if (times.Length != 1 || !long.TryParse(times[0].AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out var t)) return false;
        var seconds = now.ToUnixTimeSeconds();
        if (t < seconds - 300 || t > seconds + 300) return false;
        var prefix = Encoding.UTF8.GetBytes(times[0][2..] + ".");
        var input = new byte[prefix.Length + body.Length];
        prefix.CopyTo(input,0); body.CopyTo(input,prefix.Length);
        var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret),input);
        foreach (var p in parts.Where(p => p.StartsWith("v1=", StringComparison.Ordinal)))
        {
            if (p.Length != 67) continue;
            try { if (CryptographicOperations.FixedTimeEquals(expected, Convert.FromHexString(p[3..]))) return true; }
            catch (FormatException) { }
        }
        return false;
    }
}
