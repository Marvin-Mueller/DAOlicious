using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Gherkins, cornichons, salted and mustard pickles ("avoid" on the histamine list) get diced
/// fresh cucumber with spirit vinegar (both well tolerated) in salads and sauces, never where
/// the pickle defines the dish.
/// </summary>
public sealed class PickleSubstitutionTests
{
    private const string Swap = "Frische Gurke mit Branntweinessig";

    /// <summary>Rows shaped like the list's own entries (the full list stays private, ADR 0016).</summary>
    private const string SighiJson = """
        [
          { "name": "Essiggurke", "canonical_name": "essiggurke", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Essiggurke", "canonical_name": "gewürzgurke", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Essiggurke", "canonical_name": "cornichon", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Essiggurke", "canonical_name": "salzgurke", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Essiggurke", "canonical_name": "senfgurke", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Essiggurke", "canonical_name": "saure gurken", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Gurke", "canonical_name": "salatgurke", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Branntweinessig", "canonical_name": "branntweinessig", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb =
        KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(SighiJson, "[]"));

    [Theory]
    [InlineData("essiggurke", "2 Essiggurken")]
    [InlineData("gewürzgurke", "3 Gewürzgurken")]
    [InlineData("cornichon", "100 g Cornichons")]
    [InlineData("salzgurke", "1 Salzgurke")]
    [InlineData("senfgurke", "2 Senfgurken")]
    [InlineData("saure gurken", "saure Gurken")]
    public void Pickle_GetsFreshCucumber_NotWhereItDefinesTheDish(string canonical, string text)
    {
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(canonical, text)!.Histamine.Class);
        var swap = Assert.Single(Kb.FindAll(canonical, text, CookingContext.Any), s => s.ToDisplay == Swap);
        Assert.True(swap.Fixes!.Histamine);
        Assert.True(swap.NotWhenDefining);
    }

    [Fact]
    public void Swap_RatesBothParts_AsWellTolerated()
    {
        var key = Kb.FindAll("essiggurke", "Essiggurke", CookingContext.Any).Single(s => s.ToDisplay == Swap).Fixes!.SubstituteKey!;
        var own = Kb.LookupProfile(key, Swap);

        Assert.NotNull(own);
        Assert.Equal(ToleranceClass.WellTolerated, own.Histamine.Class);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(key, Swap));
    }
}
