using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Kitchen mixes and names from the live app's coverage list: each takes the histamine rating of
/// the list entry its label names (docs/knowledge-base/sources.md, TGL, SBI, NAC), and the two
/// mixes that can be a problem get plain starch as the swap.
/// </summary>
public sealed class LiveGapMixesTests
{
    /// <summary>Rows shaped like the list's own entries (the full list stays private, ADR 0016).</summary>
    private const string SighiJson = """
        [
          { "name": "Carrageen (E 407)", "canonical_name": "carrageen", "category": "Other", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Stärke", "canonical_name": "stärke", "category": "Other", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Holunderblütensirup", "canonical_name": "holunderblütensirup", "category": "Beverages", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Mais", "canonical_name": "mais", "category": "Grains", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly SighiProfileRepository Sighi = SighiProfileRepository.LoadFromJsonStrings(SighiJson, "[]");

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(Sighi);

    [Theory]
    [InlineData("tortenguss", "carrageen")]
    [InlineData("tortenguss klar", "carrageen")]
    [InlineData("roter tortenguss", "carrageen")]
    [InlineData("saucenbinder", "stärke")]
    [InlineData("soßenbinder", "stärke")]
    [InlineData("heller sossenbinder", "stärke")]
    [InlineData("holunderblütendolde", "holunderblütensirup")]
    [InlineData("holunderblüten", "holunderblütensirup")]
    [InlineData("nacho", "mais")]
    [InlineData("nachos", "mais")]
    [InlineData("tortilla-chips", "mais")]
    [InlineData("gesalzene nachos", "mais")]
    [InlineData("bio-nachos", "mais")]
    [InlineData("mais-tortillachips", "mais")]
    public void Name_TakesTheListEntryItsLabelNames(string canonical, string key)
    {
        Assert.Equal(key, Sighi.CommonNameKey(canonical));
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, canonical));
    }

    [Theory]
    [InlineData("käse-nachos")]
    [InlineData("käse nachos")]
    [InlineData("käsenachos")]
    [InlineData("bbq-nachos")]
    [InlineData("jalapeño-nachos")]
    [InlineData("sour cream nachos")]
    [InlineData("würzige nachos")]
    [InlineData("paprika-tortillachips")]
    [InlineData("chili tortilla chips")]
    public void FlavouredNachos_StayAHistamineGap(string canonical)
    {
        Assert.Null(Sighi.CommonNameKey(canonical));
        Assert.NotEqual(KnowledgeGap.None, Kb.GapOf(canonical, canonical));
    }

    [Theory]
    [InlineData("nachos", "1 Pck. Nachos, Käse")]
    [InlineData("nachos", "200 g Nachos (Käse)")]
    [InlineData("nachos", "200 g Nachos (BBQ)")]
    [InlineData("nachos", "1,5 Pck. Nachos - Chili")]
    [InlineData("tortilla-chips", "1 Tüte Tortilla-Chips, Paprika")]
    [InlineData("tortilla chips", "1 Tüte Tortilla Chips (Paprika)")]
    public void FlavourBehindTheName_StaysAHistamineGap(string canonical, string raw) =>
        Assert.NotEqual(KnowledgeGap.None, Kb.GapOf(canonical, raw));

    [Theory]
    [InlineData("nachos", "1,5 Pck. Nachos")]
    [InlineData("nachos", "1 Pck. (200 g) Nachos")]
    [InlineData("nachos", "200 g Nachos, gesalzen")]
    [InlineData("tortilla chips", "1 Tüte Tortilla Chips (Mais)")]
    public void AmountsAndPlainWords_AreNoFlavour(string canonical, string raw) =>
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, raw));

    [Theory]
    [InlineData("tortillachip")]
    [InlineData("tortilla chip")]
    [InlineData("tortillachips")]
    public void ACornChip_IsNoWheatTortilla(string canonical) =>
        Assert.Equal(FoodTraits.None, Kb.LookupProfile(canonical, canonical)?.Contains);

    [Theory]
    [InlineData("tortenguss")]
    [InlineData("tortenguss klar")]
    [InlineData("roter tortenguss")]
    public void CakeGlaze_TurnsYellow_WithAStarchGlaze(string canonical)
    {
        var assessment = Score(canonical, new IntoleranceSettings(true, false, true));

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal("Guss aus Speisestärke", assessment.Flags.Single().SuggestedSubstitution?.ToDisplay);
    }

    [Theory]
    [InlineData("saucenbinder")]
    [InlineData("soßenbinder")]
    [InlineData("sossenbinder hell")]
    public void SauceBinder_CarriesALittleLactose_AndStarchFixesIt(string canonical)
    {
        var profile = Kb.LookupProfile(canonical, canonical);

        Assert.Equal(LactoseLoad.Low, profile?.Lactose.Load);
        Assert.Equal(ToleranceClass.WellTolerated, profile?.Histamine.Class);
        var swap = Assert.Single(Kb.FindAll(canonical, canonical, CookingContext.Sauce), s => !s.LabelCheck);
        Assert.Equal("Speisestärke", swap.ToDisplay);
        Assert.True(swap.Fixes!.Lactose);
        Assert.True(swap.Fixes.Traits.HasFlag(FoodTraits.Milk | FoodTraits.Gluten));
    }

    private static RecipeAssessment Score(string canonical, IntoleranceSettings settings) =>
        new RecipeScorer(Kb, Kb).Score(
            [new RecipeIngredient($"1 Pck. {canonical}", canonical, null, StructuralRole.Supporting, CookingContext.Any)], settings);
}
