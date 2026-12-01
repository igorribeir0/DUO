using Duo.Api.Helpers;

namespace Duo.Tests;

public sealed class GoalAccessTests
{
    [Theory]
    [InlineData(1000, 400, 200, 600, false, true)]
    [InlineData(1000, 400, 200, 601, false, false)]
    [InlineData(1000, 400, 200, 200, true, true)]
    [InlineData(1000, 400, 200, 201, true, false)]
    [InlineData(1000, 1000, 500, 1, false, false)]
    [InlineData(1000, 1000, 500, 1, true, true)]
    [InlineData(1000, 0, 0, 0, false, false)]
    [InlineData(1000, 0, 0, -1, true, false)]
    public void ContributionBounds(int target, int total, int own, int amount, bool withdrawal, bool expected)
        => Assert.Equal(expected, GoalAccess.ValidContribution(target, total, own, amount, withdrawal));

    [Fact]
    public void RejectsSubCentAndInconsistentHistory()
    {
        Assert.False(GoalAccess.ValidContribution(100, 0, 0, 0.001m, false));
        Assert.False(GoalAccess.ValidContribution(100, 10, 20, 1, true));
    }
}
