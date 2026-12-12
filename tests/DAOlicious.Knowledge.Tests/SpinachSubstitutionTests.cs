using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// The histamine list rates spinach "avoid" and pak choi and lamb's lettuce well tolerated, so
/// every spinach name gets both as histamine swaps: pak choi first for cooked spinach, lamb's
/// lettuce first for baby and young spinach (mostly eaten raw). Never where spinach defines the dish.
/// </summary>
public sealed class SpinachSubstitutionTests
{
    /// <summary>Rows shaped like the list's own entries (the full list stays private, ADR 0016).</summary>
    private const string SighiJson = """
        [
          { "name": "Spinat", "canonical_name": "spinat", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Blattspinat", "canonical_name": "babyspinat", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Pak Choi", "canonical_name": "pak choi", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Feldsalat", "canonical_name": "feldsalat", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Mangold", "canonical_name": "mangold", "category": "VegetablesMushrooms", "class": "Uncertain", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb =
        KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(SighiJson, "[]"));

    private static readonly IntoleranceSettings Histamine = new(true, false, true);

    [Theory]
    [InlineData("spinat", "Pak Choi")]
    [InlineData("blattspinat", "Pak Choi")]
    [InlineData("spinatblätter", "Pak Choi")]
    [InlineData("babyspinat", "Feldsalat")]
    [InlineData("jungspinat", "Feldsalat")]
    public void Spinach_GetsPakChoiAndLambsLettuce(string canonical, string first)
    {
        var swaps = Kb.FindAll(canonical, canonical, CookingContext.Any);

        Assert.Equal(first, swaps[0].ToDisplay);
        foreach (var display in (string[])["Pak Choi", "Feldsalat"])
        {
            var swap = Assert.Single(swaps, s => s.ToDisplay == display);
            Assert.True(swap.Fixes!.Histamine);
            Assert.True(swap.NotWhenDefining);
            Assert.Equal(SubstitutionQuality.Noticeable, swap.Quality);
        }
        Assert.DoesNotContain(swaps, s => s.ToDisplay.Contains("Mangold", StringComparison.Ordinal));
    }

    [Fact]
    public void SpinachInAFilling_TurnsYellow_WithPakChoi()
    {
        var assessment = Score(Line("300 g Spinat", "spinat", StructuralRole.Supporting));

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal("Pak Choi", assessment.Flags.Single().SuggestedSubstitution?.ToDisplay);
    }

    [Fact]
    public void BabySpinachInASalad_SuggestsLambsLettuce()
    {
        var assessment = Score(Line("50 g Babyspinat", "babyspinat", StructuralRole.Supporting));

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal("Feldsalat", assessment.Flags.Single().SuggestedSubstitution?.ToDisplay);
    }

    [Fact]
    public void SpinachDefiningTheDish_KeepsNoSwap()
    {
        var flag = Score(Line("500 g Spinat", "spinat", StructuralRole.Defining)).Flags.Single();

        Assert.Null(flag.SuggestedSubstitution);
        Assert.DoesNotContain(flag.Alternatives!, s => s.ToDisplay is "Pak Choi" or "Feldsalat");
    }

    private static RecipeIngredient Line(string raw, string canonical, StructuralRole role) =>
        new(raw, canonical, null, role, CookingContext.Any);

    private static RecipeAssessment Score(RecipeIngredient ingredient) =>
        new RecipeScorer(Kb, Kb).Score([ingredient], Histamine);
}
