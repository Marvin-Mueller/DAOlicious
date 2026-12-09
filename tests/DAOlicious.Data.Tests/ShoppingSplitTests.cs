namespace DAOlicious.Data.Tests;

/// <summary>Splitting a trip between people by departments (wish 42b) or by market (42c), docs/features/shopping-together.md.</summary>
public sealed class ShoppingSplitTests
{
    private static string Show(IReadOnlyList<ShoppingPart> parts) =>
        string.Join(" | ", parts.Select(p => $"{p.PersonId}: {string.Join(",", p.Departments)}"));

    [Fact]
    public void Two_people_get_contiguous_balanced_stretches()
    {
        var parts = ShoppingSplit.Suggest(["tom", "ana"], [("produce", 4), ("bakery", 1), ("dairy", 3), ("pantry", 2)]);

        // 5 and 5: the store is cut once, in walking order.
        Assert.Equal("tom: produce,bakery | ana: dairy,pantry", Show(parts));
    }

    [Fact]
    public void The_largest_part_is_as_small_as_possible()
    {
        var parts = ShoppingSplit.Suggest(["a", "b", "c"], [("produce", 7), ("bakery", 2), ("meat-fish", 5), ("dairy", 3), ("frozen", 4)]);

        // Best largest part is 7: produce | bakery+meat-fish | dairy+frozen.
        Assert.Equal("a: produce | b: bakery,meat-fish | c: dairy,frozen", Show(parts));
    }

    [Fact]
    public void A_tie_goes_to_the_earlier_person()
    {
        var parts = ShoppingSplit.Suggest(["tom", "ana"], [("produce", 2), ("bakery", 1), ("dairy", 2)]);

        // Largest part 3 either way (2+1 | 2 or 2 | 1+2): the earlier person takes bakery.
        Assert.Equal("tom: produce,bakery | ana: dairy", Show(parts));
    }

    [Fact]
    public void More_people_than_departments_leaves_the_last_ones_empty()
    {
        var parts = ShoppingSplit.Suggest(["a", "b", "c"], [("produce", 3), ("dairy", 1)]);

        Assert.Equal("a: produce | b: dairy | c: ", Show(parts));
    }

    [Fact]
    public void One_person_takes_everything()
    {
        var parts = ShoppingSplit.Suggest(["tom"], [("produce", 3), ("dairy", 1), ("other", 2)]);

        Assert.Equal("tom: produce,dairy,other", Show(parts));
    }

    [Fact]
    public void Same_input_gives_the_same_split()
    {
        (string, int)[] open = [("produce", 3), ("bakery", 3), ("dairy", 3), ("frozen", 3)];

        Assert.Equal(Show(ShoppingSplit.Suggest(["a", "b"], open)), Show(ShoppingSplit.Suggest(["a", "b"], open)));
    }

    [Fact]
    public void Blank_and_double_people_count_once_and_no_people_gives_no_parts()
    {
        Assert.Empty(ShoppingSplit.Suggest([], [("produce", 1)]));
        Assert.Equal("tom: produce", Show(ShoppingSplit.Suggest(["tom", " ", "tom"], [("produce", 1)])));
    }

    [Fact]
    public void No_open_departments_gives_everyone_an_empty_part()
    {
        Assert.Equal("tom:  | ana: ", Show(ShoppingSplit.Suggest(["tom", "ana"], [])));
    }

    [Fact]
    public void A_tap_moves_the_department_to_the_next_person_in_walking_order()
    {
        IReadOnlyList<ShoppingPart> parts = [new("tom", ["produce", "bakery"]), new("ana", ["dairy", "pantry"])];

        var moved = ShoppingSplit.Move(parts, "bakery");

        Assert.Equal("tom: produce | ana: bakery,dairy,pantry", Show(moved));
        Assert.Equal("ana", ShoppingSplit.OwnerOf(moved, "bakery"));
    }

    [Fact]
    public void The_last_persons_department_moves_on_to_the_first()
    {
        IReadOnlyList<ShoppingPart> parts = [new("tom", ["dairy"]), new("ana", ["produce", "pantry"])];

        Assert.Equal("tom: produce,dairy | ana: pantry", Show(ShoppingSplit.Move(parts, "produce")));
    }

    [Fact]
    public void The_households_own_walking_order_places_a_moved_department()
    {
        IReadOnlyList<ShoppingPart> parts = [new("tom", ["drinks"]), new("ana", ["produce", "dairy"])];
        string[] order = ["dairy", "drinks", "produce"];

        Assert.Equal("tom:  | ana: dairy,drinks,produce", Show(ShoppingSplit.Move(parts, "drinks", order)));
    }

    [Fact]
    public void A_department_nobody_has_goes_to_the_first_and_blank_changes_nothing()
    {
        IReadOnlyList<ShoppingPart> parts = [new("tom", ["produce"]), new("ana", ["dairy"])];

        Assert.Equal("tom: produce,frozen | ana: dairy", Show(ShoppingSplit.Move(parts, "frozen")));
        Assert.Same(parts, ShoppingSplit.Move(parts, " "));
        Assert.Null(ShoppingSplit.OwnerOf(parts, "frozen"));
    }

