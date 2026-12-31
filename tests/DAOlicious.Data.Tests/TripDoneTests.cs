namespace DAOlicious.Data.Tests;

/// <summary>When a trip is over (docs/features/pantry.md point 3).</summary>
public sealed class TripDoneTests
{
    private static readonly DateOnly Today = new(2026, 12, 1);
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private static ShoppingEntry Ticked(string name, int minutesAgo) => Open(name) with { Done = true, DoneAt = Now.AddMinutes(-minutesAgo) };

    private static ShoppingEntry Open(string name) => new(name, name, null, null, null, [], false, null, null, false);

    [Theory]
    [InlineData(14, false)]
    [InlineData(15, true)]
    public void Everything_ticked_goes_home_after_a_short_while(int minutes, bool due) =>
        Assert.Equal(due ? 2 : 0, TripDone.Due([Ticked("Milch", 60), Ticked("Brot", minutes)], Now, Today).Count);

    [Theory]
    [InlineData(89, false)]
    [InlineData(90, true)]
    public void With_open_lines_it_waits_longer_and_leaves_them(int minutes, bool due) =>
        Assert.Equal(due ? ["Milch"] : [], TripDone.Due([Ticked("Milch", minutes), Open("Brot")], Now, Today).Select(e => e.Name));

    [Fact]
    public void A_line_to_buy_fresh_later_does_not_keep_the_trip_open() =>
        _ = Assert.Single(TripDone.Due([Ticked("Milch", 20), Open("Lachs") with { FreshOn = Today.AddDays(2) }], Now, Today));

    [Fact]
    public void Lines_ticked_before_an_undo_or_without_a_time_stay()
    {
        Assert.Empty(TripDone.Due([Ticked("Milch", 60)], Now, Today, settled: Now.AddMinutes(-30)));
        Assert.Empty(TripDone.Due([Open("Milch") with { Done = true }], Now, Today));
        Assert.Equal(["Brot"], TripDone.Due([Ticked("Milch", 60), Ticked("Brot", 20)], Now, Today, settled: Now.AddMinutes(-30)).Select(e => e.Name));
    }
}
