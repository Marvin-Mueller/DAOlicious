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
        "fasan", "wachtel", "taube", "huhn", "huehn", "haehnchen", "hendl", "poulet", "chicken", "pute", "puten",
        "truthahn", "gefluegel", "huehnchen", "haehnchenfilet", "huehnerfilet", "putenfilet", "ente", "gans", "gaense",
        "putenspeck", "putenschinken", "gefluegelschinken",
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
    [InlineData("gelatine")]
    [InlineData("kalbsfond")]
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
}
