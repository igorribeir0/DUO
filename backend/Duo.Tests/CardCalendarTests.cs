using Duo.Api.Helpers;

namespace Duo.Tests;

public class CardCalendarTests
{
    [Fact]
    public void InstallmentsPreserveEveryCent()
    {
        var amounts = CardCalendar.Split(100m, 3);
        Assert.Equal(new[] { 33.34m, 33.33m, 33.33m }, amounts);
        Assert.Equal(100m, amounts.Sum());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(37)]
    public void InvalidInstallmentCountFails(int count) =>
        Assert.Throws<ArgumentException>(() => CardCalendar.Split(100m, count));

    [Fact]
    public void RejectZeroCentInstallments() =>
        Assert.Throws<ArgumentException>(() => CardCalendar.Split(0.01m, 2));

    [Fact]
    public void DueDatesRespectShortMonths() =>
        Assert.Equal(new DateOnly(2028, 2, 29), CardCalendar.DueDate(new DateOnly(2028, 2, 1), 31));
}
