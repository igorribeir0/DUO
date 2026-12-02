using System.Text;
using Duo.Api.Services;

namespace Duo.Tests;

public sealed class OwnerAdminTests
{
    [Theory]
    [InlineData(1L, "287082")]
    [InlineData(37037036L, "081804")]
    public void TotpMatchesRfc6238Sha1VectorTruncatedToSixDigits(long step, string expected)
    {
        var secret = Encoding.ASCII.GetBytes("12345678901234567890");
        Assert.Equal(expected, OwnerAdmin.Totp(secret, step));
    }

    [Fact]
    public void Base32DecodesStandardVector()
    {
        Assert.Equal(Encoding.ASCII.GetBytes("12345678901234567890"),
            OwnerAdmin.DecodeBase32("GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-secret!")]
    public void InvalidSecretIsRejected(string value) => Assert.Null(OwnerAdmin.DecodeBase32(value));
}
