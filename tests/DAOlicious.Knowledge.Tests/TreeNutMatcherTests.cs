using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>Single tree nuts in the trait matcher; real lines are in the golden set.</summary>
public class TreeNutMatcherTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    [Fact]
    public void EveryEntryWithASingleNut_AlsoCarriesNuts()
    {
        foreach (var entry in Matcher.Entries.Where(e => ((e.Contains | e.MayContain) & TreeNutKinds.All) != FoodTraits.None))
        {
            Assert.True((entry.Contains | entry.MayContain).HasFlag(FoodTraits.TreeNuts), entry.Key);
        }
    }

    [Fact]
    public void NamedNutAndGenericNuts_InOneLine()
    {
        var match = Matcher.Match(string.Empty, "100 g Mandeln und Nüsse, gemischt");

        Assert.Equal(FoodTraits.TreeNuts | FoodTraits.Almond | FoodTraits.Nickel, match.Contains);
        Assert.Equal((TreeNutKinds.All & ~FoodTraits.Almond) | FoodTraits.Fructans | FoodTraits.Gos, match.MayContain & ~PollenKinds.Kinds);
    }

    [Fact]
    public void WithoutNuts_RemovesEverySingleNut()
    {
        var match = Matcher.Match(string.Empty, "Müsli ohne Nüsse");

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & (TreeNutKinds.All | FoodTraits.TreeNuts));
    }

    [Fact]
    public void NutsWithoutOneKind_StillContainNuts()
    {
        var match = Matcher.Match(string.Empty, "200 g gemischte Nüsse (ohne Mandeln)");

        // The excluded almond leaves; the nickel of the other nuts stays.
        Assert.Equal(FoodTraits.TreeNuts | FoodTraits.Nickel, match.Contains);
        Assert.Equal((TreeNutKinds.All & ~FoodTraits.Almond) | FoodTraits.Fructans | FoodTraits.Gos, match.MayContain & ~PollenKinds.Kinds);
    }

    [Fact]
    public void WithoutNuts_KeepsNickelOfTheRest()
    {
        // Nuts carry nickel too, but excluding them does not clear the whole grain's nickel.
        var match = Matcher.Match(string.Empty, "200 g Vollkornbrot ohne Nüsse");

        Assert.True(match.Contains.HasFlag(FoodTraits.Nickel));
        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & (TreeNutKinds.All | FoodTraits.TreeNuts));
    }

    [Fact]
    public void NutFree_RemovesEveryNut()
    {
        var match = Matcher.Match(string.Empty, "100 g nussfreie Schokolade");

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & (TreeNutKinds.All | FoodTraits.TreeNuts));
    }

    [Fact]
    public void SubstituteThatFixesNuts_FixesEverySingleNut()
    {
        const string json = """
            { "entries": [ { "key": "x", "match": "word", "contains": ["TreeNuts"],
              "alternatives": [ { "toDisplay": "y", "fixes": ["TreeNuts"] } ] } ] }
            """;
        var entry = TraitMatcher.LoadFromJson(json).Entries[0];

        Assert.Equal(FoodTraits.TreeNuts | TreeNutKinds.All, entry.Alternatives[0].FixesTraits);
    }

    [Theory]
    [InlineData("Muskatnüsse")]
    [InlineData("Kokosnüsse")]
    [InlineData("Erdmandeln")]
    [InlineData("Mandarinen")]
    public void NotTreeNuts(string line)
    {
        var match = Matcher.Match(string.Empty, line);
        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & (TreeNutKinds.All | FoodTraits.TreeNuts));
    }
}
