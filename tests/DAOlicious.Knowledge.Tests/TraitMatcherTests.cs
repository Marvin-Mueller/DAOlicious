using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Tests for the food-trait knowledge base (ADR 0007): matching rules and the golden set of
/// real ingredient lines in Golden/traits-golden.txt. Every wrong green is a real risk for
/// people with allergies, so the golden set is compared exactly (no "at least").
/// </summary>
public class TraitMatcherTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    /// <summary>
    /// The real ingest path: canonical name from the Python parser (traits-golden.canonical.tsv,
    /// kept in sync by ingest/tests/test_golden_canonical.py) and the full knowledge base with
    /// the SIGHI cache of the repository (or the demo excerpt, see <see cref="TestSighi"/>).
    /// </summary>
    private static readonly Lazy<KnowledgeBase> RealKnowledge =
        new(() => KnowledgeBase.Create(TestSighi.Load()));

    public static TheoryData<string, string, string, string, string> GoldenLines()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "Golden");
        var canonical = File.ReadLines(Path.Combine(dir, "traits-golden.canonical.tsv"))
            .Where(l => !l.StartsWith('#', StringComparison.Ordinal))
            .Select(l => l.Split('\t'))
            .ToDictionary(p => p[0], p => p[1], StringComparer.Ordinal);

        var data = new TheoryData<string, string, string, string, string>();
        foreach (var line in File.ReadLines(Path.Combine(dir, "traits-golden.txt")))
        {
            if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith('#', StringComparison.Ordinal))
            {
                continue;
            }

            var parts = line.Split("=>", StringSplitOptions.TrimEntries);
            var expected = parts[1].Split(';', StringSplitOptions.TrimEntries);
            var histamine = expected.Length > 2 ? expected[2].Replace("H=", string.Empty, StringComparison.Ordinal) : string.Empty;
            var name = canonical.TryGetValue(parts[0], out var c)
                ? c
                : throw new InvalidOperationException($"'{parts[0]}' missing in traits-golden.canonical.tsv: run DAO_UPDATE_GOLDEN=1 pytest");
            data.Add(parts[0], name, Sorted(expected[0]), Sorted(expected[1]), histamine);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(GoldenLines))]
    public void GoldenSet_MatchesExpected(string line, string canonical, string contains, string may, string histamine)
    {
        var profile = RealKnowledge.Value.LookupProfile(canonical, line);

        Assert.Equal(contains, Format(profile?.Contains ?? FoodTraits.None));
        Assert.Equal(may, Format(profile?.MayContain ?? FoodTraits.None));
        if (TestSighi.HasFullList && !string.IsNullOrEmpty(histamine))
        {
            Assert.Equal(histamine, (profile?.Histamine.Class ?? ToleranceClass.WellTolerated).ToString());
        }
    }

    [Fact]
    public void GoldenSet_HasEnoughCases()
    {
        Assert.True(GoldenLines().Count >= 150, "Golden set should keep at least 150 lines.");
    }

    [Fact]
    public void LongestMatch_Wins_BuckwheatIsGlutenFree()
    {
        Assert.False(Matcher.Match("buchweizen").Contains.HasFlag(FoodTraits.Gluten));
        Assert.False(Matcher.Match("buchweizen").Contains.HasFlag(FoodTraits.Fructans));
        Assert.Equal(FoodTraits.Gluten | FoodTraits.Fructans | FoodTraits.Wheat, Matcher.Match("weizen").Contains);
    }

    [Fact]
    public void ProteinBeforeCut_DropsMeatAndMeatSubstitutes()
    {
        var tofu = Matcher.Match(string.Empty, "250 g Tofu-Geschnetzeltes");
        Assert.Equal(FoodTraits.None, tofu.Contains & (FoodTraits.Meat | MeatKinds.All));
        Assert.Equal(FoodTraits.None, tofu.MayContain & (FoodTraits.Meat | MeatKinds.All));
        Assert.DoesNotContain(tofu.HeadEntries, e => e.Alternatives.Count > 0);

        // A protein elsewhere in the line does not touch the cut.
        var apart = Matcher.Match(string.Empty, "Tofu und Geschnetzeltes");
        Assert.True(apart.Contains.HasFlag(FoodTraits.Meat));
        Assert.Contains(apart.HeadEntries, e => e.Alternatives.Count > 0);
    }

    [Theory]
    [InlineData("Gyros-Gewürzmischung")]
    [InlineData("Schweinebratengewürz")]
    [InlineData("Hackfleisch-Gewürz")]
    [InlineData("Geflügelgewürzsalz")]
    public void SpiceMix_NamedAfterMeat_HasNoMeatAndNoMeatSubstitutes(string text)
    {
        var mix = Matcher.Match(string.Empty, text);
        Assert.Equal(FoodTraits.None, (mix.Contains | mix.MayContain) & (FoodTraits.Meat | MeatKinds.All));
        Assert.DoesNotContain(mix.HeadEntries, e => e.Alternatives.Count > 0);
    }

    [Theory]
    [InlineData("Gyrosgewürz")]
    [InlineData("Gyrosgewürze")]
    [InlineData("Hähnchen-Gewürz")]
    [InlineData("Grillhähnchen-Gewürz")]
    [InlineData("Steakgewürz")]
    public void SpiceMix_NamedAfterMeat_MayHoldPaprikaInEverySpelling(string text) =>
        Assert.True(Matcher.Match(string.Empty, text).MayContain.HasFlag(FoodTraits.Nightshades));

    [Theory]
    [InlineData("Rinderbrühegewürz")]
    [InlineData("Rinderbrühe-Gewürz")]
    [InlineData("Rinderbrühgewürz")]
    [InlineData("Hühnerbrühgewürz")]
    [InlineData("Hühnerbouillon-Gewürzmischung")]
    [InlineData("Fleischbrühe-Gewürz")]
    [InlineData("Brühe-Gewürz")]
    [InlineData("Wildfond-Gewürz")]
    [InlineData("Speckgewürz")]
    [InlineData("Schinken-Gewürz")]
    [InlineData("Bacon-Gewürz")]
    [InlineData("Bacongewürz")]
    [InlineData("Pancettagewürz")]
    [InlineData("Fleischextraktgewürz")]
    [InlineData("Schmalzgewürz")]
    [InlineData("Rinderfettgewürz")]
    [InlineData("Rindertalg-Gewürz")]
    [InlineData("Hühnersuppengewürz")]
    [InlineData("Bratensaftgewürz")]
    [InlineData("Bratensaucengewürz")]
    [InlineData("Bratensaucen-Gewürz")]
    [InlineData("Bratensossengewürz")]
    public void SeasoningNamedAfterItsContent_KeepsItsMeat(string text)
    {
        var match = Matcher.Match(string.Empty, text);
        Assert.True((match.Contains | match.MayContain).HasFlag(FoodTraits.Meat));
    }

    [Theory]
    [InlineData("Hackfleisch, Gewürze")]
    [InlineData("Hackfleisch (Gewürz)")]
    [InlineData("400 g Gyros, Gewürz")]
    [InlineData("400 g Gyros (Gewürz)")]
    [InlineData("Gyros Gewürz")]
    [InlineData("Hackfleischgewürzt")]
    [InlineData("Hackfleisch gewürzt")]
    [InlineData("Hähnchen-Gewürz und Hackfleisch")]
    public void MeatNextToSpices_StaysMeat(string text)
    {
        var match = Matcher.Match(string.Empty, text);
        Assert.True(match.Contains.HasFlag(FoodTraits.Meat));
        // The species of the spice mix does not settle the mince either.
        Assert.True(match.MayContain.HasFlag(FoodTraits.Pork));
    }

    [Theory]
    [InlineData("Butternuss-Ecken")]
    [InlineData("Butternuss Ecken")]
    [InlineData("Butternuss-Kekse")]
    [InlineData("Butternuss-Kuchen")]
    [InlineData("Butternuss-Stollen")]
    [InlineData("Butternuss-Plätzchen")]
    [InlineData("Butternuss-Kipferl")]
    [InlineData("Butternuss-Hörnchen")]
    [InlineData("Butternuss-Makronen")]
    [InlineData("Butternuss-Schnitten")]
    [InlineData("Butternuss-Torte")]
    [InlineData("Butternuss-Gebäck")]
    [InlineData("Butternuss-Eis")]
    [InlineData("Butternusskekse")]
    [InlineData("Butternuss-Cookies")]
    [InlineData("Butternuss Cookies")]
    [InlineData("Butternuss-Muffins")]
    [InlineData("Butternuss Muffins")]
    [InlineData("Butternuss-Creme")]
    [InlineData("Butternuss-Plätzli")]
    [InlineData("Butternuss-Guetzli")]
    [InlineData("Butternuss-Riegel")]
    [InlineData("Butternuss-Zauberling")]
    [InlineData("Bio-Butternuss-Zauberling")]
    public void ButterNutPastry_KeepsMilkAndNutsInEverySpelling(string text) =>
        Assert.True(Matcher.Match(string.Empty, text).Contains.HasFlag(FoodTraits.Milk | FoodTraits.TreeNuts));

    [Theory]
    [InlineData("Butternuss, gewürfelt")]
    [InlineData("Butternuss-Kürbis")]
    [InlineData("Butternuss Kürbis")]
    [InlineData("Butternuss-Würfel")]
    [InlineData("Butternuss-Püree")]
    [InlineData("Butternuss-Hälften")]
    [InlineData("Butternuss in Würfeln")]
    [InlineData("Butternuss- oder Hokkaidokürbis")]
    [InlineData("Butternuss - gewürfelt")]
    public void ButternutSquash_HasNoMilkAndNoNuts(string text) =>
        Assert.Equal(FoodTraits.None, Matcher.Match(string.Empty, text).Contains);

    [Theory]
    [InlineData("Eiertomaten", false)]
    [InlineData("Eiertomatensalat", true)]
    [InlineData("Eiertomatenpfanne", true)]
    public void EggTomato_HidesNoEggOfADish(string text, bool egg) =>
        Assert.Equal(egg, Matcher.Match(string.Empty, text).Contains.HasFlag(FoodTraits.Egg));

    /// <summary>The borrowed name alone is harmless; with the real food next to it or in a dish the allergen stays.</summary>
    [Theory]
    [InlineData("Hirschhornsalz und Hirschfilet", FoodTraits.Meat)]
    [InlineData("Austernseitlinge mit Austern", FoodTraits.Molluscs)]
    [InlineData("Speckbirnen mit Speck", FoodTraits.Pork)]
    [InlineData("Speckbirnen-Kuchen", FoodTraits.Pork)]
    [InlineData("Kräuterbutterrüben", FoodTraits.Milk)]
    [InlineData("Käsekohlauflauf", FoodTraits.Milk)]
    [InlineData("Eierkürbisauflauf", FoodTraits.Egg)]
    [InlineData("Mehlkartoffelknödel", FoodTraits.Gluten)]
    [InlineData("Mandelkartoffelbällchen", FoodTraits.Almond)]
    [InlineData("Kokos + Mehl", FoodTraits.Gluten)]
    [InlineData("Kokos-Mehlspeise", FoodTraits.Gluten)]
    [InlineData("Kokos-Mehl-Mischung", FoodTraits.Wheat)]
    [InlineData("Kokos-Mehl-Streusel", FoodTraits.Wheat)]
    [InlineData("Rehrücken, Kuchenbrösel", FoodTraits.Meat)]
    public void BorrowedName_HidesNoRealAllergenNextToIt(string text, FoodTraits kept) =>
        Assert.True(Matcher.Match(string.Empty, text).Contains.HasFlag(kept));

    [Fact]
    public void SpiceMix_KeepsOtherTraits_AndNamesNoSpeciesInTheTitle()
    {
        Assert.True(Matcher.Match("frikadellengewürz").Contains.HasFlag(FoodTraits.Gluten));
        Assert.Null(Matcher.SpeciesOfTitle("Hackpfanne mit Hähnchen-Gewürz"));
    }

    [Fact]
    public void Suffix_RequiresCompound_VerbBratenIsNoMeat()
    {
        Assert.Equal(FoodTraits.None, Matcher.Match("öl zum braten").Contains);
        Assert.True(Matcher.Match("schweinebraten").Contains.HasFlag(FoodTraits.Meat));
    }

    [Fact]
    public void Qualifier_InsideAlternative_IsIgnored()
    {
        var match = Matcher.Match(string.Empty, "Butter (oder vegane Margarine)");
        Assert.True(match.Contains.HasFlag(FoodTraits.Milk));
    }

    [Fact]
    public void Qualifier_PlainInParentheses_Counts()
    {
        var match = Matcher.Match(string.Empty, "250 g Margarine (vegan)");
        Assert.Equal(FoodTraits.Soy, match.Contains | match.MayContain); // no milk; the fat may hold soy
    }

    [Fact]
    public void LactoseFree_RemovesLactoseButKeepsMilkProtein()
    {
        var match = Matcher.Match(string.Empty, "200 ml laktosefreie Sahne");
        Assert.Equal(FoodTraits.Milk, match.Contains);
        Assert.True(match.LactoseFree);
        Assert.Equal(LactoseLoad.None, match.Lactose);
    }

    [Fact]
    public void Lactose_FromCompound()
    {
        Assert.Equal(LactoseLoad.High, Matcher.Match("magerquark").Lactose);
        Assert.Equal(LactoseLoad.Low, Matcher.Match("butterschmalz").Lactose);
        Assert.Null(Matcher.Match("kartoffel").Lactose);
    }

    [Fact]
    public void GarlicSauces_CarryFructans_BearnaiseLikeHollandaise()
    {
        Assert.Equal(FoodTraits.Egg | FoodTraits.Fructans, Matcher.Match("aioli").Contains);
        Assert.True(Matcher.Match("tzatziki").MayContain.HasFlag(FoodTraits.Fructans));
        Assert.Equal(FoodTraits.Egg | FoodTraits.Milk, Matcher.Match("sauce béarnaise").Contains);
        Assert.Equal(LactoseLoad.Low, Matcher.Match("bearnaise").Lactose);
    }

    [Fact]
    public void Species_RemovesMaybePork()
    {
        Assert.True(Matcher.Match("schnitzel").MayContain.HasFlag(FoodTraits.Pork));
        Assert.False(Matcher.Match("putenschnitzel").MayContain.HasFlag(FoodTraits.Pork));
    }

    [Fact]
    public void Fold_HandlesUmlautsAccentsAndPunctuation()
    {
        Assert.Equal("creme fraiche", TraitMatcher.Fold("Crème fraîche"));
        Assert.Equal("huehnerbruehe pulver", TraitMatcher.Fold("Hühnerbrühe-Pulver"));
        Assert.Equal("griess", TraitMatcher.Fold("Grieß"));
    }

    [Theory]
    [InlineData("haferdrink")]
    [InlineData("sojadrink")]
    public void Alternatives_OnlyFromTheHeadOfTheWord(string name)
    {
        Assert.Empty(Matcher.Match(name).HeadEntries.SelectMany(e => e.Alternatives));
    }

    [Theory]
    [InlineData("200 g Bandnudeln")]
    [InlineData("2 TL Hühnerbrühepulver")]
    [InlineData("500 ml Milch")]
    [InlineData("2 Lauchstangen")]
    [InlineData("1 Porreestange")]
    [InlineData("100 g Zwiebelringe")]
    [InlineData("1 Knoblauchknolle")]
    public void Alternatives_FromHeadIncludingPluralAndProductForm(string line)
    {
        Assert.NotEmpty(Matcher.Match(string.Empty, line).HeadEntries.SelectMany(e => e.Alternatives));
    }

    [Fact]
    public void PineNuts_OfferSunflowerSeeds_AndAreNoTreeNuts()
    {
        var match = Matcher.Match(string.Empty, "50 g Pinienkerne");
        var seeds = Assert.Single(match.HeadEntries.SelectMany(e => e.Alternatives));
        Assert.Equal(FoodTraits.PineNuts, seeds.FixesTraits);
        Assert.False(match.Contains.HasFlag(FoodTraits.TreeNuts));
        Assert.False(match.MayContain.HasFlag(FoodTraits.TreeNuts));
    }

    [Fact]
    public void Alternatives_ComeFromMatchedEntries()
    {
        var match = Matcher.Match("sojasauce");
        var tamari = Assert.Single(match.HeadEntries.SelectMany(e => e.Alternatives), a => a.ToDisplay == "Tamari ohne Weizen");
        Assert.Equal(FoodTraits.Gluten | FoodTraits.Wheat | FoodTraits.Rye, tamari.FixesTraits);
    }

    [Fact]
    public void RemovesAlong_OnlyFromEntriesWithARemovedTrait()
    {
        const string json = """
            {
              "qualifiers": [ { "key": "glutenfrei", "match": "part", "removes": ["Gluten"], "removesAlong": ["Fructans"] } ],
              "entries": [
                { "key": "brot", "match": "part", "contains": ["Gluten", "Fructans"] },
                { "key": "knoblauch", "match": "part", "contains": ["Fructans"] }
              ]
            }
            """;
        var matcher = TraitMatcher.LoadFromJson(json);

        Assert.Equal(FoodTraits.None, matcher.Match("glutenfreies brot").Contains);
        Assert.Equal(FoodTraits.Fructans, matcher.Match("glutenfreies knoblauchbrot").Contains);
    }

    [Fact]
    public void Load_RejectsUnknownTrait()
    {
        const string json = """{ "entries": [ { "key": "x", "match": "word", "contains": ["Unicorn"] } ] }""";
        _ = Assert.Throws<InvalidOperationException>(() => TraitMatcher.LoadFromJson(json));
    }

    [Fact]
    public void Load_RejectsAlternativeWithoutFixes()
    {
        const string json = """{ "entries": [ { "key": "x", "match": "word", "alternatives": [ { "toDisplay": "Y" } ] } ] }""";
        _ = Assert.Throws<InvalidOperationException>(() => TraitMatcher.LoadFromJson(json));
    }

    [Fact]
    public void EveryEntryKey_IsFolded()
    {
        Assert.All(Matcher.Entries, e => Assert.Equal(TraitMatcher.Fold(e.Key), e.Key));
    }

    private static string Sorted(string list) =>
        string.Join(", ", list.Split(',', StringSplitOptions.TrimEntries).Order(StringComparer.Ordinal));

    private static string Format(FoodTraits traits)
    {
        // "AllNutKinds" in the golden set stands for all eight single tree nuts at once, "AllPulses" for the four pulses.
        var allNuts = (traits & TreeNutKinds.All) == TreeNutKinds.All;
        var allPulses = (traits & LegumeKinds.Pulses) == LegumeKinds.Pulses;
        var names = Enum.GetValues<FoodTraits>()
            .Where(t => t != FoodTraits.None && traits.HasFlag(t) && !(allNuts && TreeNutKinds.All.HasFlag(t))
                && !(allPulses && LegumeKinds.Pulses.HasFlag(t)))
            .Select(t => t.ToString())
            .Concat(allNuts ? ["AllNutKinds"] : [])
            .Concat(allPulses ? ["AllPulses"] : [])
            .Order(StringComparer.Ordinal)
            .ToList();
        return names.Count == 0 ? "-" : string.Join(", ", names);
    }
}
