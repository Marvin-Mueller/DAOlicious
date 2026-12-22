using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Carmine (E 120) is made from scale insects: no diet without meat includes it, but it is
/// neither meat nor a crustacean (docs/knowledge-base/sources.md, KAR).
/// </summary>
public sealed class CarmineTests
{
    private const string SighiJson = """
        [
          { "name": "Farbe", "canonical_name": "karmin", "category": "Other", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(SighiJson, "[]"));

    private static readonly IntoleranceSettings Nothing = new(false, false, true);

    [Theory]
    [InlineData("karmin", "Karmin")]
    [InlineData("echtes karmin", "Farbstoff: Echtes Karmin")]
    [InlineData("e120", "Farbstoff E 120")]
    [InlineData("cochenille", "Cochenille")]
    public void Carmine_IsAnInsectProduct_AndNothingElse(string canonical, string raw) =>
        Assert.Equal(FoodTraits.Insects, Kb.LookupProfile(canonical, raw)?.Contains);

    [Theory]
    [InlineData("e124")]
    [InlineData("cochenillerot a")]
    [InlineData("cochenille rot a")]
    [InlineData("cochineal red a")]
    [InlineData("e132")]
    [InlineData("indigokarmin")]
    public void SyntheticColours_ThatBorrowTheName_AreNoInsectProduct(string canonical)
    {
        var profile = Kb.LookupProfile(canonical, canonical);

        Assert.Equal(FoodTraits.None, (profile?.Contains | profile?.MayContain) ?? FoodTraits.None);
    }

    [Theory]
    [InlineData(Diet.Pescetarian)]
    [InlineData(Diet.Vegetarian)]
    [InlineData(Diet.Vegan)]
    public void Carmine_TurnsYellow_ForEveryMeatFreeDiet_WithBeetrootJuice(Diet diet)
    {
        var assessment = Score("karmin", Nothing with { Diet = diet });

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal("Rote-Bete-Saft", assessment.Flags.Single().SuggestedSubstitution?.ToDisplay);
    }

    [Theory]
    [InlineData(FoodTraits.Crustaceans)]
    [InlineData(FoodTraits.MammalMeat)]
    public void Carmine_StaysGreen_ForACrustaceanOrRedMeatAllergy(FoodTraits avoid) =>
        Assert.Equal(Verdict.Green, Score("karmin", Nothing with { Avoid = avoid }).Verdict);

    [Theory]
    [InlineData("roter tortenguss")]
    [InlineData("tortenguss rot")]
    [InlineData("erdbeertortenguss")]
    public void RedGlaze_IsSwappedForClearGlaze(string canonical)
    {
        var assessment = Score(canonical, Nothing with { Diet = Diet.Vegetarian });

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal("Klarer Tortenguss", assessment.Flags.Single().SuggestedSubstitution?.ToDisplay);
    }

    [Theory]
    [InlineData("rote lebensmittelfarbe")]
    [InlineData("pinke lebensmittelfarbe")]
    [InlineData("lebensmittelfarbstoff rot")]
    public void RedFoodColour_AsksToCheckTheLabel(string canonical)
    {
        var assessment = Score(canonical, Nothing with { Diet = Diet.Vegetarian });

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.True(assessment.Flags.Single().SuggestedSubstitution?.LabelCheck);
    }

    [Theory]
    [InlineData("tortenguss")]
    [InlineData("tortenguss klar")]
    public void ClearGlaze_StaysGreenForVegans(string canonical) =>
        Assert.Equal(Verdict.Green, Score(canonical, Nothing with { Diet = Diet.Vegan }).Verdict);

    private static RecipeAssessment Score(string canonical, IntoleranceSettings settings) =>
        new RecipeScorer(Kb, Kb).Score(
            [new RecipeIngredient($"1 Pck. {canonical}", canonical, null, StructuralRole.Supporting, CookingContext.Any)], settings);
}
