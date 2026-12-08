using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>seasons.json (ADR 0039): Swiss calendar, sources, fail-fast parsing.</summary>
public class SeasonCalendarTests
{
    private static readonly SeasonCalendar Embedded = SeasonCalendar.LoadEmbedded();

    [Fact]
    public void Embedded_HasSwitzerlandWithSourcesAndEnoughProduce()
    {
        Assert.Equal(["CH"], Embedded.Regions);
        Assert.True(Embedded.Sources["CH"].Count >= 2);
        Assert.All(Embedded.Sources["CH"], s => Assert.StartsWith("https://", s.Url, StringComparison.Ordinal));
        Assert.True(Embedded.Count("CH") >= 60, $"Only {Embedded.Count("CH")} keys.");
    }

    [Fact]
    public void Embedded_KeysAreFoldedCanonicalNames()
    {
        foreach (var key in Embedded.Keys("CH"))
        {
            Assert.Equal(TraitMatcher.Fold(key), key);
            Assert.Equal(key.Trim(), key);
        }
    }

    [Theory]
    [InlineData("Spargel", 5, true)]
    [InlineData("spargel", 11, false)]
    [InlineData("Tomaten", 7, true)]
    [InlineData("tomate", 1, false)]
    [InlineData("Rüebli", 8, true)]
    [InlineData("Rosenkohl", 12, true)]
    public void Lookup_FoldsTheNameAndKnowsTheFreshMonths(string name, int month, bool fresh) =>
        Assert.Equal(fresh, SeasonMask.Has(Embedded.Lookup("CH", name)!.Fresh, month));

    [Fact]
    public void Lookup_StoredMonthsAreNeverFresh()
    {
        var carrot = Embedded.Lookup("CH", "karotte")!;
        Assert.True(SeasonMask.Has(carrot.Stored, 2));
        Assert.False(SeasonMask.Has(carrot.Fresh, 2));
    }

    [Theory]
    [InlineData("Tomatenmark")]
    [InlineData("Salz")]
    [InlineData("Champignons")]
    public void Lookup_WholeNameOnly_ProcessedAndAllYearFoodsAreNotSeasonal(string name) =>
        Assert.Null(Embedded.Lookup("CH", name));

    [Fact]
    public void Lookup_UnknownRegion_IsNull() => Assert.Null(Embedded.Lookup("DE", "spargel"));

    [Theory]
    [InlineData("""{ "regions": { "CH": { "sources": [], "items": [] } } }""", "no sources")]
    [InlineData("""{ "regions": { "CH": { "sources": [{ "title": "t", "publisher": "p", "url": "https://x", "checked": "2026-12" }], "items": [{ "keys": ["a"], "fresh": [13] }] } } }""", "1 to 12")]
    [InlineData("""{ "regions": { "CH": { "sources": [{ "title": "t", "publisher": "p", "url": "https://x", "checked": "2026-12" }], "items": [{ "keys": ["a"], "fresh": [5], "stored": [5] }] } } }""", "both fresh and stored")]
    [InlineData("""{ "regions": { "CH": { "sources": [{ "title": "t", "publisher": "p", "url": "https://x", "checked": "2026-12" }], "items": [{ "keys": ["a"], "fresh": [] }] } } }""", "no fresh months")]
    [InlineData("""{ "regions": { "CH": { "sources": [{ "title": "t", "publisher": "p", "url": "https://x", "checked": "2026-12" }], "items": [{ "keys": ["a"], "fresh": [5] }, { "keys": ["A"], "fresh": [6] }] } } }""", "twice")]
    public void LoadFromJson_FailsFast(string json, string message)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => SeasonCalendar.LoadFromJson(json));
        Assert.Contains(message, ex.Message, StringComparison.Ordinal);
    }
}
