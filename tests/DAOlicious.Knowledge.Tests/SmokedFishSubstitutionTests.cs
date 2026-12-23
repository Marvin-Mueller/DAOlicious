using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// The histamine list rates smoked fish and tuna as "avoid" and frozen fish as well tolerated, so
/// cooked lines get frozen fish as a swap. Cold lines and dishes named after the fish get none.
/// </summary>
public sealed class SmokedFishSubstitutionTests
{
    /// <summary>Rows shaped like the list's own entries (the full list stays private, ADR 0016).</summary>
    private const string SighiJson = """
        [
          { "name": "Geräucherter Fisch", "canonical_name": "räucherlachs", "category": "Fish", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Thunfisch", "canonical_name": "thunfisch", "category": "Fish", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Makrele", "canonical_name": "makrele", "category": "Fish", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": true },
          { "name": "Hering", "canonical_name": "hering", "category": "Fish", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": true },
          { "name": "Seelachs", "canonical_name": "seelachs", "category": "Fish", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Seeforelle", "canonical_name": "lachsforelle", "category": "Fish", "class": "WellTolerated", "mechanisms": ["HighHistamineContent"], "freshness_dependent": true }
        ]
        """;

    private static readonly KnowledgeBase Kb =
        KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(SighiJson, "[]"));

    private static readonly IntoleranceSettings Histamine = new(true, false, true);

    public static TheoryData<string, string> Names => new()
    {
        { "räucherlachs", "Lachsforelle (tiefgekühlt)" },
        { "rauchlachs", "Lachsforelle (tiefgekühlt)" },
        { "geräucherter lachs", "Lachsforelle (tiefgekühlt)" },
        { "graved lachs", "Lachsforelle (tiefgekühlt)" },
        { "graved-lachs", "Lachsforelle (tiefgekühlt)" },
        { "gravlax", "Lachsforelle (tiefgekühlt)" },
        { "gravad lax", "Lachsforelle (tiefgekühlt)" },
        { "gebeizter lachs", "Lachsforelle (tiefgekühlt)" },
        { "gebeizte forelle", "Forelle (tiefgekühlt)" },
        { "räucherforelle", "Forelle (tiefgekühlt)" },
        { "geräucherte forelle", "Forelle (tiefgekühlt)" },
        { "räucherfisch", "Seelachs (tiefgekühlt)" },
        { "geräucherter fisch", "Seelachs (tiefgekühlt)" },
        { "thunfisch", "Seelachs (tiefgekühlt)" },
        { "thunfisch in öl", "Seelachs (tiefgekühlt)" },
        { "thunfisch im eigenen saft", "Seelachs (tiefgekühlt)" },
        { "thon", "Seelachs (tiefgekühlt)" },
        { "makrele", "Lachsforelle (tiefgekühlt)" },
        { "geräucherte makrele", "Lachsforelle (tiefgekühlt)" },
        { "räuchermakrele", "Lachsforelle (tiefgekühlt)" },
        { "makrelenfilet geräuchert", "Lachsforelle (tiefgekühlt)" },
        { "makrelenfilet in öl", "Lachsforelle (tiefgekühlt)" },
        { "hering", "Lachsforelle (tiefgekühlt)" },
        { "heringsfilet", "Lachsforelle (tiefgekühlt)" },
        { "matjes", "Lachsforelle (tiefgekühlt)" },
        { "matjesfilets", "Lachsforelle (tiefgekühlt)" },
        { "bückling", "Lachsforelle (tiefgekühlt)" },
    };

    [Theory]
    [MemberData(nameof(Names))]
    public void CookedLine_GetsFrozenFish(string canonical, string expected)
    {
        foreach (var context in new[] { CookingContext.Sauce, CookingContext.Baking, CookingContext.Searing })
        {
            var swap = Assert.Single(Kb.FindAll(canonical, canonical, context));
            Assert.Equal(expected, swap.ToDisplay);
            Assert.True(swap.NotWhenDefining);
            Assert.True(swap.Fixes!.Histamine);
            Assert.Equal(FoodTraits.None, swap.Fixes.Traits);
        }
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void ColdOrUnclearLine_GetsNoSwap(string canonical, string unexpected)
    {
        foreach (var context in new[] { CookingContext.RawTopping, CookingContext.Any })
        {
            Assert.DoesNotContain(Kb.FindAll(canonical, canonical, context), s => s.ToDisplay == unexpected);
        }
    }

    [Theory]
    [InlineData("lachs")]
    [InlineData("lachsfilet")]
    [InlineData("forelle")]
    [InlineData("lachsschinken")]
    [InlineData("tintenfisch")]
    [InlineData("fischsauce")]
    [InlineData("heringskönig")]
    [InlineData("heringssalat")]
    [InlineData("buttermakrele")]
    [InlineData("rollmops")]
    public void OtherFish_GetsNoFrozenFish(string canonical) =>
        Assert.DoesNotContain(Kb.FindAll(canonical, canonical, CookingContext.Sauce), s => s.ToDisplay.Contains("tiefgekühlt", StringComparison.Ordinal));

    [Theory]
    [InlineData("räucherlachs", "Lachsforelle (tiefgekühlt)")]
    [InlineData("thunfisch", "Seelachs (tiefgekühlt)")]
    [InlineData("räuchermakrele", "Lachsforelle (tiefgekühlt)")]
    public void SupportingFishInASauce_TurnsYellow(string canonical, string expected)
    {
        var assessment = Score(canonical, StructuralRole.Supporting);

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal(expected, assessment.Flags.Single().SuggestedSubstitution?.ToDisplay);
    }

    [Fact]
    public void FishDefiningTheDish_StaysRed() =>
        Assert.Equal(Verdict.Red, Score("räucherlachs", StructuralRole.Defining).Verdict);

    [Fact]
    public void FishAllergy_IsNotHelpedByTheSwap()
    {
        var settings = Histamine with { Avoid = FoodTraits.Fish };
        var flag = new RecipeScorer(Kb, Kb).Score([Line("thunfisch", StructuralRole.Supporting)], settings).Flags.Single();

        Assert.Null(flag.SuggestedSubstitution);
    }

    private static RecipeIngredient Line(string canonical, StructuralRole role) =>
        new(canonical, canonical, null, role, CookingContext.Sauce);

    private static RecipeAssessment Score(string canonical, StructuralRole role) =>
        new RecipeScorer(Kb, Kb).Score([Line(canonical, role)], Histamine);
}
