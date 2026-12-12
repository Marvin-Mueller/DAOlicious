using DAOlicious.Knowledge;

namespace DAOlicious.Knowledge.Tests;

/// <summary>hard-to-find.json (docs/features/hard-to-find.md): loads, matches whole words for short stems.</summary>
public class HardToFindTests
{
    private static readonly HardToFind Embedded = HardToFind.LoadEmbedded();

    [Theory]
    [InlineData("sobanudeln", "200 g Sobanudeln", "soba")]
    [InlineData("soba nudeln", "Soba-Nudeln", "soba")]
    [InlineData("galgantwurzel", "1 Stück Galgantwurzel", "galangal")]
    [InlineData("pul biber", "1 TL Pul Biber", "pul-biber")]
    [InlineData("kaffirlimettenblätter", "3 Kaffirlimettenblätter", "makrut-lime-leaves")]
    [InlineData("", "2 EL Gochujang", "gochujang")]
    public void Match_FindsTheEntry(string canonical, string raw, string key) =>
        Assert.Equal(key, Embedded.Match(canonical, raw)?.Key);

    [Theory]
    [InlineData("salz", "sobald es kocht, Salz")]
    [InlineData("spaghetti", "500 g Spaghetti")]
    [InlineData("pulver", "Backpulver")]
    public void Match_LeavesOtherLinesAlone(string canonical, string raw) =>
        Assert.Null(Embedded.Match(canonical, raw));

    [Fact]
    public void Embedded_EveryEntryHasAlternativesAndAllLanguages()
    {
        Assert.NotEmpty(Embedded.Entries);
        Assert.All(Embedded.Entries, e =>
        {
            Assert.NotEmpty(e.Alternatives);
            Assert.All(HardToFind.Languages, l => Assert.True(e.What.Texts.ContainsKey(l)));
        });
    }

    [Fact]
    public void LoadFromJson_RejectsAMissingLanguage() =>
        Assert.Throws<InvalidOperationException>(() => HardToFind.LoadFromJson("""
            { "entries": [ { "key": "a", "match": ["abcde"], "what": { "de": "x", "en": "y" },
              "alternatives": [ { "name": { "de": "x", "en": "y", "es": "z" }, "canonical": "zucker" } ] } ] }
            """));
}
