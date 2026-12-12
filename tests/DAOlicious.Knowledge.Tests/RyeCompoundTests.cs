using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Rye, barley and oat compounds with word parts in between (rye-compound-wheat): the grain
/// settles the generic "brot" or "mehl", so they do not read as wheat; a mixed bread stays wheat.
/// </summary>
public class RyeCompoundTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    [Theory]
    [InlineData("500 g Roggenvollkornmehl")]
    [InlineData("200 g Roggen-Vollkornmehl")]
    [InlineData("100 g Hafervollkornmehl")]
    [InlineData("100 g Gerstenvollkornmehl")]
    [InlineData("200 g Roggen-Mehl")]
    [InlineData("200 g Roggen-Feinschrotmehl")]
    public void GrainFlourWithPartsInBetween_IsNoWheat(string line)
    {
        var match = Matcher.Match(string.Empty, line);
        Assert.True(match.Contains.HasFlag(FoodTraits.Gluten), line);
        Assert.False(match.Contains.HasFlag(FoodTraits.Wheat), line);
        Assert.False(match.MayContain.HasFlag(FoodTraits.Wheat), line);
    }

    [Theory]
    [InlineData("4 Scheiben Roggenvollkornbrot")]
    [InlineData("2 Scheiben Roggen-Sauerteigbrot")]
    public void RyeBreadWithPartsInBetween_MayHoldWheat(string line)
    {
        var match = Matcher.Match(string.Empty, line);
        Assert.False(match.Contains.HasFlag(FoodTraits.Wheat), line);
        Assert.True(match.MayContain.HasFlag(FoodTraits.Wheat), line);
    }

    [Theory]
    [InlineData("1 Roggenmischbrot")]
    [InlineData("300 g Weizenvollkornmehl")]
    [InlineData("4 Scheiben Vollkornbrot")]
    [InlineData("Haferflocken und Mehl")]
    [InlineData("Roggen, Mehl")]
    [InlineData("100 g Hafer, Mehl")]
    [InlineData("Roggen Mehl")]
    [InlineData("200 g Roggen-Weißmehl")]
    [InlineData("200 g Weissmehl")]
    [InlineData("200 g Roggen-Emmermehl")]
    [InlineData("200 g Roggenmischmehl")]
    [InlineData("200 g Hafer-Mischmehl")]
    [InlineData("200 g Roggen-Spelzmehl")]
    [InlineData("200 g Roggen-Durummehl")]
    [InlineData("1 Roggenweißbrot")]
    public void WithoutAGrainRightBefore_StaysWheat(string line)
    {
        Assert.True(Matcher.Match(string.Empty, line).Contains.HasFlag(FoodTraits.Wheat), line);
    }

    [Fact]
    public void BridgedCompound_KeepsTheTraitsOfThePartsInBetween()
    {
        Assert.True(Matcher.Match(string.Empty, "500 g Roggenvollkornmehl").Contains.HasFlag(FoodTraits.Nickel));
    }

    [Fact]
    public void BridgedCompound_OffersTheSwapsOfItsHead()
    {
        var match = Matcher.Match(string.Empty, "500 g Roggenvollkornmehl");
        Assert.Contains(match.HeadEntries, e => e.Key == "roggenmehl");
        Assert.Contains(match.HeadEntries.SelectMany(e => e.Alternatives), a => a.ToDisplay == "Glutenfreie Mehlmischung");
    }

    [Fact]
    public void Bridges_NeedsAKeyEndingInItsHead()
    {
        const string json = """{ "entries": [ { "key": "brot" }, { "key": "roggenbrei", "alternativesOf": "brot", "bridges": true } ] }""";
        _ = Assert.Throws<InvalidOperationException>(() => TraitMatcher.LoadFromJson(json));
    }
}