    [Fact]
    public void With_one_person_a_tap_changes_nothing()
    {
        IReadOnlyList<ShoppingPart> parts = [new("tom", ["produce"])];

        Assert.Same(parts, ShoppingSplit.Move(parts, "produce"));
    }

    [Fact]
    public void Every_department_lands_once_in_order_and_the_largest_part_is_the_best_possible()
    {
        // A fixed little generator (not System.Random): the same 500 cases on every run.
        var seed = 42u;
        int Next(int low, int high)
        {
            seed = (seed * 1664525u) + 1013904223u;
            return low + (int)((seed >> 8) % (uint)(high - low));
        }

        for (var run = 0; run < 500; run++)
        {
            var people = Next(1, 5);
            List<(string, int)> open = [.. ShoppingDepartments.Order.Take(Next(0, 10)).Select(d => (d, Next(0, 9)))];

            var parts = ShoppingSplit.Suggest([.. Enumerable.Range(0, people).Select(i => $"p{i}")], open);

            Assert.Equal(people, parts.Count);
            Assert.Equal(open.Select(d => d.Item1), parts.SelectMany(p => p.Departments));
            var load = open.ToDictionary(d => d.Item1, d => d.Item2);
            var largest = parts.Select(p => p.Departments.Sum(d => load[d])).DefaultIfEmpty(0).Max();
            Assert.Equal(Best([.. open.Select(d => d.Item2)], people), largest);
            if (open.Count >= people)
            {
                Assert.All(parts, p => Assert.NotEmpty(p.Departments));
            }
        }
    }

    /// <summary>Brute force: the smallest largest part over every way to cut the loads into runs.</summary>
    private static string ShowMarkets(IReadOnlyList<ShoppingPart> parts) =>
        string.Join(" | ", parts.Select(p => $"{p.PersonId}: {string.Join(",", p.Markets ?? [])}"));

    [Fact]
    public void Markets_are_cut_in_trip_order_and_the_starter_keeps_the_current_market()
    {
        var parts = ShoppingSplit.SuggestMarkets(["tom", "ana"], [("migros", 6), ("asia", 3), ("drug", 2)]);

        Assert.Equal("tom: migros | ana: asia,drug", ShowMarkets(parts));
        Assert.All(parts, p => Assert.Empty(p.Departments));
    }

    [Fact]
    public void A_split_by_market_needs_open_lines_in_two_markets()
    {
        Assert.True(ShoppingSplit.ByMarket([("migros", 2), ("asia", 1)]));
        Assert.False(ShoppingSplit.ByMarket([("migros", 2), ("asia", 0)]));
        Assert.False(ShoppingSplit.ByMarket([("migros", 2), ("migros", 1)]));
        Assert.False(ShoppingSplit.ByMarket([]));
    }

    [Fact]
    public void A_tap_moves_a_market_to_the_next_person_in_trip_order()
    {
        IReadOnlyList<ShoppingPart> parts = [new("tom", [], ["migros", "drug"]), new("ana", [], ["asia"])];
        string[] trip = ["migros", "asia", "drug"];

        var moved = ShoppingSplit.MoveMarket(parts, "drug", trip);

        Assert.Equal("tom: migros | ana: asia,drug", ShowMarkets(moved));
        Assert.Equal("tom: drug,asia,migros | ana: ", ShowMarkets(ShoppingSplit.MoveMarket(parts, "asia", ["drug", "asia", "migros"])));
        Assert.Same(parts, ShoppingSplit.MoveMarket(parts, "", trip));
    }

    [Fact]
    public void A_market_added_after_the_start_belongs_to_the_starter()
    {
        IReadOnlyList<ShoppingPart> parts = [new("tom", [], ["migros"]), new("ana", [], ["asia"])];
        string[] trip = ["migros", "asia", "farm"];

        Assert.Equal("tom", ShoppingSplit.MarketOwner(parts, "farm"));
        Assert.Equal("ana", ShoppingSplit.MarketOwner(parts, "asia"));
        Assert.Equal(["migros", "farm"], ShoppingSplit.MarketsOf(parts, 0, trip));
        Assert.Equal(["asia"], ShoppingSplit.MarketsOf(parts, 1, trip));
        Assert.Empty(ShoppingSplit.MarketsOf(parts, 2, trip));
        Assert.Null(ShoppingSplit.MarketOwner([], "farm"));
    }

    [Fact]
    public void A_market_taken_off_the_trip_no_longer_shows()
    {
        IReadOnlyList<ShoppingPart> parts = [new("tom", [], ["migros"]), new("ana", [], ["asia", "drug"])];

        Assert.Equal(["asia"], ShoppingSplit.MarketsOf(parts, 1, ["migros", "asia"]));
    }

    private static int Best(int[] loads, int people)
    {
        if (loads.Length == 0)
        {
            return 0;
        }

        if (people == 1)
        {
            return loads.Sum();
        }

        var best = loads.Sum();
        for (var cut = 0; cut <= loads.Length; cut++)
        {
            best = Math.Min(best, Math.Max(loads.Take(cut).Sum(), Best(loads[cut..], people - 1)));
        }

        return best;
    }
}
