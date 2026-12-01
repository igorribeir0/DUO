using Duo.Api.Helpers;
using Duo.Api.Services;

namespace Duo.Tests;

public class AccountSecurityTests
{
    [Fact]
    public void PasswordStampChangeInvalidatesPreviousSession()
    {
        var version = AccountSession.Version("first-stamp");
        Assert.True(AccountSession.Matches("first-stamp", version));
        Assert.False(AccountSession.Matches("new-stamp", version));
        Assert.False(AccountSession.Matches(null, version));
        Assert.False(AccountSession.Matches("first-stamp", "invalid"));
        Assert.DoesNotContain("first-stamp", version);
    }

    [Fact]
    public void MailThrottlePreventsRepeatedMessagesToSameAccount()
    {
        var throttle = new AccountMailThrottle();
        var id = Guid.NewGuid();
        Assert.True(throttle.TryAcquire(id));
        Assert.False(throttle.TryAcquire(id));
        Assert.True(throttle.TryAcquire(Guid.NewGuid()));
    }

    [Fact]
    public void MailThrottleHasGlobalLimit()
    {
        var throttle = new AccountMailThrottle();
        for (int i = 0; i < 20; i++) Assert.True(throttle.TryAcquire(Guid.NewGuid()));
        Assert.False(throttle.TryAcquire(Guid.NewGuid()));
    }

    [Fact]
    public void MalformedEmailTokensAreRejected()
    {
        Assert.False(AccountEmail.TryDecode("", out _));
        Assert.False(AccountEmail.TryDecode("!!!", out _));
        Assert.False(AccountEmail.TryDecode(new string('a', 4097), out _));
        Assert.True(AccountEmail.TryDecode("YWJj", out var decoded));
        Assert.Equal("abc", decoded);
    }
}
