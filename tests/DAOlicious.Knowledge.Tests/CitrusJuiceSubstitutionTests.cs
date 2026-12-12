using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Acid without citrus: the histamine list rates lemon and lime as liberators but spirit vinegar
/// as well tolerated, so lemon and lime juice get it as a histamine swap in dressings and
/// marinades. Wine, cider and balsamic vinegar never; citric acid (E 330) neither, the list rates
/// it 1, "controversial" (docs/product/rejected.md). Drizzled on top, sumac gives the sourness dry.
/// </summary>
public sealed class CitrusJuiceSubstitutionTests
{
    /// <summary>Rows shaped like the list's own entries (the full list stays private, ADR 0016).</summary>
    private const string SighiJson = """
        [
          { "name": "Zitrone", "canonical_name": "zitronensaft", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Limette", "canonical_name": "limettensaft", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": ["OtherBiogenicAmines", "HistamineLiberator"], "freshness_dependent": false },
          { "name": "Citronensäure (E 330)", "canonical_name": "zitronensäure", "category": "Other", "class": "Uncertain", "mechanisms": [], "freshness_dependent": false },
          { "name": "Branntweinessig", "canonical_name": "branntweinessig", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Gerber-Sumach", "canonical_name": "sumach", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb =
        KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(SighiJson, "[]"));

    [Theory]
    [InlineData("zitronensaft", "Zitronensaft")]
    [InlineData("limettensaft", "Limettensaft")]
    public void CitrusJuice_NeverGetsCitricAcid(string canonical, string text)
    {
        foreach (var context in Enum.GetValues<CookingContext>())
        {
            Assert.DoesNotContain(Kb.FindAll(canonical, text, context), s => s.ToDisplay.Contains("säure", StringComparison.OrdinalIgnoreCase));
        }
    }

    [Theory]
    [InlineData("zitronensaft", "Zitronensaft")]
    [InlineData("limettensaft", "Limettensaft")]
    public void CitrusJuice_GetsSpiritVinegar_OnlyInDressingsAndMarinades(string canonical, string text)
    {
        var swap = Assert.Single(Kb.FindAll(canonical, text, CookingContext.Sauce), s => s.ToDisplay == "Branntweinessig");
        Assert.True(swap.Fixes!.Histamine);
        Assert.DoesNotContain(Kb.FindAll(canonical, text, CookingContext.Baking), s => s.ToDisplay == "Branntweinessig");
        Assert.DoesNotContain(Kb.FindAll(canonical, text, CookingContext.Sauce), s => s.ToDisplay.Contains("weinessig", StringComparison.OrdinalIgnoreCase) && s.ToDisplay != "Branntweinessig");
    }

    [Fact]
    public void SpiritVinegar_IsWellTolerated_AndBringsNoTrait()
    {
        var own = Kb.LookupProfile("branntweinessig", "Branntweinessig");

        Assert.NotNull(own);
        Assert.Equal(ToleranceClass.WellTolerated, own.Histamine.Class);
        Assert.Equal(FoodTraits.None, own.Contains | own.MayContain);
    }

    [Fact]
    public void CitrusJuice_ItselfStaysAvoid()
    {
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile("zitronensaft", "Zitronensaft")!.Histamine.Class);
    }

    [Theory]
    [InlineData("zitronensaft", "Zitronensaft zum Beträufeln")]
    [InlineData("limettensaft", "Limettensaft")]
    public void CitrusJuice_GetsSumac_OnlyOnTop(string canonical, string text)
    {
        var swap = Assert.Single(Kb.FindAll(canonical, text, CookingContext.RawTopping), s => s.ToDisplay == "Sumach");
        Assert.True(swap.Fixes!.Histamine);
        Assert.Contains("Cashew", swap.Note, StringComparison.Ordinal);
        Assert.DoesNotContain(Kb.FindAll(canonical, text, CookingContext.Sauce), s => s.ToDisplay == "Sumach");
        Assert.DoesNotContain(Kb.FindAll(canonical, text, CookingContext.Baking), s => s.ToDisplay == "Sumach");
    }

    [Theory]
    [InlineData("sumach", "1 TL Sumach")]
    [InlineData("sumak", "Sumak")]
    public void Sumac_IsCheckedForAllergens_AndBringsNoTrait(string canonical, string text)
    {
        Assert.Equal(KnowledgeGap.None, Kb.GapOf("sumach", text));
        var own = Kb.LookupProfile(canonical, text);

        Assert.NotNull(own);
        Assert.Equal(FoodTraits.None, own.Contains | own.MayContain);
    }
}
