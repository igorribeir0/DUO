namespace Duo.Api.Helpers;

public static class CardCalendar
{
    public static decimal[] Split(decimal total, int count)
    {
        if (!FinanceCalendar.IsValidAmount(total) || count < 1 || count > 36 || total * 100m < count)
            throw new ArgumentException("Valor ou quantidade de parcelas invalida.");
        var cents = (long)(total * 100m);
        var each = cents / count;
        var remainder = cents % count;
        return Enumerable.Range(0, count).Select(i => (each + (i < remainder ? 1 : 0)) / 100m).ToArray();
    }

    public static DateOnly DueDate(DateOnly month, int day) =>
        new(month.Year, month.Month, Math.Min(day, DateTime.DaysInMonth(month.Year, month.Month)));
}
