using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Compound and spelling variants inherit the swaps of their main entry: the curated
/// substitutions.json entries through the head of the compound or "alternativesOf", the
/// trait alternatives through "alternativesOf" (swap-word-variants).
/// </summary>
public class WordVariantSwapTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    private static List<string> Displays(string canonical, CookingContext context = CookingContext.Any) =>
        [.. Kb.FindAll(canonical, canonical, context).Select(s => s.ToDisplay)];

    [Theory]
    [InlineData("magerquark", "Laktosefreier Quark")]
    [InlineData("speisequark", "Laktosefreier Quark")]
    [InlineData("naturjoghurt", "Laktosefreier Joghurt")]
    [InlineData("jogurt", "Laktosefreier Joghurt")]
    [InlineData("jogurt", "Sojajoghurt (natur)")]
    [InlineData("huettenkaese", "Laktosefreier Hüttenkäse")]
    public void Variant_GetsTheSwapOfItsMainEntry(string canonical, string expected) =>
        Assert.Contains(expected, Displays(canonical));

    [Fact]
    public void InheritedSwap_IsTheVariantsOwn()
    {
        var swap = Kb.FindAll("magerquark", "250 g Magerquark", CookingContext.Any)
            .First(s => s.ToDisplay == "Laktosefreier Quark");

        Assert.Equal("magerquark", swap.FromCanonical);
        Assert.Equal(SubstitutionQuality.Equivalent, swap.Quality);
        Assert.False(swap.Fixes!.Histamine);
        Assert.True(swap.Fixes.Lactose);
    }

    [Fact]
    public void LactoseFreeQuark_ComesFirstForMagerquark() =>
        Assert.Equal("Laktosefreier Quark", Displays("magerquark")[0]);

    [Theory]
    [InlineData("vollei")]
    [InlineData("huehnerei")]
    [InlineData("hühnerei")]
    [InlineData("eier")]
    [InlineData("ei")]
    public void EggVariants_GetTheBakingSwapsOfEgg(string canonical)
    {
        var swaps = Kb.FindAll(canonical, canonical, CookingContext.Baking);

        Assert.Equal(
            ["Gemahlene Leinsamen mit Wasser", "Aquafaba (Kichererbsenwasser)", "Apfelmus (ungesüsst)"],
            swaps.Select(s => s.ToDisplay));
        Assert.All(swaps, s => Assert.True(s.NotWhenDefining));
        Assert.All(swaps, s => Assert.NotEmpty(s.Units));
    }

    [Fact]
    public void EggVariants_StillGetNoSwapOutsideBaking() =>
        Assert.Empty(Displays("vollei", CookingContext.Sauce));

    [Fact]
    public void AlternativesOf_AppendsTheMainEntrysAlternatives()
    {
        const string json = """
            { "entries": [
              { "key": "ei", "match": "word", "contains": ["Egg"],
                "alternatives": [ { "toDisplay": "Leinsamen", "context": "Baking", "fixes": ["Egg"] } ] },
              { "key": "vollei", "match": "part", "contains": ["Egg"], "alternativesOf": "Ei",
                "alternatives": [ { "toDisplay": "Eigen", "context": "Any", "fixes": ["Egg"] } ] }
            ] }
            """;

        var vollei = TraitMatcher.LoadFromJson(json).Entries.Single(e => e.Key == "vollei");

        Assert.Equal(["Eigen", "Leinsamen"], vollei.Alternatives.Select(a => a.ToDisplay));
        Assert.Equal("ei", vollei.AlternativesOf);
    }

    [Theory]
    [InlineData("""{ "entries": [ { "key": "vollei", "match": "part", "alternativesOf": "ei" } ] }""")]
    [InlineData("""
        { "entries": [
          { "key": "ei", "match": "word" },
          { "key": "eier", "match": "prefix", "alternativesOf": "ei" },
          { "key": "vollei", "match": "part", "alternativesOf": "eier" }
        ] }
        """)]
    [InlineData("""
        { "entries": [
          { "key": "ei", "match": "word" },
          { "key": "ei", "match": "part" },
          { "key": "vollei", "match": "part", "alternativesOf": "ei" }
        ] }
        """)]
    public void AlternativesOf_FailsFastOnUnknownOrChainedMainEntry(string json) =>
        Assert.Throws<InvalidOperationException>(() => TraitMatcher.LoadFromJson(json));

    [Fact]
    public void AnotherIngredientOfTheLine_LendsNoSwap()
    {
        var swaps = Kb.FindAll("sahne", "200 g Sahne oder Joghurt", CookingContext.Any).Select(s => s.ToDisplay).ToList();

        Assert.Contains("Laktosefreie Sahne", swaps);
        Assert.DoesNotContain("Laktosefreier Joghurt", swaps);
    }

    [Theory]
    [InlineData("haferjoghurt", "Laktosefreier Joghurt")]
    [InlineData("sojaquark", "Laktosefreier Quark")]
    [InlineData("kokosquark", "Laktosefreier Quark")]
    public void PlantVariant_GetsNoDairySwap(string canonical, string dairy) =>
        Assert.DoesNotContain(dairy, Displays(canonical));

    [Fact]
    public void OwnCuratedSwap_KeepsTheLeadOverTheMainEntrys()
    {
        var swaps = Displays("rohmilch");

        Assert.Equal("Laktosefreie (pasteurisierte) Milch", swaps[0]);
        Assert.DoesNotContain("Laktosefreie Milch", swaps);
    }

    [Fact]
    public void EggInGrams_GetsTheSwapInItsOwnUnit()
    {
        var flax = Kb.FindAll("vollei", "100 g Vollei", CookingContext.Baking).First(s => s.ToDisplay == "Gemahlene Leinsamen mit Wasser");

        Assert.Contains(flax.Units, u => u.From.Contains("g"));
    }
}
