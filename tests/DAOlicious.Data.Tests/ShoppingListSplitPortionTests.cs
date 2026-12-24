using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>
/// "Take one portion out" on the shopping list (docs/features/split-portion.md): with the split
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
        // Two adults and a toddler at half a portion, bought as 3 portions (150 g): Robin's share is 1 of 3,
        // the rounded-up half portion goes with the others.
        ShoppingPerson[] party = [new("Alex", EatsAll), new("Robin", LactoseOnly), new("Mia", EatsAll, Portion: 0.5)];

        var entries = ShoppingList.FromRecipe(Pasta("crème fraîche"), party, NewId, portions: 3);

        var original = Assert.Single(entries, e => e.Name == "Crème fraîche");
        Assert.Equal(100, original.Amount);
        Assert.Empty(original.ForPeople);
        var portion = Assert.Single(entries, e => e.Replaces == "Crème fraîche");
        Assert.Equal("Kokosmilch", portion.Name);
        Assert.Equal(50, portion.Amount);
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

    [Fact]
    public void Picked_NotScaled_ShareOfTheRecipeServings()
    {
        // Not scaled: the 200 g are for the recipe's 4 servings, so Robin's portion is 1 of 4.
        ShoppingPerson[] party = [new("Alex", EatsAll), new("Robin", LactoseOnly)];

        var entries = ShoppingList.FromRecipe(Pasta("crème fraîche"), party, NewId);

        Assert.Equal(150, Assert.Single(entries, e => e.Name == "Crème fraîche").Amount);
        Assert.Equal(50, Assert.Single(entries, e => e.Replaces == "Crème fraîche").Amount);
    }

    [Fact]
    public void Picked_GuestsEatWithTheOthers()
    {
        // Alex, Robin and two guests: the list is scaled to 4 portions, Robin's share is 1 of 4.
        ShoppingPerson[] party = [new("Alex", EatsAll), new("Robin", LactoseOnly)];

        var entries = ShoppingList.FromRecipe(Pasta("crème fraîche"), party, NewId, portions: 4);

        Assert.Equal(150, Assert.Single(entries, e => e.Name == "Crème fraîche").Amount);
        Assert.Equal(50, Assert.Single(entries, e => e.Replaces == "Crème fraîche").Amount);
    }

    [Fact]
    public void Picked_FreezerPortionsGetTheOriginal()
    {
        // The week plan cooks for Alex and Robin plus two freezer portions.
        var cooking = new PlannedCooking(Pasta("crème fraîche"), [new("Alex", EatsAll), new("Robin", LactoseOnly)], Portions: 4);

        var entries = MealPlan.ShoppingEntries([cooking], NewId)["pasta"];

        Assert.Equal(150, Assert.Single(entries, e => e.Name == "Crème fraîche").Amount);
        Assert.Equal(50, Assert.Single(entries, e => e.Replaces == "Crème fraîche").Amount);
    }

    [Fact]
    public void Picked_SomeoneEatingTwiceFromTheBatch_CountsBothPortions()
    {
        // Robin eats today and the leftover tomorrow: two of four portions.
        var cooking = new PlannedCooking(
            Pasta("crème fraîche"), [new("Alex", EatsAll), new("Robin", LactoseOnly, Portion: 2)], Portions: 4, Meals: 2);

        var entries = MealPlan.ShoppingEntries([cooking], NewId)["pasta"];

        Assert.Equal(100, Assert.Single(entries, e => e.Name == "Crème fraîche").Amount);
        Assert.Equal(100, Assert.Single(entries, e => e.Replaces == "Crème fraîche").Amount);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("own-creme", false)]
    public void AProblemOfTheHouseholdsOwnRecipe_IsNeverTakenOut_AlsoWithAStoredPick(string? via, bool split)
    {
        // The line is homemade from an own recipe that contains the bought food itself.
        var recipe = Pasta("crème fraîche");
        var flag = recipe.Flags[0] with { Via = via };
        recipe = recipe with { Flags = [flag] };

        Assert.Equal(split, RecipeEvaluation.SplitOfferFor(flag, recipe.Ingredients, [EatsAll, LactoseOnly]) is not null);
        Assert.Equal(split, RecipeEvaluation.PickedSplitFor(recipe, flag, [EatsAll, LactoseOnly], [1, 1]) is not null);
    }
}
