using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>
/// "Take one portion out" on the shopping list (docs/plans/split-portion.md stage 2b): with the split
/// picked, the original is bought for the others' share and the substitute for the affected share,
/// by portion weights.
/// </summary>
public sealed class ShoppingListSplitPortionTests
{
    private static readonly IntoleranceSettings EatsAll = new(false, false, true);
    private static readonly IntoleranceSettings LactoseOnly = new(false, true, true);

    private static int _next;
    private static string NewId() => $"p{Interlocked.Increment(ref _next)}";

    private static readonly SubstitutionDto Coconut = new("Kokosmilch", "Any", "Acceptable", "",
        Remaining: new LoadDto("WellTolerated", false, "None", [], []));

    private static RecipeDetail Pasta(params string[] splits) => new(
        "pasta", "Pasta mit Crème fraîche", "manual", Verdict.Yellow, HasUnfixableCore: false,
        Ingredients:
        [
            new("250 g Pasta", "pasta", 250, "g", "Defining"),
            new("200 g Crème fraîche", "crème fraîche", 200, "g", "Supporting", Split: new SplitPoint(4, SplitKind.Pot)),
        ],
        Flags: [new("Crème fraîche", "Supporting", "WellTolerated", [], false, "High", Coconut,
            Contains: ["Milk"], Alternatives: [Coconut], CanonicalName: "crème fraîche")],
        Instructions: [],
        Servings: 4,
        SplitPicks: splits);

    [Fact]
    public void Picked_BuysBothByPortionWeights()
    {
        // Two adults and a toddler at half a portion: Robin's share is 1 of 2.5.
        ShoppingPerson[] party = [new("Alex", EatsAll), new("Robin", LactoseOnly), new("Mia", EatsAll, Portion: 0.5)];

        var entries = ShoppingList.FromRecipe(Pasta("crème fraîche"), party, NewId, portions: 4);

        var original = Assert.Single(entries, e => e.Name == "Crème fraîche");
        Assert.Equal(120, original.Amount);
        Assert.Empty(original.ForPeople);
        var portion = Assert.Single(entries, e => e.Replaces == "Crème fraîche");
        Assert.Equal("Kokosmilch", portion.Name);
        Assert.Equal(80, portion.Amount);
        Assert.Equal(["Robin"], portion.ForPeople);
    }

    [Fact]
    public void NotPicked_SubstituteForEveryoneAsBefore()
    {
        ShoppingPerson[] party = [new("Alex", EatsAll), new("Robin", LactoseOnly)];

        var entries = ShoppingList.FromRecipe(Pasta(), party, NewId, portions: 4);

        Assert.DoesNotContain(entries, e => e.Name == "Crème fraîche");
        Assert.Equal(200, Assert.Single(entries, e => e.Replaces == "Crème fraîche").Amount);
    }

    [Fact]
    public void Picked_ButEveryoneAffected_SubstituteForEveryone()
    {
        ShoppingPerson[] party = [new("Alex", LactoseOnly), new("Robin", LactoseOnly)];

        var entries = ShoppingList.FromRecipe(Pasta("crème fraîche"), party, NewId, portions: 4);

        Assert.DoesNotContain(entries, e => e.Name == "Crème fraîche");
    }
}
