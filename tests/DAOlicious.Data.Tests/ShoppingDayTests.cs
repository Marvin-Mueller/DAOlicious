using DAOlicious.Data;

namespace DAOlicious.Data.Tests;

public sealed class ShoppingDayTests
{
    /// <summary>A Friday.</summary>
    private static readonly DateOnly Today = new(2026, 12, 25);

    [Fact]
    public void Usual_IsTheWeekdayOfThreeBigTrips()
    {
        Assert.Equal(DayOfWeek.Saturday, ShoppingDay.Usual([.. Trip(-6), .. Trip(-13), .. Trip(-20)], Today));
    }

    [Fact]
    public void Usual_SmallTripsOldTripsAndToday_DoNotCount()
    {
        Assert.Null(ShoppingDay.Usual([.. Trip(-6), .. Trip(-13)], Today));
        Assert.Null(ShoppingDay.Usual([.. Trip(-6), .. Trip(-13), .. Trip(-20, lines: ShoppingDay.MinLines - 1)], Today));
        Assert.Null(ShoppingDay.Usual([.. Trip(-6), .. Trip(-13), .. Trip(-48)], Today));
        Assert.Null(ShoppingDay.Usual([.. Trip(0), .. Trip(-7), .. Trip(-14)], Today));
    }

    [Fact]
    public void Usual_TheMoreFrequentDayWins_ThenTheLatest()
    {
        DateOnly[] fridays = [.. Trip(-7), .. Trip(-14), .. Trip(-21)];

        Assert.Equal(DayOfWeek.Saturday, ShoppingDay.Usual([.. fridays, .. Trip(-6), .. Trip(-13), .. Trip(-20)], Today));
        Assert.Equal(DayOfWeek.Friday, ShoppingDay.Usual([.. fridays, .. Trip(-28), .. Trip(-6), .. Trip(-13), .. Trip(-20)], Today));
    }

    [Theory]
    [InlineData(DayOfWeek.Saturday, "2026-12-24", null)]
    [InlineData(DayOfWeek.Saturday, "2026-12-25", "2026-12-28")]
    [InlineData(DayOfWeek.Saturday, "2026-12-26", "2026-12-28")]
    [InlineData(DayOfWeek.Saturday, "2026-12-27", null)]
    [InlineData(DayOfWeek.Wednesday, "2026-12-22", "2026-12-21")]
    [InlineData(DayOfWeek.Monday, "2026-12-27", "2026-12-28")]
    [InlineData(null, "2026-12-25", null)]
    public void WeekToPlan_OnlyTheDayBeforeAndTheDayItself(DayOfWeek? usual, string today, string? week)
    {
        Assert.Equal(week is null ? null : Day(week), ShoppingDay.WeekToPlan(usual, Day(today)));
    }

    private static DateOnly Day(string iso) => DateOnly.ParseExact(iso, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private static IEnumerable<DateOnly> Trip(int daysAgo, int lines = ShoppingDay.MinLines) => Enumerable.Repeat(Today.AddDays(daysAgo), lines);
}
