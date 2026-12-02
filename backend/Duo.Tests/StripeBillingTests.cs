using System.Security.Cryptography;
using System.Text;
using Duo.Api.Services;

namespace Duo.Tests;

public sealed class StripeBillingTests
{
    private const string Secret = "whsec_unit_test_only_never_production";

    private static string Header(byte[] payload, DateTimeOffset timestamp)
    {
        var t = timestamp.ToUnixTimeSeconds();
        var prefix = Encoding.UTF8.GetBytes(t + ".");
        var input = prefix.Concat(payload).ToArray();
        var signature = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(Secret), input)).ToLowerInvariant();
        return "t=" + t + ",v1=" + signature;
    }

    [Fact]
    public void SignatureRequiresExactBodyAndFreshTimestamp()
    {
        var now = new DateTimeOffset(2026,12,2,12,0,0,TimeSpan.Zero);
        var body = Encoding.UTF8.GetBytes("{\"type\":\"invoice.paid\"}");
        var header = Header(body,now);
        Assert.True(StripeBilling.VerifySignature(body,header,Secret,now));
        Assert.False(StripeBilling.VerifySignature(Encoding.UTF8.GetBytes("{}"),header,Secret,now));
        Assert.False(StripeBilling.VerifySignature(body,header,Secret,now.AddSeconds(301)));
        Assert.False(StripeBilling.VerifySignature(body,header,Secret,now.AddSeconds(-301)));
        Assert.False(StripeBilling.VerifySignature(body,header,"whsec_wrong_secret",now));
    }

    [Theory]
    [InlineData("price_123ABC", true)]
    [InlineData("price_", false)]
    [InlineData("price_abc/../x", false)]
    [InlineData("https://api.stripe.com", false)]
    public void ProviderIdsCannotChangeRequestPath(string id, bool valid)
        => Assert.Equal(valid, StripeBilling.SafeId(id,"price_"));
}
