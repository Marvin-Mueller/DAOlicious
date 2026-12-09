using DAOlicious.Data;

namespace DAOlicious.Data.Tests;

/// <summary>One section per market of the trip (48b, docs/features/multi-market-trip.md point 4).</summary>
public sealed class ShoppingSectionsTests
{
    private static ShoppingLine Line(string name, string department, string? market = null, bool done = false) =>
        new(name, name, "", [], [], false, [], done, null, department, MarketId: market);

    private static IReadOnlyList<string>? DefaultOrder(string? market) => null;

    [Fact]
    public void One_market_or_none_keeps_one_section_as_before()
    {
        ShoppingLine[] lines = [Line("Milch", "dairy"), Line("Brot", "bakery", "node/1")];

        var none = ShoppingSections.Build(lines, [], DefaultOrder);
        var one = ShoppingSections.Build(lines, ["node/1"], DefaultOrder);

        _ = Assert.Single(none);
        var section = Assert.Single(one);
        Assert.Equal("node/1", section.MarketId);
        Assert.True(section.OnTrip);
        Assert.Equal(["Brot", "Milch"], section.Lines.Select(l => l.Name));
    }

    [Fact]
    public void Two_markets_come_in_trip_order_and_anywhere_lines_join_the_current_one()
    {
        ShoppingLine[] lines = [Line("Reisnudeln", "pantry", "node/2"), Line("Milch", "dairy"), Line("Brot", "bakery", "node/1")];

        var sections = ShoppingSections.Build(lines, ["node/1", "node/2"], DefaultOrder);

        Assert.Equal(["node/1", "node/2"], sections.Select(s => s.MarketId));
        Assert.Equal(["Brot", "Milch"], sections[0].Lines.Select(l => l.Name));
        Assert.Equal(["Reisnudeln"], sections[1].Lines.Select(l => l.Name));
    }

    [Fact]
    public void Anywhere_lines_move_on_when_another_market_becomes_current()
    {
        ShoppingLine[] lines = [Line("Reisnudeln", "pantry", "node/2"), Line("Milch", "dairy"), Line("Brot", "bakery", "node/1")];

        var sections = ShoppingSections.Build(lines, ["node/2", "node/1"], DefaultOrder);

        Assert.Equal(["Milch", "Reisnudeln"], sections[0].Lines.Select(l => l.Name));
        Assert.Equal(["Brot"], sections[1].Lines.Select(l => l.Name));
    }

    [Fact]
    public void Each_section_follows_its_own_walking_order_and_ticked_lines_go_last()
    {
        ShoppingLine[] lines =
        [
            Line("Brot", "bakery", "node/2"), Line("Milch", "dairy", "node/2", done: true), Line("Äpfel", "produce", "node/2"),
            Line("Käse", "dairy", "node/1"),
        ];
        static IReadOnlyList<string>? Order(string? market)
        {
            return market == "node/2" ? ["bakery", "dairy", "produce"] : null;
        }

        var second = ShoppingSections.Build(lines, ["node/1", "node/2"], Order)[1];

        Assert.Equal(["Brot", "Äpfel", "Milch"], second.Lines.Select(l => l.Name));
        Assert.Equal(["bakery", "dairy", "produce"], second.Groups.Select(g => g.Department));
        Assert.Equal(2, second.Open);
    }

    [Fact]
    public void Markets_not_on_the_trip_come_last_and_empty_stops_are_left_out()
    {
        ShoppingLine[] lines = [Line("Hafermilch", "dairy", "node/9"), Line("Brot", "bakery")];

        var sections = ShoppingSections.Build(lines, ["node/1", "node/2"], DefaultOrder);

        Assert.Equal(["node/1", "node/9"], sections.Select(s => s.MarketId));
        Assert.False(sections[1].OnTrip);
    }

    [Fact]
    public void Without_a_trip_anywhere_lines_come_first_then_each_market()
    {
        ShoppingLine[] lines = [Line("Hafermilch", "dairy", "node/9"), Line("Reis", "pantry", "node/8"), Line("Brot", "bakery")];

        var sections = ShoppingSections.Build(lines, [], DefaultOrder);

        Assert.Equal([null, "node/9", "node/8"], sections.Select(s => s.MarketId));
        Assert.All(sections, s => Assert.False(s.OnTrip));
    }

    [Fact]
    public void Merge_keeps_the_market_of_the_line()
    {
        ShoppingEntry[] entries =
        [
            new("1", "Reisnudeln", 200, "g", null, [], false, "r1", "Pad Thai", false, MarketId: "node/2"),
            new("2", "reisnudeln", 100, "g", null, [], false, "r2", "Suppe", false),
        ];

        var line = Assert.Single(ShoppingList.Merge(entries));

        Assert.Equal("node/2", line.MarketId);
    }

    [Fact]
    public void A_market_that_is_no_longer_known_counts_as_anywhere()
    {
        ShoppingLine[] lines = [Line("Reisnudeln", "pantry", "node/9"), Line("Brot", "bakery", "node/1")];

        var sections = ShoppingSections.Build(lines, ["node/1"], DefaultOrder, new HashSet<string>(StringComparer.Ordinal) { "node/1" });

        var only = Assert.Single(sections);
        Assert.Equal(["Brot", "Reisnudeln"], only.Lines.Select(l => l.Name));
    }
}
