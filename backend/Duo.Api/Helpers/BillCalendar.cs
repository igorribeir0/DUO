namespace Duo.Api.Helpers;

public static class BillCalendar
{
    public static DateOnly OccurrenceDate(DateOnly first, int offset)
    {
        if (offset < 0 || offset > 23) throw new ArgumentOutOfRangeException(nameof(offset));
        // Preserve the original day; Feb 28 does not shift March 31 to March 28.
        var month = new DateOnly(first.Year, first.Month, 1).AddMonths(offset);
        return new DateOnly(month.Year, month.Month,
            Math.Min(first.Day, DateTime.DaysInMonth(month.Year, month.Month)));
    }

    public static string Status(bool cancelled, bool settled, DateOnly due, DateOnly today)
        => cancelled ? "cancelled" : settled ? "settled" : due < today ? "overdue" : "pending";
}
