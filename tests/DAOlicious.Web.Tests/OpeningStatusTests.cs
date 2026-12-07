using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>"Open now" from the intervals the ingest stored (pure comparison of times).</summary>
public sealed class OpeningStatusTests
{
    /// <summary>2026-12-07 is a Monday.</summary>
    private static readonly DateTime Monday = new(2026, 12, 7);

    private static readonly MarketHours[] MoSa8To20 =
        [.. Enumerable.Range(0, 6).Select(d => new MarketHours(d, "08:00", "20:00"))];

    private static OpeningStatus At(IReadOnlyList<MarketHours> hours, DateTime now, bool complete = true) =>
        OpeningStatus.Of(hours, complete, now);

    [Fact]
    public void Open_SaysUntilWhen()
    {
        var s = At(MoSa8To20, Monday.AddHours(10));
        Assert.Equal(OpeningState.OpenUntil, s.State);
        Assert.Equal(Monday.AddHours(20), s.At);
    }

    [Fact]
    public void LastHalfHour_IsClosingSoon_WithMinutesLeft()
    {
        var s = At(MoSa8To20, Monday.AddHours(19).AddMinutes(40));
        Assert.Equal(OpeningState.ClosingSoon, s.State);
        Assert.Equal(20, s.MinutesLeft);
    }

    [Fact]
    public void BeforeOpening_OpensToday()
    {
        var s = At(MoSa8To20, Monday.AddHours(6));
        Assert.Equal(OpeningState.Opens, s.State);
        Assert.Equal(0, s.DaysAhead);
        Assert.Equal(Monday.AddHours(8), s.At);
    }

    [Fact]
    public void AfterClosing_OpensTomorrow()
    {
        var s = At(MoSa8To20, Monday.AddHours(20));
        Assert.Equal(OpeningState.Opens, s.State);
        Assert.Equal(1, s.DaysAhead);
    }

    [Fact]
    public void SundayClosed_SaturdayEvening_OpensMonday()
    {
        var s = At(MoSa8To20, Monday.AddDays(5).AddHours(21));
        Assert.Equal(OpeningState.Opens, s.State);
        Assert.Equal(2, s.DaysAhead);
        Assert.Equal(DayOfWeek.Monday, s.At.DayOfWeek);
    }

    [Fact]
    public void Overnight_FromYesterday_IsStillOpen()
    {
        MarketHours[] nights = [.. Enumerable.Range(0, 7).Select(d => new MarketHours(d, "22:00", "02:00"))];
        var s = At(nights, Monday.AddHours(1).AddMinutes(45));
        Assert.Equal(OpeningState.ClosingSoon, s.State);
        Assert.Equal(Monday.AddHours(2), s.At);

        Assert.Equal(OpeningState.OpenUntil, At(nights, Monday.AddHours(23)).State);
        Assert.Equal(Monday.AddDays(1).AddHours(2), At(nights, Monday.AddHours(23)).At);
    }

    [Fact]
    public void WholeWeek_IsAlwaysOpen()
    {
        MarketHours[] always = [.. Enumerable.Range(0, 7).Select(d => new MarketHours(d, "00:00", "24:00"))];
        Assert.Equal(OpeningState.AlwaysOpen, At(always, Monday.AddHours(3)).State);
    }

    [Fact]
    public void ClosedAllWeek_IsClosed()
    {
        Assert.Equal(OpeningState.Closed, At([], Monday).State);
    }

    [Fact]
    public void Incomplete_Missing_Or_Unreadable_IsUnknown()
    {
        Assert.Equal(OpeningState.Unknown, At(MoSa8To20, Monday, complete: false).State);
        Assert.Equal(OpeningState.Unknown, OpeningStatus.Of(null, true, Monday).State);
        Assert.Equal(OpeningState.Unknown, At([new MarketHours(0, "8 Uhr", "20:00")], Monday).State);
    }

    [Fact]
    public void OpenForDays_SaysItDoesNotCloseTonight()
    {
        MarketHours[] moSa = [.. Enumerable.Range(0, 6).Select(d => new MarketHours(d, "00:00", "24:00"))];
        var s = At(moSa, Monday.AddHours(10));
        Assert.Equal(OpeningState.OpenUntil, s.State);
        Assert.False(s.ClosesWithinADay);
        Assert.Equal(Monday.AddDays(6), s.At);

        Assert.True(At(MoSa8To20, Monday.AddHours(10)).ClosesWithinADay);
    }

    [Fact]
    public void OnlyOnMondays_AfterClosing_OpensNextWeek()
    {
        var s = At([new MarketHours(0, "08:00", "12:00")], Monday.AddHours(13));
        Assert.Equal(OpeningState.Opens, s.State);
        Assert.Equal(7, s.DaysAhead);
    }
}
