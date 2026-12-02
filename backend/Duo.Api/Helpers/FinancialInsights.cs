namespace Duo.Api.Helpers;

public sealed record InsightMonth(string Month, decimal Income, decimal Expenses, int EntryCount, bool IsPartial)
{
    public decimal Result => Income - Expenses;
    public decimal? SavingsRate => Income > 0 ? Math.Round(Result / Income * 100m, 2) : null;
}

public static class FinancialInsights
{
    public static IReadOnlyList<DateOnly> Months(DateOnly selected)
    {
        var first = new DateOnly(selected.Year, selected.Month, 1);
        return Enumerable.Range(0, 6).Select(i => first.AddMonths(i - 5))
            .Where(x => x.Year >= 1900).ToArray();
    }

    public static IReadOnlyList<string> Achievements(IReadOnlyList<InsightMonth> months)
    {
        var achievements = new List<string>();
        var recorded = months.Count(m => m.EntryCount > 0);
        if (recorded > 0) achievements.Add("recorded");
        if (recorded >= 3) achievements.Add("threeMonths");
        if (months.Any(m => !m.IsPartial && m.Income > 0 && m.Result > 0))
            achievements.Add("positiveMonth");
        if (months.Any(m => !m.IsPartial && m.Income > 0 && m.Result >= 1000m))
            achievements.Add("thousandResult");
        return achievements;
    }
}
