using DAOlicious.Data;

namespace DAOlicious.Data.Tests;

/// <summary>Learning a store's walking order from ticks (ADR 0079).</summary>
public sealed class WalkLearningTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 5, 9, 0, 0, TimeSpan.Zero);

    /// <summary>One trip: items with the minutes after the start at which they were ticked.</summary>
    private static IEnumerable<WalkTick> Trip(int day, params (string Item, string Department, double Minute)[] ticks) =>
        ticks.Select(t => new WalkTick("node/1", t.Item, t.Department, Start.AddDays(day).AddMinutes(t.Minute)));

    [Fact]
    public void Nothing_ticked_learns_nothing()
    {
        Assert.Same(LearnedWalk.None, WalkLearning.Learn([]));
    }

    [Fact]
    public void A_few_quick_ticks_at_home_are_no_trip()
    {
        // Three lines ticked within a minute (already at home) and two lines in a store.
        var learned = WalkLearning.Learn([
            .. Trip(0, ("MILCH", "dairy", 0), ("BROT", "bakery", 0.3), ("ÄPFEL", "produce", 0.6)),
            .. Trip(1, ("MILCH", "dairy", 0), ("BROT", "bakery", 9)),
        ]);

        Assert.Equal(0, learned.Trips);
        Assert.Empty(learned.Items);
    }

    [Fact]
    public void A_long_pause_starts_a_new_trip()
    {
        var trips = WalkLearning.Trips([
            .. Trip(0, ("A", "produce", 0), ("B", "pantry", 3), ("C", "dairy", 6)),
            .. Trip(0, ("D", "produce", 40), ("E", "pantry", 43), ("F", "dairy", 46)),
        ]);

        Assert.Equal(2, trips.Count);
        Assert.Equal(["A", "B", "C"], trips[0].Select(t => t.Item));
    }

    [Fact]
    public void One_trip_orders_the_items_but_not_the_departments_yet()
    {
        var learned = WalkLearning.Learn(Trip(0, ("MILCH", "dairy", 0), ("BROT", "bakery", 5), ("ÄPFEL", "produce", 10)));

        Assert.Equal(1, learned.Trips);
        Assert.Null(learned.Departments);
        Assert.True(learned.Items["MILCH"] < learned.Items["BROT"]);
        Assert.True(learned.Items["BROT"] < learned.Items["ÄPFEL"]);
        Assert.Equal(0, learned.Items["MILCH"]);
        Assert.Equal(1, learned.Items["ÄPFEL"]);
    }

    [Fact]
    public void Two_trips_order_the_departments_and_keep_the_unseen_ones_in_place()
    {
        // This store starts with the dairy, ends with fruit.
        var learned = WalkLearning.Learn([
            .. Trip(0, ("MILCH", "dairy", 0), ("BROT", "bakery", 5), ("ÄPFEL", "produce", 10)),
            .. Trip(7, ("JOGHURT", "dairy", 0), ("ZOPF", "bakery", 4), ("BIRNEN", "produce", 12)),
        ]);

        Assert.Equal(2, learned.Trips);
        Assert.NotNull(learned.Departments);
        Assert.Equal(["dairy", "bakery", "produce"], learned.Departments.Where(d => d is "dairy" or "bakery" or "produce"));
        Assert.Equal(ShoppingDepartments.Order.Count, learned.Departments.Count);
        Assert.Equal(ShoppingDepartments.Other, learned.Departments[^1]);
        // Never walked here: the shelf goods follow the bakery as in the default order.
        Assert.True(learned.Departments.ToList().IndexOf("pantry") > learned.Departments.ToList().IndexOf("bakery"));
    }

    [Fact]
    public void Timing_counts_so_a_long_stop_does_not_push_everything_to_the_end()
    {
        // Ticked one after another, but C and D seconds apart after a long wait at the counter.
        var learned = WalkLearning.Learn(Trip(0, ("A", "produce", 0), ("B", "meat-fish", 1), ("C", "pantry", 20), ("D", "pantry", 20.2)));

        Assert.True(learned.Items["C"] - learned.Items["B"] > 0.4);
        Assert.True(learned.Items["D"] - learned.Items["C"] < 0.2);
    }

    [Fact]
    public void Newer_trips_weigh_more()
    {
        // The store moved the bread: before at the start, now at the end.
        var learned = WalkLearning.Learn([
            .. Trip(0, ("BROT", "bakery", 0), ("REIS", "pantry", 5), ("MILCH", "dairy", 10)),
            .. Trip(7, ("REIS", "pantry", 0), ("MILCH", "dairy", 5), ("BROT", "bakery", 10)),
        ]);

        Assert.True(learned.Items["BROT"] > 0.5);
    }

    [Fact]
    public void Only_the_latest_trips_count()
    {
        List<WalkTick> ticks = [];
        for (var day = 0; day < WalkLearning.MaxTrips + 3; day++)
        {
            ticks.AddRange(Trip(day, ("A", "produce", 0), ("B", "pantry", 3), ("C", "dairy", 6)));
        }

        Assert.Equal(WalkLearning.MaxTrips, WalkLearning.Learn(ticks).Trips);
    }

    [Fact]
    public void An_item_ticked_twice_in_a_trip_counts_where_it_was_first_ticked()
    {
        var learned = WalkLearning.Learn(Trip(0, ("A", "produce", 0), ("B", "pantry", 3), ("C", "dairy", 6), ("A", "produce", 7)));

        Assert.Equal(0, learned.Items["A"]);
    }

    [Fact]
    public void Lines_follow_the_learnt_positions_inside_their_department()
    {
        var learned = WalkLearning.Learn(Trip(0, ("REIS", "pantry", 0), ("ESSIG", "pantry", 4), ("MEHL", "pantry", 8)));
        ShoppingLine[] lines = [Line("Mehl", "pantry"), Line("Salz", "pantry"), Line("Essig", "pantry"), Line("Reis", "pantry"), Line("Äpfel", "produce")];

        var ordered = ShoppingList.InWalkingOrder(lines, null, WalkLearning.Sort(learned, new Dictionary<string, string>()));

        // Departments first, then the walk; Salz was never ticked here and comes last in its department.
        Assert.Equal(["Äpfel", "Reis", "Essig", "Mehl", "Salz"], ordered.Select(l => l.Name));
    }

    [Fact]
    public void An_aisle_written_down_places_an_item_with_the_others_in_that_aisle()
    {
        var learned = WalkLearning.Learn(Trip(0, ("REIS", "pantry", 0), ("ESSIG", "pantry", 4), ("MEHL", "pantry", 8)));
        var aisles = new Dictionary<string, string>(StringComparer.Ordinal) { ["REIS"] = "3", ["SALZ"] = "3", ["ZUCKER"] = "7" };
        ShoppingLine[] lines = [Line("Zucker", "pantry"), Line("Mehl", "pantry"), Line("Salz", "pantry"), Line("Essig", "pantry"), Line("Reis", "pantry")];

        var ordered = ShoppingList.InWalkingOrder(lines, null, WalkLearning.Sort(learned, aisles));

        // Salz sits with Reis in aisle 3 (a tie keeps the list's order); Zucker's aisle was never walked: last.
        Assert.Equal(["Salz", "Reis", "Essig", "Mehl", "Zucker"], ordered.Select(l => l.Name));
    }

    [Theory]
    [InlineData("4", 4)]
    [InlineData("Gang 12b", 12)]
    [InlineData("Kühlregal", int.MaxValue)]
    [InlineData("", int.MaxValue)]
    public void Aisle_numbers_are_read_from_the_text(string aisle, int number)
    {
        Assert.Equal(number, WalkLearning.AisleNumber(aisle));
    }

    [Fact]
    public void Sections_order_each_market_by_its_own_walk()
    {
        var learned = WalkLearning.Learn(Trip(0, ("REIS", "pantry", 0), ("ESSIG", "pantry", 4), ("MEHL", "pantry", 8)));
        ShoppingLine[] lines = [Line("Mehl", "pantry"), Line("Essig", "pantry"), Line("Reis", "pantry")];

        var sections = ShoppingSections.Build(lines, ["node/1"], _ => null,
            within: m => m == "node/1" ? WalkLearning.Sort(learned, new Dictionary<string, string>()) : WalkSort.None);

        Assert.Equal(["Reis", "Essig", "Mehl"], Assert.Single(sections).Lines.Select(l => l.Name));
    }

    private static ShoppingLine Line(string name, string department) =>
        new(ShoppingList.KeyOf(name), name, "", [], [], false, [], false, Department: department);
}
