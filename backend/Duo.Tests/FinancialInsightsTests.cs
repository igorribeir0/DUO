using Duo.Api.Helpers;

namespace Duo.Tests;

public sealed class FinancialInsightsTests
{
    [Fact]
    public void SixMonthWindowCrossesYearBoundary()
    {
        var months = FinancialInsights.Months(new DateOnly(2026, 2, 19));
        Assert.Equal(6, months.Count);
        Assert.Equal(new DateOnly(2025, 9, 1), months[0]);
        Assert.Equal(new DateOnly(2026, 2, 1), months[^1]);
    }

    [Fact]
    public void WindowClampsToCalendarMinimum()
    {
        var months = FinancialInsights.Months(new DateOnly(1900, 1, 1));
        Assert.Single(months);
        Assert.Equal(new DateOnly(1900, 1, 1), months[0]);
    }

    [Fact]
    public void SavingsRateDoesNotDivideByZero()
    {
        var month = new InsightMonth("2026-11", 0m, 100m, 1, false);
        Assert.Equal(-100m, month.Result);
        Assert.Null(month.SavingsRate);
    }

    [Fact]
    public void PartialMonthsDoNotEarnClosedMonthMilestones()
    {
        var months = new[] { new InsightMonth("2026-12", 2000m, 100m, 2, true) };
        Assert.Equal(new[] { "recorded" }, FinancialInsights.Achievements(months));
    }

    [Fact]
    public void EmptyPeriodDoesNotEarnAchievements()
    {
        var months = new[] { new InsightMonth("2026-10", 0, 0, 0, false) };
        Assert.Empty(FinancialInsights.Achievements(months));
    }

    [Fact]
    public void PositiveClosedMonthAndConsistencyAreRecognized()
    {
        var months = new[] {
            new InsightMonth("2026-09", 2000m, 900m, 2, false),
            new InsightMonth("2026-10", 100m, 100m, 2, false),
            new InsightMonth("2026-11", 0m, 200m, 1, false)
        };
        Assert.Equal(new[] { "recorded", "threeMonths", "positiveMonth", "thousandResult" },
            FinancialInsights.Achievements(months));
        Assert.Equal(55m, months[0].SavingsRate);
    }
}
