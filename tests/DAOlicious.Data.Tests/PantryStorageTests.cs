namespace DAOlicious.Data.Tests;

/// <summary>The opened hint of a pantry item from the stored rules (docs/features/pantry.md point 5, wish 20d).</summary>
public sealed class PantryStorageTests
{
    private static readonly DateOnly Today = new(2026, 12, 8);

    private static readonly StorageRule SourCream = new("sour-cream", ["sauerrahm"], [], 14, "Chart", "https://example.org");
    private static readonly StorageRule Cream = new("cream", ["rahm", "sahne"], ["kokosrahm"], 3, "Chart", "https://example.org");
    private static readonly StorageRule Milk = new("milk", ["milch"], ["kokosmilch", "hafermilch"], 5, "Chart", "https://example.org");
    private static readonly IReadOnlyList<StorageRule> Rules = [SourCream, Cream, Milk];

    private static PantryItem Item(string name, DateOnly? opened, string key = "x") =>
        new(key, name, [], ShoppingDepartments.Other, Today.AddDays(-10), opened);

    [Fact]
    public void ClosedItems_AndItemsWithoutARule_GetNoHint()
    {
        Assert.Null(PantryStorage.For(Item("Vollmilch", null), Rules, Today));
        Assert.Null(PantryStorage.For(Item("Karotten", Today), Rules, Today));
    }

    [Fact]
    public void CompoundsMatchTheirHead_UnlessWordsRuleThemOut()
    {
        Assert.Equal("milk", PantryStorage.RuleFor("Vollmilch", Rules)?.Id);
        Assert.Equal("milk", PantryStorage.RuleFor("Laktosefreie Milch", Rules)?.Id);
        Assert.Null(PantryStorage.RuleFor("Kokosmilch", Rules));
        Assert.Null(PantryStorage.RuleFor("Hafermilch", Rules));
        Assert.Null(PantryStorage.RuleFor("Milchschokolade", Rules));
        Assert.Null(PantryStorage.RuleFor("  ", Rules));
    }

    [Fact]
    public void TheFirstMatchingRuleWins_SoNarrowRulesComeFirst()
    {
        Assert.Equal("sour-cream", PantryStorage.RuleFor("Sauerrahm", Rules)?.Id);
        Assert.Equal("cream", PantryStorage.RuleFor("Halbrahm", Rules)?.Id);
        Assert.Null(PantryStorage.RuleFor("Kokosrahm", Rules));
    }

    [Fact]
    public void DaysOpen_SoonOnTheLastTwoDays_TooLongAfterwards()
    {
        var fresh = PantryStorage.For(Item("Milch", Today.AddDays(-2)), Rules, Today)!;
        var soon = PantryStorage.For(Item("Milch", Today.AddDays(-4)), Rules, Today)!;
        var last = PantryStorage.For(Item("Milch", Today.AddDays(-5)), Rules, Today)!;
        var over = PantryStorage.For(Item("Milch", Today.AddDays(-6)), Rules, Today)!;

        Assert.Equal(2, fresh.DaysOpen);
        Assert.False(fresh.Soon || fresh.TooLong);
        Assert.True(soon.Soon);
        Assert.True(last.Soon);
        Assert.True(over.TooLong);
        Assert.False(over.Soon);
    }

    [Fact]
    public void AnOpenedDateInTheFutureCountsAsToday_AndFrozenDishesGetNone()
    {
        Assert.Equal(0, PantryStorage.For(Item("Milch", Today.AddDays(1)), Rules, Today)!.DaysOpen);
        Assert.Null(PantryStorage.For(Item("Milchreis", Today.AddDays(-30), Freezer.Key("r1")), Rules, Today));
    }

    [Fact]
    public void OpenTooLong_NamesOnlyItemsPastTheirRule_LongestOverFirst()
    {
        PantryItem[] items =
        [
            Item("Milch", Today.AddDays(-6), "a"),      // 1 day over
            Item("Halbrahm", Today.AddDays(-9), "b"),   // 6 days over
            Item("Sauerrahm", Today.AddDays(-14), "c"), // last day, not over
            Item("Vollmilch", Today.AddDays(-4), "d"),  // soon, not over
            Item("Karotten", Today.AddDays(-30), "e"),  // no rule
            Item("Rahm", null, "f"),                    // closed
        ];

        var over = PantryStorage.OpenTooLong(items, Rules, Today);

        Assert.Equal(["Halbrahm", "Milch"], over.Select(i => i.Name));
        Assert.Empty(PantryStorage.OpenTooLong(items, [], Today));
    }
}
