using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>
/// The shopping list names the same substitute as the recipe page: the first candidate that
/// solves the problem for everyone in the audience, never one that leaves someone out.
/// </summary>
public sealed class ShoppingListSubstituteTests
{
    private static readonly ShoppingPerson LactoseOnly = new("Robin", new IntoleranceSettings(false, true, true));
    private static readonly ShoppingPerson MilkAllergy = new("Kim", new IntoleranceSettings(false, false, true, Avoid: FoodTraits.Milk));
    private static readonly ShoppingPerson Guest = new("Gast", new IntoleranceSettings(false, false, true));

    private static int _next;
    private static string NewId() => $"s{Interlocked.Increment(ref _next)}";

    private static readonly SubstitutionDto LactoseFreeCream = new(
        "Laktosefreie Sahne", "Any", "Equivalent", "",
        Remaining: new LoadDto("WellTolerated", false, "None", ["Milk"], []));

    private static readonly SubstitutionDto OatCream = new(
        "Haferrahm", "Any", "Acceptable", "",
        Remaining: new LoadDto("WellTolerated", false, "None", [], []));

    private static RecipeDetail Gratin(params SubstitutionDto[] alternatives) => new(
        "gratin",
        "Kartoffelgratin",
        "manual",
        Verdict.Yellow,
        HasUnfixableCore: false,
        Ingredients:
        [
            new("800 g Kartoffeln", "kartoffel", 800, "g", "Defining"),
            new("200 ml Sahne", "sahne", 200, "ml", "Supporting"),
        ],
        Flags:
        [
            new("Sahne", "supporting", "WellTolerated", [], false, "High",
                alternatives.FirstOrDefault(), Contains: ["Milk"], Alternatives: alternatives, CanonicalName: "sahne"),
        ],
        Instructions: []);

    /// <summary>The cream carries the dish: Red without a substitute, so the recipe page leaves nothing out.</summary>
    private static RecipeDetail LoadBearing(RecipeDetail recipe) =>
        recipe with { Flags = [recipe.Flags[0] with { Role = "defining" }] };

    [Fact]
    public void LactoseOnly_GetsTheFirstCandidate()
    {
        var entries = ShoppingList.FromRecipe(Gratin(LactoseFreeCream, OatCream), [LactoseOnly, Guest], NewId);

        var cream = Assert.Single(entries, e => e.Replaces == "Sahne");
        Assert.Equal("Laktosefreie Sahne", cream.Name);
        Assert.Equal(["Robin"], cream.ForPeople);
    }

    [Fact]
    public void MilkAllergy_SkipsTheSubstituteThatStillContainsMilk()
    {
        var entries = ShoppingList.FromRecipe(Gratin(LactoseFreeCream, OatCream), [LactoseOnly, MilkAllergy], NewId);

        var cream = Assert.Single(entries, e => e.Replaces == "Sahne");
        Assert.Equal("Haferrahm", cream.Name);
        Assert.Equal(["Robin", "Kim"], cream.ForPeople);
        Assert.False(cream.NoSubstituteKnown);
    }

    [Fact]
    public void NoCandidateAtAll_LoadBearing_KeepsTheOriginalAndWarns()
    {
        var entries = ShoppingList.FromRecipe(LoadBearing(Gratin()), [LactoseOnly, MilkAllergy], NewId);

        var cream = Assert.Single(entries, e => e.Name == "Sahne");
        Assert.Null(cream.Replaces);
        Assert.True(cream.NoSubstituteKnown);
        Assert.Equal(["Robin", "Kim"], cream.ForPeople);
        Assert.Null(cream.LeftOut);
        Assert.Equal(2, entries.Count);
    }

    [Fact]
    public void NoCandidateForEveryone_AddsThePartialSubstituteForThoseItHelps()
    {
        var entries = ShoppingList.FromRecipe(LoadBearing(Gratin(LactoseFreeCream)), [LactoseOnly, MilkAllergy, Guest], NewId);

        var cream = Assert.Single(entries, e => e.Name == "Sahne");
        Assert.True(cream.NoSubstituteKnown);
        Assert.Equal(["Kim"], cream.ForPeople);
        Assert.Equal(200, cream.Amount);

        var extra = Assert.Single(entries, e => e.Replaces == "Sahne");
        Assert.Equal("Laktosefreie Sahne", extra.Name);
        Assert.Equal(["Robin"], extra.ForPeople);
        Assert.False(extra.NoSubstituteKnown);
        Assert.Null(extra.Amount);
        Assert.Equal("gratin", extra.RecipeId);
        Assert.NotEqual(cream.Id, extra.Id);
        Assert.Equal(3, entries.Count);
    }

    [Fact]
    public void PartialSubstitute_MergesAsItsOwnLine_WithTheSwapHint()
    {
        var lines = ShoppingList.Merge(ShoppingList.FromRecipe(LoadBearing(Gratin(LactoseFreeCream)), [LactoseOnly, MilkAllergy], NewId));

        var extra = Assert.Single(lines, l => l.Name == "Laktosefreie Sahne");
        Assert.Equal(["Sahne"], extra.Replaces);
        Assert.Equal(["Robin"], extra.ForPeople);
        Assert.Equal("", extra.Quantity);
        Assert.Contains(lines, l => l is { Name: "Sahne", NoSubstituteKnown: true });
    }

    [Fact]
    public void OnePerson_NeverGetsAPartialLine()
    {
        var entries = ShoppingList.FromRecipe(Gratin(LactoseFreeCream), [MilkAllergy], NewId);

        Assert.DoesNotContain(entries, e => e.Replaces is not null);
        Assert.Equal(2, entries.Count);
    }

    [Fact]
    public void ShoppingList_NamesTheSameSubstituteAsTheRecipePage()
    {
        var recipe = Gratin(LactoseFreeCream, OatCream);
        var audience = new[] { LactoseOnly, MilkAllergy };

        var onPage = Assert.Single(recipe.EvaluatedFor([.. audience.Select(p => p.Settings)]).Flags);
        var onList = Assert.Single(ShoppingList.FromRecipe(recipe, audience, NewId), e => e.Replaces == "Sahne");

        Assert.Equal(onPage.SuggestedSubstitution?.ToDisplay, onList.Name);
    }

    [Fact]
    public void Substitute_WithARatio_IsBoughtInItsAmount()
    {
        // ADR 0034, 15d: the list buys what the adapted line says (200 ml × 0.5), scaled once.
        var half = LactoseFreeCream with { Ratio = 0.5 };
        var entries = ShoppingList.FromRecipe(Gratin(half), [LactoseOnly], NewId, portions: 4, servings: 2);

        var cream = Assert.Single(entries, e => e.Replaces == "Sahne");
        Assert.Equal(200, cream.Amount);
        Assert.Equal(1600, Assert.Single(entries, e => e.Name == "Kartoffeln").Amount);
    }

    [Fact]
    public void Substitute_WithoutARatio_KeepsTheOriginalAmount()
    {
        var entries = ShoppingList.FromRecipe(Gratin(LactoseFreeCream), [LactoseOnly], NewId);

        Assert.Equal(200, Assert.Single(entries, e => e.Replaces == "Sahne").Amount);
    }
}
