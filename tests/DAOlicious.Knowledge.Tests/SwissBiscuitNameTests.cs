using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// "Plätzchen" and Leckerli (backlog swiss-biscuit-names): both were unknown, and a food in front of them
/// ("Mandelplätzchen") made the line look checked without its wheat.
/// </summary>
public class SwissBiscuitNameTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    [Theory]
    [InlineData("Plätzchen", "Glutenfreie Plätzchen")]
    [InlineData("Mandelplätzchen", "Glutenfreie Plätzchen")]
    [InlineData("Butterplätzchen", "Glutenfreie Butterkekse")]
    public void GlutenAvoider_GetsAGlutenFreeSwap(string ingredient, string expected)
    {
        var settings = new IntoleranceSettings(false, false, true) with { Avoid = FoodTraits.Gluten };
        var line = new RecipeIngredient("200 g " + ingredient, ingredient, null, StructuralRole.Supporting, CookingContext.Any);
        var assessment = new RecipeScorer(Kb, Kb).Score([line], settings);

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal(expected, VerdictRule.ChooseSubstitution(assessment.Flags.Single(), [settings])?.ToDisplay);
    }

    [Theory]
    [InlineData("Leckerli")]
    [InlineData("Läckerli")]
    [InlineData("Laeckerli")]
    [InlineData("Leckerly")]
    [InlineData("Leckerlis")]
    [InlineData("Basler Leckerli")]
    [InlineData("Basler-Läckerli")]
    [InlineData("Baslerleckerli")]
    public void EverySpellingOfBaslerLeckerli_IsTheSameCheckedFood(string name)
    {
        var expected = Matcher.Match("leckerli", string.Empty);
        var match = Matcher.Match(name, "200 g " + name);

        Assert.Equal((expected.Contains, expected.MayContain), (match.Contains, match.MayContain));
        Assert.True(match.Contains.HasFlag(FoodTraits.Gluten | FoodTraits.Almond | FoodTraits.Honey));
        Assert.False(match.OpenFilling);
    }

    [Theory]
    [InlineData("Haselnussleckerli")]
    [InlineData("Haselnuss-Läckerli")]
    [InlineData("Berner Haselnuss Leckerli")]
    public void HazelnutLeckerli_AreBoundWithEggNotFlour(string name)
    {
        var match = Matcher.Match(name, name);

        Assert.True(match.Contains.HasFlag(FoodTraits.Hazelnut | FoodTraits.Egg));
        Assert.False(match.Contains.HasFlag(FoodTraits.Gluten));
        Assert.True(match.MayContain.HasFlag(FoodTraits.Gluten | FoodTraits.Wheat));
    }

    [Theory]
    [InlineData("Haselnuss, Leckerli")]
    [InlineData("Haselnuss - Leckerli")]
    [InlineData("Haselnuss – Leckerli")]
    public void ACommaOrASpacedDash_KeepsHazelnutAndLeckerliApart(string line)
    {
        var match = Matcher.Match(line, line);

        Assert.True(match.Contains.HasFlag(FoodTraits.Hazelnut | FoodTraits.Gluten));
        Assert.False(match.Contains.HasFlag(FoodTraits.Egg));
    }

    [Theory]
    [InlineData("Kartoffelplätzchen", true)]
    [InlineData("Kartoffel-Plätzchen", true)]
    [InlineData("Süßkartoffelplätzchen", false)]
    public void PotatoPatties_AreNoBiscuits(string name, bool nightshade)
    {
        var match = Matcher.Match(name, name);

        Assert.Equal(nightshade, match.Contains.HasFlag(FoodTraits.Nightshades));
        Assert.False(match.Contains.HasFlag(FoodTraits.Gluten));
        Assert.True(match.MayContain.HasFlag(FoodTraits.Gluten | FoodTraits.Egg));
    }

    [Theory]
    [InlineData("Zürcher Leckerli")]
    [InlineData("Züri-Läckerli")]
    public void ZurichLeckerli_AreAlmondPasteNotDough(string name)
    {
        var match = Matcher.Match(name, name);

        Assert.True(match.Contains.HasFlag(FoodTraits.Almond));
        Assert.False(match.Contains.HasFlag(FoodTraits.Gluten));
        Assert.True(match.MayContain.HasFlag(FoodTraits.Gluten | FoodTraits.Honey));
    }

    [Theory]
    [InlineData("Fischplätzchen", FoodTraits.Fish)]
    [InlineData("Fisch-Plätzchen", FoodTraits.Fish)]
    [InlineData("Hackplätzchen", FoodTraits.Meat)]
    [InlineData("Linsen Plätzchen", FoodTraits.Legumes)]
    public void SavouryPatties_KeepTheirFoodAndGetNoBiscuitSwap(string name, FoodTraits food)
    {
        var match = Matcher.Match(name, name);
        var line = new RecipeIngredient("4 " + name, name, null, StructuralRole.Supporting, CookingContext.Any);
        var flags = new RecipeScorer(Kb, Kb).Score([line], IntoleranceSettings.Default with { Avoid = FoodTraits.Gluten }).Flags;

        Assert.True(match.Contains.HasFlag(food | FoodTraits.Gluten));
        Assert.False(match.MayContain.HasFlag(FoodTraits.TreeNuts));
        Assert.DoesNotContain(flags, f => f.SuggestedSubstitution?.ToDisplay.Contains("Plätzchen", StringComparison.Ordinal) == true);
    }

    [Theory]
    [InlineData("Kartoffelplätzchen")]
    [InlineData("Kartoffel Plätzchen")]
    [InlineData("Reibe-Plätzchen")]
    public void NightshadeAvoider_GetsSweetPotatoPatties(string name)
    {
        var settings = new IntoleranceSettings(false, false, true) with { Avoid = FoodTraits.Nightshades };
        var line = new RecipeIngredient("8 " + name, name, null, StructuralRole.Defining, CookingContext.Any);
        var assessment = new RecipeScorer(Kb, Kb).Score([line], settings);

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal("Süsskartoffelplätzchen", VerdictRule.ChooseSubstitution(assessment.Flags.Single(), [settings])?.ToDisplay);
    }

    [Theory]
    [InlineData("Plätzchengewürz")]
    [InlineData("Plätzchen-Gewürz")]
    public void BiscuitSpice_IsNoBiscuit(string name)
    {
        var match = Matcher.Match(name, name);

        Assert.Equal(FoodTraits.Salicylates, match.Contains);
        Assert.False(match.MayContain.HasFlag(FoodTraits.Gluten));
    }
}
