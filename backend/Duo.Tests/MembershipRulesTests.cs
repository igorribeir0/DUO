using Duo.Api.Helpers;

namespace Duo.Tests;

public class MembershipRulesTests
{
    [Theory]
    [InlineData(1990, 2990, true)]
    [InlineData(1990, 3980, false)]
    [InlineData(1990, 1990, false)]
    [InlineData(0, 100, false)]
    [InlineData(-1, 100, false)]
    [InlineData(int.MaxValue, int.MaxValue, false)]
    public void PricesRequireTwoSeatsWithRealDiscount(int individual, int couple, bool valid)
        => Assert.Equal(valid, MembershipRules.ValidPrices(individual, couple));

    [Fact]
    public void DiscountIsExactInCents()
        => Assert.Equal(990, MembershipRules.SavingsCents(1990, 2990));

    [Fact]
    public void CourtesyExpiryAndRevocationAreExclusive()
    {
        var now = new DateTimeOffset(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);
        Assert.True(MembershipRules.IsActive(now, null, null, now));
        Assert.True(MembershipRules.IsActive(now.AddDays(-1), now.AddSeconds(1), null, now));
        Assert.False(MembershipRules.IsActive(now.AddDays(-1), now, null, now));
        Assert.False(MembershipRules.IsActive(now.AddDays(-1), null, now, now));
        Assert.False(MembershipRules.IsActive(now.AddSeconds(1), null, null, now));
    }
}
