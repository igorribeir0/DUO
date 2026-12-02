using Duo.Api.Helpers;

namespace Duo.Tests;

public sealed class BillCalendarTests
{
    [Fact]
    public void EndOfMonthDoesNotDrift()
    {
        var start = new DateOnly(2027, 1, 31);
        Assert.Equal(new DateOnly(2027, 2, 28), BillCalendar.OccurrenceDate(start, 1));
        Assert.Equal(new DateOnly(2027, 3, 31), BillCalendar.OccurrenceDate(start, 2));
        Assert.Equal(new DateOnly(2027, 4, 30), BillCalendar.OccurrenceDate(start, 3));
    }

    [Fact]
    public void LeapYearAndYearBoundary()
    {
        var start = new DateOnly(2027, 12, 31);
        Assert.Equal(new DateOnly(2028, 2, 29), BillCalendar.OccurrenceDate(start, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => BillCalendar.OccurrenceDate(start, 24));
    }

    [Fact]
    public void DueDateAndSettlementStatus()
    {
        var today = new DateOnly(2026, 12, 1);
        Assert.Equal("overdue", BillCalendar.Status(false, false, today.AddDays(-1), today));
        Assert.Equal("pending", BillCalendar.Status(false, false, today, today));
        Assert.Equal("settled", BillCalendar.Status(false, true, today.AddDays(-1), today));
        Assert.Equal("cancelled", BillCalendar.Status(true, false, today.AddDays(-1), today));
    }
}
