using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>What the recipe page leaves out for the party is named under the shopping list, not bought.</summary>
public sealed class ShoppingListLeftOutTests
{
    private static readonly ShoppingPerson Alex = new("Alex", new IntoleranceSettings(false, false, true, Avoid: FoodTraits.Milk));
    private static readonly ShoppingPerson Robin = new("Robin", new IntoleranceSettings(false, true, true));
    private static readonly ShoppingPerson Guest = new("Gast", new IntoleranceSettings(false, false, true));

    private static readonly SubstitutionDto LactoseFree = new(
        "Laktosefreie Sahne", "Any", "Equivalent", "", Remaining: new LoadDto("WellTolerated", false, "None", ["Milk"], []));

    private static int _next;
    private static string NewId() => $"l{Interlocked.Increment(ref _next)}";

    private static RecipeDetail Soup(string role = "supporting", params SubstitutionDto[] swaps) => new(
        "suppe", "Suppe", "manual", Verdict.Yellow, HasUnfixableCore: false,
        Ingredients:
        [
            new("500 g Kürbis", "kürbis", 500, "g", "Defining"),
            new("100 ml Sahne", "sahne", 100, "ml", role),
            new("1 EL Sahne zum Servieren", "sahne", 1, "EL", role, Item: "Sahne zum Servieren"),
        ],
        Flags:
        [
            new("Sahne (Rahm)", role, "WellTolerated", [], false, "High", swaps.FirstOrDefault(),
                Contains: ["Milk"], Alternatives: swaps, CanonicalName: "sahne"),
        ],
        Instructions: []);

    [Fact]
    public void LineWithoutSubstitute_IsNamedNotBought_AlsoItsSecondLine()
    {
        var entries = ShoppingList.FromRecipe(Soup(), [Alex, Guest], NewId);

        Assert.Equal(["Kürbis"], ShoppingList.Merge(entries).Select(l => l.Name));
        Assert.Equal(["Sahne", "Sahne zum Servieren"], ShoppingList.LeftOut(entries).Select(f => f.Name));
        Assert.All(entries.Where(e => e.LeftOut is true), e => Assert.True(e.NoSubstituteKnown));
    }

    [Fact]
    public void TheListBuysExactlyTheLinesOfTheAdaptedView()
    {
        var recipe = Soup();
        ShoppingPerson[] party = [Alex, Guest];

        var shown = LeftOutLines.IndexesOf(recipe.EvaluatedFor([.. party.Select(p => p.Settings)]));

        Assert.Equal(recipe.Ingredients.Count - shown.Count, ShoppingList.Bought(ShoppingList.FromRecipe(recipe, party, NewId)).Count());
    }

    [Fact]
    public void NobodyMindsTheLine_OrItCarriesTheDish_NothingIsLeftOut()
    {
        Assert.Empty(ShoppingList.LeftOut(ShoppingList.FromRecipe(Soup(), [Guest], NewId)));
        Assert.Empty(ShoppingList.LeftOut(ShoppingList.FromRecipe(Soup("defining"), [Alex], NewId)));
    }

    [Fact]
    public void SubstituteForSomeOnly_ComesBackTogetherWithTheFood()
    {
        var entries = ShoppingList.FromRecipe(Soup("supporting", LactoseFree), [Robin, Alex], NewId);

        var food = ShoppingList.LeftOut(entries)[0];

        Assert.Equal("Sahne", food.Name);
        Assert.Equal(["Sahne", "Laktosefreie Sahne"], entries.Where(e => ShoppingList.ComesBackWith(e, food.Key)).Select(e => e.Name));
        Assert.DoesNotContain(ShoppingList.LeftOut(entries), f => f.Name == "Laktosefreie Sahne");
    }

    [Fact]
    public void SecondLineWithItsOwnSubstitute_IsNamedAndComesBackByItsOwnWording()
    {
        var oat = LactoseFree with { ToDisplay = "Hafersahne", Remaining = new LoadDto("WellTolerated", false, "None", [], []) };
        var soup = Soup();
        soup = soup with { Flags = [soup.Flags[0], soup.Flags[0] with { SuggestedSubstitution = oat, Alternatives = [oat] }] };

        var entries = ShoppingList.FromRecipe(soup, [Alex], NewId);

        Assert.Equal(["Kürbis"], ShoppingList.Bought(entries).Select(e => e.Name));
        Assert.Equal(["Sahne", "Sahne zum Servieren"], ShoppingList.LeftOut(entries).Select(f => f.Name));
        Assert.Equal("Hafersahne", Assert.Single(entries, e => ShoppingList.ComesBackWith(e, "SAHNE ZUM SERVIEREN")).Name);
    }

    [Fact]
    public void FlagThatOnlyThePageMatchesToTheLine_IsNotBoughtByTheSafetyNet()
    {
        var soup = Soup();
        soup = soup with { Ingredients = [soup.Ingredients[0], soup.Ingredients[1] with { CanonicalName = "sahne (30%)" }] };

        Assert.Equal(["Kürbis"], ShoppingList.Bought(ShoppingList.FromRecipe(soup, [Alex], NewId)).Select(e => e.Name));
    }

    [Fact]
    public void FoodAnotherDishNeeds_IsNotNamedAsLeftOut()
    {
        IReadOnlyList<ShoppingEntry> both =
            [.. ShoppingList.FromRecipe(Soup(), [Alex], NewId), .. ShoppingList.FromRecipe(Soup() with { Id = "gast" }, [Guest], NewId)];

        Assert.Empty(ShoppingList.LeftOut(both));
        Assert.Equal("100 ml", Assert.Single(ShoppingList.Merge(both), l => l.Name == "Sahne").Quantity);
    }
}
