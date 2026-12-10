using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Garam masala and nori get histamine swaps only where the list backs every part: a blend of
/// coriander seed, cardamom, cinnamon and clove (all well tolerated) instead of the pepper and
/// cumin based mix, and cucumber strips instead of nori for rolls.
/// </summary>
public sealed class SpiceAndNoriSubstitutionTests
{
    private const string Blend = "Koriander, Kardamom, Zimt und Nelken";

    /// <summary>Rows shaped like the list's own entries (the full list stays private, ADR 0016).</summary>
    private const string SighiJson = """
        [
          { "name": "Scharfe Gewürze", "canonical_name": "scharfe gewürze", "category": "Spices", "class": "Avoid", "mechanisms": ["GutPermeability"], "freshness_dependent": false },
          { "name": "Koriander", "canonical_name": "koriander", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Kardamom", "canonical_name": "kardamom", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Zimt", "canonical_name": "zimt", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Gewürznelken", "canonical_name": "gewürznelken", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Muskatnuss", "canonical_name": "muskatnuss", "category": "Spices", "class": "Uncertain", "mechanisms": [], "freshness_dependent": false },
          { "name": "Nori-Algen", "canonical_name": "nori-algen", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Gurke", "canonical_name": "salatgurke", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb =
        KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(SighiJson, "[]"));

    [Fact]
    public void GaramMasala_GetsTheBlend_ThatFixesHistamine()
    {
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile("garam masala", "Garam Masala")!.Histamine.Class);
        foreach (var context in Enum.GetValues<CookingContext>())
        {
            var swap = Assert.Single(Kb.FindAll("garam masala", "Garam Masala", context), s => s.ToDisplay == Blend);
            Assert.True(swap.Fixes!.Histamine);
        }
    }

    [Fact]
    public void Blend_RatesEveryPart_AndKeepsTheirTraits()
    {
        var key = Kb.FindAll("garam masala", "Garam Masala", CookingContext.Any).Single(s => s.ToDisplay == Blend).Fixes!.SubstituteKey!;
        var own = Kb.LookupProfile(key, Blend);

        Assert.NotNull(own);
        Assert.Equal(ToleranceClass.WellTolerated, own.Histamine.Class);
        Assert.True(own.Contains.HasFlag(FoodTraits.Salicylates), "cinnamon keeps its salicylates");
        Assert.True(own.Contains.HasFlag(FoodTraits.MugwortPollenFoods), "coriander keeps its mugwort cross-reaction");
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(key, Blend));
    }

    [Theory]
    [InlineData("nori", "2 Blatt Nori")]
    [InlineData("noriblatt", "1 Noriblatt")]
    [InlineData("noriblätter", "4 Noriblätter")]
    [InlineData("nori-algen", "Nori-Algen")]
    public void Nori_GetsCucumberStrips(string canonical, string text)
    {
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(canonical, text)!.Histamine.Class);
        var swap = Assert.Single(Kb.FindAll(canonical, text, CookingContext.Any), s => s.ToDisplay == "Salatgurke (in Streifen)");
        Assert.True(swap.Fixes!.Histamine);
        var own = Kb.LookupProfile(swap.Fixes.SubstituteKey!, swap.ToDisplay);
        Assert.Equal(ToleranceClass.WellTolerated, own!.Histamine.Class);
    }
}
