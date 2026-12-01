using System.Globalization;

namespace Duo.Api.Helpers;

public static class FinanceCalendar
{
    private static readonly TimeZoneInfo TimeZone =
        GetTimeZone();

    private static TimeZoneInfo GetTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(
                "America/Sao_Paulo");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById(
                "E. South America Standard Time");
        }
    }

    public static DateOnly Today =>
        DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTimeFromUtc(
                DateTime.UtcNow,
                TimeZone));

    public static DateOnly FromUtc(DateTime date) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(date, TimeZone));

    public static DateTime ToUtc(DateOnly date)
    {
        var local = date.ToDateTime(TimeOnly.MinValue);

        while (TimeZone.IsInvalidTime(local))
        {
            local = local.AddMinutes(1);
        }

        return TimeZoneInfo.ConvertTimeToUtc(
            local,
            TimeZone);
    }

    public static bool TryGetMonth(
        string? month,
        out DateTime start,
        out DateTime end,
        out string reference)
    {
        start = default;
        end = default;
        reference = string.Empty;

        DateOnly date;

        if (string.IsNullOrWhiteSpace(month))
        {
            date = Today;
        }
        else if (!DateOnly.TryParseExact(
            month + "-01",
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out date))
        {
            return false;
        }

        if (date.Year < 1900 || date.Year > 2100)
            return false;

        var firstDay = new DateOnly(
            date.Year,
            date.Month,
            1);

        start = ToUtc(firstDay);
        end = ToUtc(firstDay.AddMonths(1));

        reference = firstDay.ToString(
            "yyyy-MM",
            CultureInfo.InvariantCulture);

        return true;
    }

    public static bool IsValidAmount(decimal amount)
    {
        return amount > 0
            && amount <= 999999999.99m
            && decimal.Round(amount, 2) == amount;
    }
}
