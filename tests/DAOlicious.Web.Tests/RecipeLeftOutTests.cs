using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>A Yellow recipe whose only advice is to leave lines out has an adapted view too.</summary>
public sealed class RecipeLeftOutTests
{
    private static readonly RecipeIngredientDto[] Lines =
    [
        new("200 g Nudeln", "nudeln", 200, "g", "defining"),
        new("2 EL Sojasauce", "sojasauce", 2, "EL", "seasoning"),
        new("100 g Pilze", "pilze", 100, "g", "supporting"),
    ];

    private static FlaggedIngredientDto Flag(string name, string role, SubstitutionDto? sub = null) =>
        new(name, role, "Avoid", [], false, "None", sub);

    private static RecipeDetail Recipe(Verdict verdict, params FlaggedIngredientDto[] flags) =>
        new("ramen", "Ramen", "", verdict, false, Lines, flags, ["Alles kochen."]);

    [Fact]
    public void LeftOutLines_CountsLinesWithoutSubstituteThatDoNotCarryTheDish()
    {
        var recipe = Recipe(Verdict.Yellow, Flag("Sojasauce", "seasoning"), Flag("Pilze", "supporting"));

        Assert.Equal(2, LeftOutLines.CountOf(recipe));
        Assert.Null(AdaptedRecipe.For(recipe)); // no substitute: the switch comes from the left-out lines alone
    }

    [Fact]
    public void LeftOutLines_SkipsSubstitutesAndLoadBearingLines()
    {
        var swap = new SubstitutionDto("Kokosaminos", "Any", "Equivalent", "");
        var recipe = Recipe(Verdict.Yellow, Flag("Sojasauce", "seasoning", swap), Flag("Pilze", "Defining"));

        Assert.Equal(0, LeftOutLines.CountOf(recipe));
    }

    [Fact]
    public void LeftOutLines_IsZeroForRed()
    {
        var recipe = Recipe(Verdict.Red, Flag("Sojasauce", "seasoning"));

        Assert.Equal(0, LeftOutLines.CountOf(recipe));
    }

    [Fact]
    public void LeftOutLineIndexes_NamesTheLinesTheAdaptedListDrops()
    {
        var swap = new SubstitutionDto("Kokosaminos", "Any", "Equivalent", "");
        var recipe = Recipe(Verdict.Yellow, Flag("Sojasauce", "seasoning", swap), Flag("Pilze", "supporting"));

        Assert.Equal([2], LeftOutLines.IndexesOf(recipe));
    }

    [Fact]
    public void LeftOutLineIndexes_KeepsALineTakenOutAsOwnPortion()
    {
        var pilze = Flag("Pilze", "supporting");
        var recipe = Recipe(Verdict.Yellow, Flag("Sojasauce", "seasoning"), pilze);
        var splits = new Dictionary<FlaggedIngredientDto, DAOlicious.Web.Recipes.PickedSplit> { [pilze] = null! };

        Assert.Equal([1], LeftOutLines.IndexesOf(recipe, splits.Keys));
    }

    [Fact]
    public void LeftOutLineIndexes_IsEmptyForRed()
    {
        var recipe = Recipe(Verdict.Red, Flag("Sojasauce", "seasoning"));

        Assert.Empty(LeftOutLines.IndexesOf(recipe));
    }

    [Fact]
    public void ReasonsOf_NamesEachFoodInTheRecipesOwnWords()
    {
        var garlic = Flag("Knoblauch frisch", "seasoning") with { CanonicalName = "knoblauch" };
        var mushrooms = Flag("Pilze (alle Sorten)", "supporting") with { CanonicalName = "pilze" };
        var recipe = Recipe(Verdict.Yellow, garlic, mushrooms) with
        {
            Ingredients =
            [
                new("2 Knoblauchzehen", "knoblauch", 2, null, "seasoning", "Knoblauchzehen"),
                new("100 g braune Champignons", "pilze", 100, "g", "supporting"),
                new("1 TL Knoblauchgranulat", "knoblauch", 1, "TL", "seasoning", "Knoblauchgranulat"),
                new("1 knoblauchzehen", "knoblauch", 1, null, "seasoning", "knoblauchzehen"),
            ],
        };

        Assert.Equal(
            [new LeftOutReason(garlic, "Knoblauchzehen, Knoblauchgranulat"), new LeftOutReason(mushrooms, "Braune Champignons")],
            LeftOutLines.ReasonsOf(recipe));
        Assert.Equal(["Knoblauchzehen", "Braune Champignons", "Knoblauchgranulat"], LeftOutLines.WordsAt(recipe.Ingredients, LeftOutLines.IndexesOf(recipe)));
        Assert.Empty(LeftOutLines.ReasonsOf(recipe with { Verdict = Verdict.Red }));
    }

    [Fact]
    public void ReasonsOf_TwoPreparedLinesOfOneFood_ReadAsTwoFoods()
    {
        var garlic = Flag("Knoblauch frisch", "seasoning") with { CanonicalName = "knoblauch" };
        var recipe = Recipe(Verdict.Yellow, garlic) with
        {
            Ingredients =
            [
                new("2 Knoblauchzehen, fein gehackt", "knoblauch", 2, null, "seasoning"),
                new("1 TL Knoblauchgranulat (mild), gestrichen", "knoblauch", 1, "TL", "seasoning"),
            ],
        };

        Assert.Equal("Knoblauchzehen, Knoblauchgranulat", Assert.Single(LeftOutLines.ReasonsOf(recipe)).Name);
    }

    [Theory]
    [InlineData("2 Zwiebeln, in feine Würfel geschnitten", "zwiebel", "Zwiebeln")]
    [InlineData("2 Zwiebeln (rot), gewürfelt", "zwiebel", "Zwiebeln")]
    [InlineData("Pilze (Champignons, Austernpilze)", "pilz", "Pilze")]
    [InlineData("Paprikaschote(n), gewürfelt", "paprikaschote", "Paprikaschote(n)")]
    [InlineData("Paprikaschote(n) (rot)", "paprikaschote", "Paprikaschote(n)")]
    [InlineData("(junger) Knoblauch, gepresst", "knoblauch", "(junger) Knoblauch")]
    [InlineData("Tomaten, getrocknet, in Streifen", "getrocknete tomaten", "Tomaten, getrocknet")]
    [InlineData("rote, scharfe Chilischote, entkernt", "scharfe chilischote", "Rote, scharfe Chilischote")]
    [InlineData("Milch 1,5 % Fett, warm", "milch", "Milch 1,5 % Fett")]
    [InlineData("Schinken, gekocht, Pfeffer", "schinken und pfeffer", "Schinken, gekocht, Pfeffer")]
    [InlineData("Salz, Pfeffer", "salz und pfeffer", "Salz, Pfeffer")]
    [InlineData("Knoblauch, gepresst", "", "Knoblauch, gepresst")]
    [InlineData("Walnüsse, grob gehackt", "walnuss", "Walnüsse")]
    [InlineData("Zwiebel, Zucchini", "gemüse allgemein", "Zwiebel, Zucchini")]
    [InlineData("Knoblauch (frisch", "knoblauch", "Knoblauch")]
    public void WordsAt_DropsThePreparationButNoFood(string raw, string canonical, string expected) =>
        Assert.Equal([expected], LeftOutLines.WordsAt([new(raw, canonical, null, null, "seasoning")], [0]));

    [Fact]
    public void WordsAt_KeepsATranslatedItemAsItIs() =>
        Assert.Equal(["Salt, pepper"], LeftOutLines.WordsAt([new("Salt, pepper", "salz", null, null, "seasoning", "Salt, pepper")], [0]));
}
