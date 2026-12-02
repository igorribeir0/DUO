using Duo.Api.Services;

namespace Duo.Tests;

public sealed class AdminAccessGateTests
{
    [Theory]
    [InlineData("https://duo.cloudflareaccess.com", true)]
    [InlineData("http://duo.cloudflareaccess.com", false)]
    [InlineData("https://duo.cloudflareaccess.com.evil.test", false)]
    [InlineData("https://duo.cloudflareaccess.com/path", false)]
    [InlineData("https://duo.cloudflareaccess.com:1234", false)]
    [InlineData("https://example.com@duo.cloudflareaccess.com", false)]
    [InlineData("https://cloudflareaccess.com", false)]
    [InlineData("https://duo.cloudflareaccess.com?x=1", false)]
    public void OnlyCanonicalHttpsTeamIssuer(string issuer, bool valid)
        => Assert.Equal(valid, AdminAccessGate.ValidIssuer(issuer));
}
