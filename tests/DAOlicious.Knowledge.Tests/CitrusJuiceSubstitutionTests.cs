using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Acid without citrus: the histamine list rates lemon and lime as liberators but citric acid
/// (E 330) and spirit vinegar as well tolerated, so lemon and lime juice get both as histamine
/// swaps. Vinegar only for dressings and marinades; wine, cider and balsamic vinegar never.
/// </summary>
public sealed class CitrusJuiceSubstitutionTests
{
    /// <summary>Rows shaped like the list's own entries (the full list stays private, ADR 0016).</summary>
    private const string SighiJson = """
        [
          { "name": "Zitrone", "canonical_name": "zitronensaft", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Limette", "canonical_name": "limettensaft", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": ["OtherBiogenicAmines", "HistamineLiberator"], "freshness_dependent": false },
          { "name": "Citronensäure (E 330)", "canonical_name": "zitronensäure", "category": "Other", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Branntweinessig", "canonical_name": "branntweinessig", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb =
        KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(SighiJson, "[]"));

    [Theory]
    [InlineData("zitronensaft", "Zitronensaft")]
    [InlineData("limettensaft", "Limettensaft")]
    public void CitrusJuice_GetsCitricAcid_Everywhere(string canonical, string text)
    {
        foreach (var context in Enum.GetValues<CookingContext>())
        {
            var swap = Assert.Single(Kb.FindAll(canonical, text, context), s => s.ToDisplay == "Zitronensäure in Wasser");
            Assert.True(swap.Fixes!.Histamine);
            Assert.NotNull(swap.Product);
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

    [Theory]
    [InlineData("zitronensäure", "Zitronensäure in Wasser")]
    [InlineData("branntweinessig", "Branntweinessig")]
    public void Substitute_IsWellTolerated_AndBringsNoTrait(string key, string text)
    {
        var own = Kb.LookupProfile(key, text);

        Assert.NotNull(own);
        Assert.Equal(ToleranceClass.WellTolerated, own.Histamine.Class);
        Assert.Equal(FoodTraits.None, own.Contains | own.MayContain);
    }

    [Fact]
    public void CitrusJuice_ItselfStaysAvoid()
    {
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile("zitronensaft", "Zitronensaft")!.Histamine.Class);
    }
}
