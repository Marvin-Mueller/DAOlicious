using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// The last word part of a joined name counts next to the filling (filled-bakery-names, sources.md
/// FBW): a "Nussgipfel" is a wheat pastry, not just nuts. The names themselves are in the golden set.
/// </summary>
public class FilledBakeryNamesTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    private static readonly string[] Pastries =
        ["ecken", "stangen", "gipfel", "hoernchen", "schnecken", "kuchen", "strudel", "kipferl", "cookies"];

    private const FoodTraits Stated =
        FoodTraits.Peanut | FoodTraits.TreeNuts | TreeNutKinds.All | FoodTraits.Milk | FoodTraits.Egg
            | FoodTraits.Soy | FoodTraits.Fish | FoodTraits.Crustaceans | FoodTraits.Molluscs | FoodTraits.Celery | FoodTraits.Mustard
            | FoodTraits.Sesame | FoodTraits.Lupin | FoodTraits.Meat | MeatKinds.All;

    [Theory]
    [InlineData("butter", "100 g Butter für den Kuchen")]
    [InlineData("butter", "100 g Butter (für die Torte)")]
    [InlineData("butter", "Butter fürs Bestreichen, für einen Apfelstrudel")]
    [InlineData("butter", "Butter für den Teig")]
    [InlineData("butter für einen kuchen", "100 g Butter für einen Kuchen")]
    [InlineData("butter für kuchen", "Butter für Kuchen")]
    [InlineData("butter für 1 kuchen", "Butter für 1 Kuchen")]
    [InlineData("butter für einen kleinen kuchen", "Butter für einen kleinen Kuchen")]
    [InlineData("butter", "Butter für die Strudelblätter")]
    [InlineData("öl", "Öl für die Nuggets")]
    [InlineData("butter", "Butter für den Apfel-Kuchen")]
    [InlineData("butter", "Butter für Schoko-Cookies")]
    [InlineData("butter", "Butter für den Teig und den Kuchen")]
    [InlineData("butter", "Butter für die Form und den Kuchen")]
    [InlineData("marzipan", "Marzipan für Torten und Kuchen")]
    [InlineData("butter für zwei kuchen", "Butter für zwei Kuchen")]
    [InlineData("butter", "Butter für meinen Kuchen")]
    [InlineData("butter", "Butter für den veganen Kuchen")]
    [InlineData("hähnchenbrust", "Hähnchenbrust für Chicken Nuggets")]
    [InlineData("butter", "Butter für den Teig für den Kuchen")]
    [InlineData("butter", "Butter für den Teig, für den Kuchen")]
    [InlineData("nuss-mischung", "Nuss-Mischung für den Kuchen")]
    [InlineData("zucker-mischung", "Zucker-Mischung für den Kuchen")]
    [InlineData("gewürz-mischung für kuchen", "Gewürz-Mischung für Kuchen")]
    [InlineData("butter", "Für den Kuchen: 100 g Butter")]
    [InlineData("für den kuchen butter", "Für den Kuchen Butter")]
    [InlineData("für einen kleinen kuchen butter", "Für einen kleinen Kuchen Butter")]
    [InlineData("für 1 kuchen 3 eier", "Für 1 Kuchen 3 Eier")]
    [InlineData("für kuchen butter", "für kuchen butter")]
    [InlineData("eier", "Teig: 3 Eier für den Kuchen")]
    [InlineData("eier", "3 Eier (Teig) für den Kuchen")]
    [InlineData("öl", "Öl für die panierten Schnitzel")]
    [InlineData("bratwurstschnecken", "2 Bratwurstschnecken")]
    [InlineData("grillschnecke", "1 Grillschnecke")]
    [InlineData("torten-guss", "1 Pck. Torten-Guss")]
    [InlineData("kuchen-glasur", "Kuchen-Glasur")]
    [InlineData("torten-creme", "Torten-Creme")]
    [InlineData("butter für den teig und boden", "Butter für den Teig und Boden")]
    public void Bake_NamedAsThePurpose_IsNoIngredient(string canonical, string line) =>
        Assert.False(Contains(canonical, line).HasFlag(FoodTraits.Gluten), line);

    [Theory]
    [InlineData("backmischung für schokokuchen", "500 g Backmischung für Schokokuchen")]
    [InlineData("backmischung", "500 g Backmischung für den Schokokuchen")]
    [InlineData("kuchen", "1 Kuchen für die Gäste")]
    [InlineData("teig", "1 Teig für den Apfelstrudel")]
    [InlineData("boden", "1 Boden für die Torte")]
    [InlineData("dinkel-backmischung", "Dinkel-Backmischung für Kuchen")]
    [InlineData("mischung", "1 Mischung für Kuchen")]
    [InlineData("für die gäste kuchen", "Für die Gäste Kuchen")]
    [InlineData("kuchen", "Kuchen, in Stücken")]
    [InlineData("kuchen", "Für die Gäste Kuchen, in Stücken")]
    [InlineData("backmischung", "Backmischung (hell) für den Schokokuchen")]
    [InlineData("schnitzel", "4 Schnitzel für 4 Personen paniert")]
    [InlineData("kuchen-reste", "200 g Kuchen-Reste")]
    [InlineData("schnitzel", "4 Schnitzel für 4 Personen paniert und gebraten")]
    [InlineData("teig und butter", "Teig und Butter")]
    [InlineData("boden und butter", "1 Boden und Butter")]
    public void Bake_NamedAsTheProduct_Counts(string canonical, string line) =>
        Assert.True(Contains(canonical, line).HasFlag(FoodTraits.Gluten | FoodTraits.Wheat), line);

    [Theory]
    [InlineData("kuchen")]
    [InlineData("zimtschnecken")]
    [InlineData("nussgipfel")]
    public void Bake_CarriesLowLactose_BecauseOfButterOrMargarine(string canonical) =>
        Assert.Equal(LactoseLoad.Low, Kb.LookupProfile(canonical, canonical)?.Lactose.Load);

    /// <summary>Gluten-free wheat starch is still wheat (sources.md LAEKH).</summary>
    [Fact]
    public void GlutenFreeBake_MayStillContainWheat()
    {
        var profile = Kb.LookupProfile("glutenfreier nussgipfel", "1 glutenfreier Nussgipfel");
        Assert.False(profile!.Contains.HasFlag(FoodTraits.Gluten));
        Assert.True(profile.MayContain.HasFlag(FoodTraits.Wheat));
    }

    [Theory]
    [InlineData("teig", "1 Teig (glutenfrei)")]
    [InlineData("boden", "1 Boden (glutenfrei)")]
    public void GlutenFreeDough_MayStillContainWheat(string canonical, string line) =>
        Assert.True(Kb.LookupProfile(canonical, line)!.MayContain.HasFlag(FoodTraits.Wheat));

    /// <summary>A dough says what it is made for, but need not hold that bake's nuts.</summary>
    [Fact]
    public void DoughForABake_HoldsItsFillingOnlyAsMay()
    {
        var profile = Kb.LookupProfile("mürbeteig", "1 Mürbeteig für Linzertorte")!;
        Assert.False(profile.Contains.HasFlag(FoodTraits.TreeNuts));
        Assert.True(profile.MayContain.HasFlag(FoodTraits.TreeNuts));
        Assert.True(Contains("backmischung", "Backmischung für Linzertorte").HasFlag(FoodTraits.TreeNuts));
    }

    /// <summary>Entries that hold only as a whole word still count as the filling of a joined bake.</summary>
    [Theory]
    [InlineData("hackstrudel", FoodTraits.Meat)]
    [InlineData("hackkuchen", FoodTraits.Meat)]
    [InlineData("rotweinkuchen", FoodTraits.Alcohol)]
    [InlineData("rumkuchen", FoodTraits.Alcohol)]
    [InlineData("rumtorte", FoodTraits.Alcohol)]
    [InlineData("weintorte", FoodTraits.Alcohol)]
    [InlineData("aalkuchen", FoodTraits.Fish)]
    public void Filling_KnownAsAWholeWord_Counts(string canonical, FoodTraits trait) =>
        Assert.True(Contains(canonical, canonical).HasFlag(trait | FoodTraits.Gluten));

    [Theory]
    [InlineData("blubberstrudel", true)]
    [InlineData("blubber-kuchen", true)]
    [InlineData("blubbercookies", true)]
    [InlineData("kuchen", false)]
    [InlineData("marmorkuchen", false)]
    [InlineData("apfelstrudel", false)]
    [InlineData("himbeereiskuchen", false)]
    [InlineData("mini-kuchen", false)]
    public void Bake_WithAFillingNobodyKnows_StaysUnknown(string canonical, bool unknown)
    {
        Assert.Equal(unknown, Kb.GapOf(canonical, canonical) == KnowledgeGap.Unknown);
        Assert.True(Contains(canonical, canonical).HasFlag(FoodTraits.Gluten));
    }

    /// <summary>"Teig" is known only as the name, so in a joined line it must bring its traits too.</summary>
    [Fact]
    public void JoinedLine_CarriesTheTraitsOfEveryPart()
    {
        var lost =
            from entry in TraitMatcher.LoadEmbedded().Entries
            where entry.Mode == TraitMatchMode.Name && entry.Contains != FoodTraits.None
            from line in new[] { $"{entry.Key} und salz", $"salz und {entry.Key}" }
            where (entry.Contains & ~Contains(line, line)) != FoodTraits.None && Kb.GapOf(line, line) != KnowledgeGap.Unknown
            select line;
        Assert.Equal("", string.Join(", ", lost));
    }

    [Theory]
    [InlineData("kartoffel-hörnchen", "Kartoffel-Hörnchen")]
    [InlineData("hörnchen-kartoffeln", "Hörnchen-Kartoffeln")]
    [InlineData("bamberger hörnchen", "Bamberger Hörnchen")]
    public void PotatoVariety_KeepsTheSwapsOfThePotato(string canonical, string line) =>
        Assert.Contains(Kb.FindAll(canonical, line, CookingContext.Any), s => s.ToDisplay.StartsWith("Süsskartoffel", StringComparison.Ordinal));

    /// <summary>The coating is known, the food in it is not: the line must stay a gap.</summary>
    [Fact]
    public void BreadedUnknownFood_StaysUnknown()
    {
        Assert.Equal(KnowledgeGap.Unknown, Kb.GapOf("panierte jackfruitdinger", "200 g panierte Jackfruitdinger"));
        Assert.True(Contains("panierte jackfruitdinger", "200 g panierte Jackfruitdinger").HasFlag(FoodTraits.Gluten));
        Assert.Equal(KnowledgeGap.Unknown, Kb.GapOf("jackfruit-nuggets", "200 g Jackfruit-Nuggets"));
        Assert.NotEqual(KnowledgeGap.Unknown, Kb.GapOf("chicken nuggets", "200 g Chicken Nuggets"));
    }

    /// <summary>
    /// A pastry key must never swallow the longer name of another food: "Erdnussecken" hold peanut,
    /// a "Leberkäsestange" may hold pork.
    /// </summary>
    [Fact]
    public void Pastry_KeepsTheAllergensAndMeatOfItsFilling()
    {
        var matcher = TraitMatcher.LoadEmbedded();
        var lost =
            from entry in matcher.Entries
            where ((entry.Contains | entry.MayContain) & Stated) != FoodTraits.None && !entry.Bake
            from start in new[] { entry.Key, $"{entry.Key}-" }
            let alone = matcher.Match(start + "xxx") // what the filling says in front of a word nobody knows
            from pastry in Pastries
            let name = start + pastry
            let filled = matcher.Match(name)
            where (alone.Contains & Stated & ~filled.Contains) != FoodTraits.None
                || (alone.MayContain & Stated & ~(filled.Contains | filled.MayContain)) != FoodTraits.None
            select name;
        var names = string.Join(" ", lost.Distinct());
        Assert.True(names.Length == 0, names);
    }

    /// <summary>
    /// The joined name of every entry that states an allergen, meat or alcohol must carry it, or
    /// the line must stay unchecked: otherwise "Rumkuchen" would show as fine without alcohol.
    /// </summary>
    [Fact]
    public void Pastry_CarriesItsFilling_OrStaysUnknown()
    {
        const FoodTraits stated = Stated | FoodTraits.Alcohol;
        var lost =
            from entry in TraitMatcher.LoadEmbedded().Entries
            where (entry.Contains & stated) != FoodTraits.None && !entry.Bake && !entry.Key.Contains(' ', StringComparison.Ordinal)
                && entry.Key != "kirsch" // alone the spirit, in a joined name the cherry
            // Such a name is the animal only with its cut: "Brosmenkuchen" holds breadcrumbs.
            let filling = entry.Mode == TraitMatchMode.BeforeCut ? entry.Key + "filet" : entry.Key
            from pastry in Pastries.Except(["ecken", "stangen"])
            from name in new[] { filling + pastry, $"{filling}-{pastry}" }
            where (entry.Contains & stated & ~Contains(name, name)) != FoodTraits.None && Kb.GapOf(name, name) != KnowledgeGap.Unknown
            select name;
        var names = string.Join(" ", lost.Distinct());
        Assert.True(names.Length == 0, names);
    }

    [Theory]
    [InlineData("zimtschnecken", false)]
    [InlineData("nussschnecken", false)]
    [InlineData("heidelbeerschnecken", false)]
    [InlineData("butterschnecken", false)]
    [InlineData("kräuterschnecken", true)]
    [InlineData("kräuterbutterschnecken", true)]
    [InlineData("knoblauchschnecken", true)]
    [InlineData("mondschnecken", true)]
    [InlineData("kegelschnecke", true)]
    public void Snail_NobodyListed_MayBeAMollusc(string canonical, bool mollusc) =>
        Assert.Equal(mollusc, Kb.LookupProfile(canonical, canonical)!.MayContain.HasFlag(FoodTraits.Molluscs));

    /// <summary>The line names the swap next to the food it replaces, and still holds the gluten.</summary>
    [Theory]
    [InlineData("bulgur mit quinoa", "200 g Bulgur mit Quinoa", "Quinoa")]
    [InlineData("couscous und hirse", "Couscous und Hirse", "Hirse")]
    public void Swap_NamedNextToTheFoodItReplaces_StaysOffered(string canonical, string line, string swap) =>
        Assert.Contains(Kb.FindAll(canonical, line, CookingContext.Any), s => s.ToDisplay == swap && !s.LabelCheck);

    [Fact]
    public void GlutenFreeCookies_AreNoSwapForThemselves()
    {
        var swaps = Kb.FindAll("glutenfreie cookies", "200 g glutenfreie Cookies", CookingContext.Baking);
        Assert.DoesNotContain(swaps, s => s.ToDisplay == "Glutenfreie Cookies" && !s.LabelCheck);
        Assert.Contains(swaps, s => s.LabelCheck);
    }

    /// <summary>The filling of a pastry stick or corner is no ingredient to swap: "Käsestangen" ask for no other cheese.</summary>
    [Theory]
    [InlineData("käsestangen")]
    [InlineData("käse-stange")]
    [InlineData("walnussstangen")]
    [InlineData("pistazien-ecken")]
    public void SplitBake_OffersNoSwapForItsFilling(string canonical) =>
        Assert.DoesNotContain(TraitMatcher.LoadEmbedded().Match(canonical).HeadEntries, e => !e.Bake);

    /// <summary>A typo in "after" would silently drop the gluten again.</summary>
    [Fact]
    public void After_NamesOnlyKnownFoods()
    {
        var entries = TraitMatcher.LoadEmbedded().Entries;
        var keys = entries.Select(e => e.Key).ToHashSet(StringComparer.Ordinal);
        Assert.Equal("", string.Join(", ", entries.SelectMany(e => e.After ?? []).Where(k => !keys.Contains(k)).Distinct()));
    }

    /// <summary>
    /// The longest name wins, so a spelling missing in "after" would name only its nut: "Pekannussecken"
    /// held gluten while "Pecannussecken" did not.
    /// </summary>
    [Theory]
    [InlineData("ecke")]
    [InlineData("stange")]
    public void After_NamesEverySpellingOfEveryNut(string pastry)
    {
        var entries = TraitMatcher.LoadEmbedded().Entries;
        var after = entries.Single(e => e.Key == pastry && e.After is not null).After!;
        var missing =
            from entry in entries
            where !entry.Bake && entry.Mode == TraitMatchMode.Part && !entry.Key.Contains(' ', StringComparison.Ordinal)
                && (entry.Contains & (FoodTraits.Peanut | FoodTraits.TreeNuts | FoodTraits.PineNuts)) != FoodTraits.None
                && NutNames.Any(nut => entry.Key.EndsWith(nut, StringComparison.Ordinal))
                && !after.Contains(entry.Key, StringComparer.Ordinal)
            select entry.Key;
        Assert.Equal("", string.Join(", ", missing));
    }

    private static readonly string[] NutNames =
        ["nuss", "nuesse", "mandel", "kern", "pistazie", "cashew", "pekan", "pecan", "macadamia"];

    /// <summary>Scraped text writes the hyphen in many ways: U+2010, U+2011, en dash, minus, soft hyphen.</summary>
    [Theory]
    [InlineData('\u2010')]
    [InlineData('\u2011')]
    [InlineData('\u2013')]
    [InlineData('\u2212')]
    [InlineData('\u00AD')]
    public void SplitBake_ReadsEveryDashLikeAHyphen(char dash)
    {
        foreach (var name in new[] { "nuss-ecken", "käse-stangen", "haselnuss-ecken", "mond-schnecken" })
        {
            var written = name.Replace('-', dash);
            Assert.True(Contains(written, $"4 {written}").HasFlag(FoodTraits.Gluten | FoodTraits.Wheat), $"U+{(int)dash:X4} in {name}");
        }
    }

    private static FoodTraits Contains(string canonical, string line) =>
        Kb.LookupProfile(canonical, line)?.Contains ?? FoodTraits.None;
}
