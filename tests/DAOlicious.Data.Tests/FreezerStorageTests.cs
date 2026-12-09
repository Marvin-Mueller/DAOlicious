namespace DAOlicious.Data.Tests;

/// <summary>The freezer hint of a frozen dish from the stored rules (docs/features/meal-prep.md point 4).</summary>
public sealed class FreezerStorageTests
{
    private static readonly DateOnly Today = new(2026, 12, 9);

    private static readonly FreezerRule Pizza = new("pizza", ["pizza"], [], 1, "Chart", "https://example.org");
    private static readonly FreezerRule Dish = new("cooked-dish", [], [], 2, "Chart", "https://example.org");
    private static readonly IReadOnlyList<FreezerRule> Rules = [Pizza, Dish];

    private static PantryItem Frozen(string title, DateOnly frozen) =>
        new(Freezer.Key("r1"), title, [new PantryAmount(2, null)], Freezer.Department, frozen, Source: Freezer.Cooked);

    [Fact]
    public void OnlyFrozenDishesGetAHint()
    {
        var milk = new PantryItem("milch", "Milch", [], ShoppingDepartments.Other, Today.AddMonths(-5));

        Assert.Null(FreezerStorage.For(milk, Rules, Today));
        Assert.NotNull(FreezerStorage.For(Frozen("Linsensuppe", Today), Rules, Today));
    }

    [Fact]
    public void TitlesMatchTheirRule_AndTheRuleWithoutWordsHoldsForEveryOtherDish()
    {
        Assert.Equal("pizza", FreezerStorage.RuleFor("Pizza Margherita", Rules)?.Id);
        Assert.Equal("cooked-dish", FreezerStorage.RuleFor("Linsensuppe", Rules)?.Id);
        Assert.Equal("cooked-dish", FreezerStorage.RuleFor("", Rules)?.Id);
        Assert.Null(FreezerStorage.RuleFor("Pizza", []));
        Assert.Null(FreezerStorage.RuleFor("Linsensuppe", [Pizza]));
    }

    [Fact]
    public void EatByIsTheFrozenDatePlusTheMonths_SoonInTheLastWeek_TooLongAfterwards()
    {
        var frozen = new DateOnly(2026, 10, 9);
        var fresh = FreezerStorage.For(Frozen("Gulasch", frozen), Rules, new DateOnly(2026, 12, 1))!;
        var soon = FreezerStorage.For(Frozen("Gulasch", frozen), Rules, new DateOnly(2026, 12, 3))!;
        var last = FreezerStorage.For(Frozen("Gulasch", frozen), Rules, new DateOnly(2026, 12, 9))!;
        var over = FreezerStorage.For(Frozen("Gulasch", frozen), Rules, new DateOnly(2026, 12, 10))!;

        Assert.Equal(new DateOnly(2026, 12, 9), fresh.EatBy);
        Assert.False(fresh.Soon || fresh.TooLong);
        Assert.True(soon.Soon);
        Assert.True(last.Soon);
        Assert.True(over.TooLong);
        Assert.False(over.Soon);
    }

    [Fact]
    public void APizzaKeepsOneMonth()
    {
        var hint = FreezerStorage.For(Frozen("Pizza Funghi", new DateOnly(2026, 11, 1)), Rules, Today)!;

        Assert.Equal(new DateOnly(2026, 12, 1), hint.EatBy);
        Assert.True(hint.TooLong);
    }
}
