using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>Single pulses in the trait matcher; real lines are in the golden set.</summary>
public class LegumeMatcherTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    [Fact]
    public void EveryLegumeEntry_NamesAKind_OrMayBeAnyPulse()
    {
        Assert.All(
            Matcher.Entries.Where(e => (e.Contains | e.MayContain).HasFlag(FoodTraits.Legumes)),
            e => Assert.True(((e.Contains | e.MayContain) & LegumeKinds.All) != FoodTraits.None, e.Key));
        Assert.All(
            Matcher.Entries.Where(e => ((e.Contains | e.MayContain) & LegumeKinds.All) != FoodTraits.None),
            e => Assert.True((e.Contains | e.MayContain).HasFlag(FoodTraits.Legumes), e.Key));
    }

    [Theory]
    [InlineData("Eintopf ohne Hülsenfrüchte")]
    [InlineData("500 g gemischtes Gemüse (ohne Hülsenfrüchte)")]
    [InlineData("Currypulver ohne Bockshornklee")]
    public void WithoutThem_NoLegumeStays(string line)
    {
        var match = Matcher.Match(string.Empty, line);

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & (FoodTraits.Legumes | LegumeKinds.All));
    }

    [Fact]
    public void WithoutOnePulse_TheOthersStayOpen()
    {
        var match = Matcher.Match(string.Empty, "gemischte Hülsenfrüchte ohne Erbsen");

        Assert.True(match.Contains.HasFlag(FoodTraits.Legumes));
        Assert.Equal(LegumeKinds.Pulses & ~FoodTraits.Pea, match.MayContain & LegumeKinds.All);
    }

    [Fact]
    public void SeveralPulsesInOneLine_AreAllNamed()
    {
        var match = Matcher.Match(string.Empty, "200 g Linsen und Kichererbsen");

        Assert.Equal(FoodTraits.Lentil | FoodTraits.Chickpea, match.Contains & LegumeKinds.All);
        Assert.Equal(FoodTraits.None, match.MayContain & LegumeKinds.All);
    }

    [Fact]
    public void SubstituteThatFixesLegumes_FixesEveryKind()
    {
        const string json = """
            { "entries": [ { "key": "x", "match": "word", "contains": ["Pea"],
              "alternatives": [ { "toDisplay": "y", "fixes": ["Legumes"] } ] } ] }
            """;
        var entry = Assert.Single(TraitMatcher.LoadFromJson(json).Entries);

        Assert.Equal(FoodTraits.Legumes | FoodTraits.Pea, entry.Contains);
        Assert.Equal(FoodTraits.Legumes | LegumeKinds.All, Assert.Single(entry.Alternatives).FixesTraits);
    }
}
