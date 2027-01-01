using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Mammal meat (alpha-gal) in the knowledge base: named mammals and gelatine contain it,
/// poultry does not, meat that names no species depends on the product (<see cref="MeatKinds"/>).
/// </summary>
public class MammalMeatMatcherTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    /// <summary>
    /// Species entries that are no mammal. A new species entry must either carry MammalMeat or
    /// be listed here, so a forgotten mammal can never slip through as "fine for alpha-gal".
    /// </summary>
    private static readonly HashSet<string> Poultry =
    [
        "fasan", "wachtel", "taube", "huhn", "huehn", "haehnchen", "hendl", "backhuhn", "backhaehnchen", "backhendl", "poulet", "chicken", "pute", "puten",
        "truthahn", "trute", "strauss", "straussenfilet", "strauss filet", "gefluegel", "huehnchen", "haehnchenfilet", "huehnerfilet", "putenfilet", "ente", "wildente", "gans", "gaense",
        "wildtaube", "ringeltaube", "wildgans", "wildgaense", "wildtaubeneintopf", "ringeltaubeneintopf", "wildganseintopf",
        "putenspeck", "putenschinken", "gefluegelschinken", "poularde",
        "entenfilet", "enten filet", "entenbruest", "gaensebruest", "pouletplaetzli", "trutenplaetzli", "poulet plaetzli", "truten plaetzli", "entenfett", "gaensefett",
    ];

    [Fact]
    public void EverySpeciesEntry_IsMammalOrListedPoultry()
    {
        var unclear = Matcher.Entries
            .Where(e => e.Species && !e.Contains.HasFlag(FoodTraits.MammalMeat) && !Poultry.Contains(e.Key))
            .Select(e => e.Key)
            .ToList();

        Assert.Empty(unclear);
    }

    [Theory]
    [InlineData("rindfleisch")]
    [InlineData("lammkeule")]
    [InlineData("hirschragout")]
    [InlineData("speck")]
    [InlineData("kalbsfond")]
    [InlineData("rumpsteak")]
    [InlineData("tafelspitz")]
    [InlineData("roastbeef")]
    [InlineData("kaninchen")]
    public void Mammals_ContainMammalMeat(string text) =>
        Assert.True(Matcher.Match(text).Contains.HasFlag(FoodTraits.MammalMeat), text);

    [Theory]
    [InlineData("haehnchenbrust")]
    [InlineData("putenschnitzel")]
    [InlineData("huehnerbruehe")]
    [InlineData("entenbrust")]
    [InlineData("putenschinken")]
    public void Poultry_IsNoMammalMeat(string text)
    {
        var match = Matcher.Match(text);
        Assert.True(match.Contains.HasFlag(FoodTraits.Meat), text);
        Assert.False((match.Contains | match.MayContain).HasFlag(FoodTraits.MammalMeat), text);
    }

    [Theory]
    [InlineData("hackfleisch")]
    [InlineData("bruehe")]
    [InlineData("bratwurst")]
    [InlineData("gelatine")]
    [InlineData("leberkaese")]
    [InlineData("cevapcici")]
    public void MeatWithoutSpecies_MayBeMammalMeat(string text)
    {
        var match = Matcher.Match(text);
        Assert.False(match.Contains.HasFlag(FoodTraits.MammalMeat), text);
        Assert.True(match.MayContain.HasFlag(FoodTraits.MammalMeat), text);
    }

    [Fact]
    public void VeganQualifier_RemovesMammalMeat()
    {
        Assert.False((Matcher.Match("vegane bratwurst").Contains | Matcher.Match("vegane bratwurst").MayContain).HasFlag(FoodTraits.MammalMeat));
    }

    [Fact]
    public void Mince_OffersPoultryMinceFirst_ForMammalMeat()
    {
        var hack = Matcher.Entries.First(e => e.Key == "hackfleisch");
        var poultry = hack.Alternatives[0];

        Assert.Equal(MeatKinds.All, poultry.FixesTraits);
        Assert.True(hack.Alternatives[1].FixesTraits.HasFlag(FoodTraits.MammalMeat), "a meat-free substitute fixes mammal meat too");
    }

    [Theory]
    [InlineData("Hackfleisch (ohne Schwein)")]
    [InlineData("Wurst ohne Schweinefleisch")]
    public void WithoutPork_KeepsMammalMeatGuess(string text)
    {
        var match = Matcher.Match(text);
        Assert.False((match.Contains | match.MayContain).HasFlag(FoodTraits.Pork), text);
        Assert.True(match.MayContain.HasFlag(FoodTraits.MammalMeat), text);
    }

    [Theory]
    [InlineData("Hähnchenbrust und Hackfleisch")]
    [InlineData("Putenbrust, Wiener Würstchen")]
    public void SpeciesWord_SettlesOnlyItsOwnPartOfTheLine(string text) =>
        Assert.True(Matcher.Match(text).MayContain.HasFlag(FoodTraits.MammalMeat), text);

    [Theory]
    [InlineData("Hackfleisch vom Rind")]
    [InlineData("Hackfleisch (Rind)")]
    public void SpeciesWord_SettlesTheGuessOfItsHeadWord(string text) =>
        Assert.False(Matcher.Match(text).MayContain.HasFlag(FoodTraits.Pork), text);

    [Fact]
    public void SpeciesWord_InRawText_SettlesTheCanonicalName() =>
        Assert.False(Matcher.Match("Hackfleisch", "500 g Hackfleisch vom Rind").MayContain.HasFlag(FoodTraits.Pork));

    [Theory]
    [InlineData("Brühe ohne Fleisch")]
    [InlineData("Maultaschen ohne Fleisch")]
    public void WithoutMeat_ExcludesEveryKindOfMeat(string text)
    {
        var match = Matcher.Match(text);
        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & (FoodTraits.Meat | MeatKinds.All));
    }

    [Theory]
    [InlineData("Putenleberkäse")]
    [InlineData("Geflügel-Cevapcici")]
    [InlineData("Fischgelatine")]
    public void PoultryOrFishVersions_AreNoMammalMeat(string text)
    {
        var match = Matcher.Match(text);
        Assert.False((match.Contains | match.MayContain).HasFlag(FoodTraits.MammalMeat), text);
    }

    [Fact]
    public void MayBeMammalMeat_MayBeMeatToo() =>
        Assert.True(Matcher.Match("Maultaschen").MayContain.HasFlag(FoodTraits.Meat));
}
