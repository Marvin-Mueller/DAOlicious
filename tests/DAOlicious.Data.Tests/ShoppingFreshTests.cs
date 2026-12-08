using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>Cooking day on freshness-dependent shopping lines from the week plan (ShoppingEntry.FreshOn).</summary>
public sealed class ShoppingFreshTests
{
    private static readonly ShoppingPerson Histamine = new("Robin", new IntoleranceSettings(true, false, true));
    private static readonly ShoppingPerson LactoseOnly = new("Kim", new IntoleranceSettings(false, true, true));
    private static readonly DateOnly Thursday = new(2026, 12, 10);
    private static readonly DateOnly Saturday = new(2026, 12, 12);

    private static int _next;
    private static string NewId() => $"f{Interlocked.Increment(ref _next)}";

    private static RecipeDetail Salmon(SubstitutionDto? swap = null) => new(
        "lachs", "Lachs mit Reis", "manual", Verdict.Green, HasUnfixableCore: false,
        Ingredients:
        [
            new("300 g Lachsfilet", "lachs", 300, "g", "Defining"),
            new("200 g Reis", "reis", 200, "g", "Supporting"),
        ],
        Flags:
        [
            new("Lachs", "defining", "Uncertain", [], true, "None", swap, CanonicalName: "lachs"),
        ],
        Instructions: []);

    [Fact]
    public void CookDay_MarksOnlyFreshnessDependentLines_ForHistamineParties()
    {
        var entries = ShoppingList.FromRecipe(Salmon(), [Histamine], NewId, cookDay: Thursday);

        Assert.Equal(Thursday, entries.Single(e => e.Name == "Lachsfilet").FreshOn);
        Assert.Null(entries.Single(e => e.Name == "Reis").FreshOn);
    }

    [Fact]
    public void NoHistamineInTheParty_OrNoCookDay_NoMark()
    {
        Assert.All(ShoppingList.FromRecipe(Salmon(), [LactoseOnly], NewId, cookDay: Thursday), e => Assert.Null(e.FreshOn));
        Assert.All(ShoppingList.FromRecipe(Salmon(), [Histamine], NewId), e => Assert.Null(e.FreshOn));
    }

    [Fact]
    public void SwappedForASubstitute_NoMark()
    {
        // With "really fresh" off the fish is a problem and the substitute is bought instead.
        var strict = new ShoppingPerson("Robin", new IntoleranceSettings(true, false, false));
        var swap = new SubstitutionDto("Pouletbrust", "Any", "Equivalent", "");

        var entries = ShoppingList.FromRecipe(Salmon(swap), [strict], NewId, cookDay: Thursday);

        var bought = Assert.Single(entries, e => e.Replaces is not null);
        Assert.Equal("Pouletbrust", bought.Name);
        Assert.Null(bought.FreshOn);
    }

    [Fact]
    public void WeekPlan_MergedLine_ListsOpenCookingDays_EarliestFirst()
    {
        var salmon = Salmon();
        var byRecipe = MealPlan.ShoppingEntries(
            [new PlannedCooking(salmon, [Histamine], Day: Saturday), new PlannedCooking(salmon, [Histamine], Day: Thursday)], NewId);

        var line = ShoppingList.Merge(Assert.Single(byRecipe).Value).Single(l => l.Name == "Lachsfilet");

        Assert.Equal([Thursday, Saturday], line.FreshOn);
        Assert.Empty(ShoppingList.Merge(Assert.Single(byRecipe).Value).Single(l => l.Name == "Reis").FreshOn!);
    }

    [Fact]
    public void TickedOffEntries_DropTheirDay()
    {
        var entries = ShoppingList.FromRecipe(Salmon(), [Histamine], NewId, cookDay: Thursday)
            .Select(e => e with { Done = true });

        Assert.Empty(ShoppingList.Merge(entries).Single(l => l.Name == "Lachsfilet").FreshOn!);
    }
}
