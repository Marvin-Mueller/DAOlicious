using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// The histamine list rates rocket "avoid" and lamb's lettuce well tolerated, so every rocket
/// name gets lamb's lettuce as the raw leaf. Never where rocket defines the dish.
/// </summary>
public sealed class RocketSubstitutionTests
{
    /// <summary>Rows shaped like the list's own entries (the full list stays private, ADR 0016).</summary>
    private const string SighiJson = """
        [
          { "name": "Rucola", "canonical_name": "rucola", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Feldsalat", "canonical_name": "feldsalat", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb =
        KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(SighiJson, "[]"));

    private static readonly IntoleranceSettings Histamine = new(true, false, true);

    [Theory]
    [InlineData("rucola")]
    [InlineData("rauke")]
    [InlineData("rucolasalat")]
    [InlineData("rukola")]
    [InlineData("wilder rucola")]
    [InlineData("wilde rauke")]
    [InlineData("rucolablätter")]
    public void Rocket_GetsLambsLettuce(string canonical)
    {
        var swap = Assert.Single(Kb.FindAll(canonical, canonical, CookingContext.Any));

        Assert.Equal("Feldsalat", swap.ToDisplay);
        Assert.True(swap.Fixes!.Histamine);
        Assert.True(swap.NotWhenDefining);
        Assert.Equal(SubstitutionQuality.Noticeable, swap.Quality);
    }

    [Theory]
    [InlineData("rucola")]
    [InlineData("wilder rucola")]
    [InlineData("rucolablätter")]
    public void RocketOnAPizza_TurnsYellow_WithLambsLettuce(string canonical)
    {
        var assessment = Score(canonical, StructuralRole.Supporting);

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal("Feldsalat", assessment.Flags.Single().SuggestedSubstitution?.ToDisplay);
    }

    [Fact]
    public void RocketDefiningTheDish_KeepsNoSwap()
    {
        var assessment = Score("rucola", StructuralRole.Defining);

        Assert.Equal(Verdict.Red, assessment.Verdict);
        Assert.Null(assessment.Flags.Single().SuggestedSubstitution);
    }

    private static RecipeAssessment Score(string canonical, StructuralRole role) =>
        new RecipeScorer(Kb, Kb).Score(
            [new RecipeIngredient($"50 g {canonical}", canonical, null, role, CookingContext.Any)], Histamine);
}
