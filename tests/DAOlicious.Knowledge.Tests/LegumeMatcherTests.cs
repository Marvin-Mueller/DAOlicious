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

    [Theory]
    [InlineData("Kicher-Erbsen")]
    [InlineData("Kicher Erbsen")]
    [InlineData("Kicher - Erbsen")]
    [InlineData("Kicher\u2011Erbsen, gekocht")]
    [InlineData("Eintopf mit Kicher-Erbsen")]
    [InlineData("Kicher- erbsen (30%)")]
    [InlineData("Ki- chererbsen")]
    [InlineData("1 Dose Kicherbsen")]
    [InlineData("Kicherbsenmehl")]
    [InlineData("Chichererbse")]
    [InlineData("250 g Chichererbsli")]
    [InlineData("Kichererbsli")]
    public void ChickpeaInAnotherSpelling_IsNoPea(string line)
    {
        Assert.Equal(FoodTraits.Chickpea, AnyKindOf(line));
        Assert.Equal(FoodTraits.Chickpea, Matcher.Match(line, line).Contains & LegumeKinds.All);
    }

    [Theory]
    [InlineData("Soja-Bohnen", FoodTraits.None)]
    [InlineData("Soja Bohnen", FoodTraits.None)]
    [InlineData("Soja- bohnen", FoodTraits.None)]
    [InlineData("Soja, Bohnen", FoodTraits.Bean)]
    [InlineData("Soja - Bohnen", FoodTraits.Bean)]
    [InlineData("Soja-Bohnensprossen", FoodTraits.Bean)]
    public void SoybeanInTwoParts_IsNoBean_ButTwoFoodsStay(string line, FoodTraits kinds)
    {
        Assert.True(Matcher.Match(string.Empty, line).Contains.HasFlag(FoodTraits.Soy));
        Assert.Equal(kinds, AnyKindOf(line));
    }

    [Theory]
    [InlineData("Kichererbsen-Dal", FoodTraits.Chickpea)]
    [InlineData("Kicher-Erbsen-Dahl", FoodTraits.Chickpea)]
    [InlineData("Mungbohnen Dal", FoodTraits.Bean)]
    [InlineData("Rote-Linsen-Dal", FoodTraits.Lentil)]
    [InlineData("Channa Dal", FoodTraits.Chickpea)]
    [InlineData("Tur-Dal", LegumeKinds.Pulses)]
    [InlineData("Arhar Daal", LegumeKinds.Pulses)]
    // Two foods, or a vegetable in the dal: the lentils stay.
    [InlineData("Kichererbsen, Dal", LegumeKinds.Pulses)]
    [InlineData("Kichererbsen (Dal)", LegumeKinds.Pulses)]
    [InlineData("Dal mit Kichererbsen", LegumeKinds.Pulses)]
    [InlineData("Zuckerschoten-Dal", LegumeKinds.Pulses)]
    [InlineData("Linsenhummus", FoodTraits.Lentil | FoodTraits.Chickpea)]
    [InlineData("Kichererbsen-Falafel", FoodTraits.Chickpea | FoodTraits.Bean)]
    public void DishNamedAfterAPulse_IsMadeOfIt(string line, FoodTraits kinds)
    {
        Assert.Equal(kinds, AnyKindOf(line));
        var match = Matcher.Match(line, line);
        Assert.Equal(kinds, (match.Contains | match.MayContain) & LegumeKinds.All);
    }

    [Theory]
    [InlineData("Kichererbsen, Dal")]
    [InlineData("Dal mit Kichererbsen")]
    [InlineData("Zuckerschoten-Dal")]
    public void DalNextToAnotherPulse_KeepsItsLentils(string line) =>
        Assert.True(Matcher.Match(line, line).Contains.HasFlag(FoodTraits.Lentil));

    [Fact]
    public void LentilHummus_ContainsLentils_AndMayContainChickpeas()
    {
        var match = Matcher.Match(string.Empty, "Linsenhummus");

        Assert.Equal(FoodTraits.Lentil, match.Contains & LegumeKinds.All);
        Assert.Equal(FoodTraits.Chickpea, match.MayContain & LegumeKinds.All);
    }

    private static FoodTraits AnyKindOf(string line)
    {
        var match = Matcher.Match(string.Empty, line);
        return (match.Contains | match.MayContain) & LegumeKinds.All;
    }
}
