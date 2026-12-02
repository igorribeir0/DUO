namespace Duo.Api.Helpers;

public static class BudgetRules
{
    public static decimal Percent(decimal spent, decimal limit) =>
        limit > 0 ? Math.Round(spent / limit * 100m, 1) : 0m;
    public static string Status(decimal spent, decimal limit) =>
        spent >= limit ? "limit" : spent >= limit * 0.8m ? "warning" : "ok";
}