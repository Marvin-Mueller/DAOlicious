using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>What stays in the dish when one food of a line with a choice is swapped.</summary>
public class ChoiceSwapTests
{
    private const string SighiFixture = """
        [
          { "name": "Tomate", "canonical_name": "tomate", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Salami", "canonical_name": "salami", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Speck", "canonical_name": "speck", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Kochschinken", "canonical_name": "kochschinken", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Alkohol", "canonical_name": "alkohol", "category": "Beverages", "class": "Avoid", "mechanisms": ["DaoInhibitor"], "freshness_dependent": false },
          { "name": "Walnuss", "canonical_name": "walnuss", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Schmand", "canonical_name": "schmand", "category": "Dairy", "class": "Uncertain", "mechanisms": [], "freshness_dependent": false },
          { "name": "Sellerie", "canonical_name": "sellerie", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Reis", "canonical_name": "reis", "category": "Grains", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Salz", "canonical_name": "salz", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(
        SighiProfileRepository.LoadFromJsonStrings(SighiFixture, "[]"));

    private static readonly RecipeScorer Scorer = new(Kb, Kb);

    private static readonly string[] Joiners =
        ["auf", "an", "zu", "dazu", "samt", "mitsamt", "nebst", "inkl.", "zzgl.", "über", "unter", "neben", "bei", "für", "aus", "von", "-", "", "irgendwie"];

    private static FlaggedIngredient FlagFor(string canonical, string raw) =>
        Assert.Single(Scorer.CollectFlags([new RecipeIngredient(raw, canonical, null, StructuralRole.Supporting, CookingContext.Any)]));

    private static IngredientLoad? LeftBy(string swap, string canonical, string? raw = null) =>
        FlagFor(canonical, raw ?? canonical).Alternatives?.FirstOrDefault(s => s.ToDisplay == swap)?.Remaining;

    [Theory]
    [InlineData("salami oder schmand", "Salami oder Schmand")]
    [InlineData("schmand oder salami", "Schmand oder Salami")]
    [InlineData("salami oder schmand", "100 g Salami (oder Schmand)")]
    [InlineData("salami oder schmand oder tomate", "Salami oder Schmand oder Tomate")]
    public void PlainChoice_SwapStandsForTheWholeLine(string canonical, string raw)
    {
        var left = LeftBy("Kochschinken", canonical, raw);

        Assert.Equal(ToleranceClass.WellTolerated, left?.Histamine);
        Assert.Equal(LactoseLoad.None, left?.Lactose);
        Assert.Equal(FoodTraits.None, left!.AnyTraits & (FoodTraits.Milk | FoodTraits.Nightshades));
    }

    [Fact]
    public void ChoiceWithinAPurpose_IsNotOfferedForTheFood()
    {
        const string line = "Crevetten zum Servieren für Kinder oder Gäste mit Butter";
        var usual = SwapsOf("crevetten mit butter", "Crevetten mit Butter");

        Assert.Subset(usual, SwapsOf("crevetten und gäste mit butter", line));
        Assert.Subset(usual, SwapsOf("crevetten oder gäste mit butter", line));
    }

    [Theory]
    [InlineData("crevetten und hauptgang mit butter", "Crevetten zum Braten als Vorspeise oder Hauptgang mit Butter")]
    [InlineData("crevetten und snack mit butter", "Crevetten zum Servieren als Vorspeise oder Snack mit Butter")]
    [InlineData("crevetten und butter", "Crevetten zum Servieren für 4 oder 6 Personen mit Butter")]
    [InlineData("crevetten oder personen mit butter", "Crevetten zum Servieren für 4 oder 6 Personen mit Butter")]
    [InlineData("crevetten oder smoken 20 g butter", "Crevetten zum Braten oder Smoken 20 g Butter")]
    [InlineData("crevetten und auflaufschale mit butter", "Crevetten zum Braten in der Pfanne oder Auflaufschale mit Butter")]
    [InlineData("crevetten und länger mit butter", "Crevetten zum Braten 5 Minuten oder länger mit Butter")]
    [InlineData("crevetten oder smoken mit butter", "Crevetten zum Braten oder Smoken mit Butter")]
    [InlineData("crevetten oder hauptgang mit butter", "Crevetten oder Hauptgang mit Butter")]
    [InlineData("crevetten oder hauptgang an butter", "Crevetten oder Hauptgang an Butter")]
    [InlineData("crevetten oder hauptgang auf butter", "Crevetten oder Hauptgang auf Butter")]
    public void WordNobodyKnowsInFrontOfAFood_IsNotOfferedForTheFood(string canonical, string raw) =>
        Assert.Subset(SwapsOf("crevetten mit butter", "Crevetten mit Butter"), SwapsOf(canonical, raw));

    [Fact]
    public void VerbInFrontOfAFood_IsNotOfferedForTheFish() =>
        Assert.DoesNotContain(
            FlagFor("lachs und zubereiten von reis", "Lachs zum Braten oder Zubereiten von Reis").Alternatives ?? [],
            swap => swap.Remaining is not { } left || !left.AnyTraits.HasFlag(FoodTraits.Fish));

    [Fact]
    public void FoodWithCompany_StaysAPick() =>
        Assert.Contains("Reis mit butter", SwapsOf("crevetten oder reis mit butter", "Crevetten oder Reis mit Butter"));

    [Theory]
    [InlineData("rotwein oder saft von 1 zitrone", "Rotwein oder Saft von 1 Zitrone", "Rotwein", "Saft von 1 zitrone")]
    [InlineData("milch oder mus aus 50 bis 60 mandeln", "Milch oder Mus aus 50 bis 60 Mandeln", "Milch", "Mus aus 50 bis 60 mandeln")]
    [InlineData("lachs oder creme aus etwa 20 cashewkernen", "Lachs oder Creme aus etwa 20 Cashewkernen", "Lachs", "Creme aus etwa 20 cashewkernen")]
    [InlineData("lachs oder haxe vom kalb", "Lachs oder Haxe vom Kalb", "Lachs", "Haxe vom kalb")]
    [InlineData("milch oder drink aus hafer", "Milch oder Drink aus Hafer", "Milch", "Drink aus hafer")]
    public void FoodNamedByWhatItIsMadeOf_StaysAPick(string canonical, string raw, params string[] picks) =>
        Assert.Subset(SwapsOf(canonical, raw), picks.ToHashSet());

    private static HashSet<string> SwapsOf(string canonical, string raw) =>
        [.. (FlagFor(canonical, raw).Alternatives ?? []).Select(s => s.ToDisplay)];

    [Fact]
    public void PlainChoice_SwapKeepsWhatItDoesNotTakeFromItsOwnFood()
    {
        var left = LeftBy("Laktosefreier Schmand", "salami oder schmand");

        Assert.Equal(ToleranceClass.Uncertain, left?.Histamine);
        Assert.Equal(LactoseLoad.None, left?.Lactose);
        Assert.Equal(FoodTraits.Milk, left!.Contains);
    }

    [Theory]
    [InlineData("salami oder schmand", "Salami (mit Sellerie) oder Schmand", FoodTraits.Celery)]
    [InlineData("salami oder schmand", "Salami oder Schmand, mit Sellerie", FoodTraits.Celery)]
    [InlineData("nudeln mit salami oder schmand", "Nudeln mit Salami oder Schmand", FoodTraits.Gluten)]
    [InlineData("nudeln und salami oder schmand", "Nudeln und Salami oder Schmand", FoodTraits.Gluten)]
    public void FoodNextToAChoice_StaysWhenAnotherIsSwapped(string canonical, string raw, FoodTraits stays) =>
        Assert.All(
            FlagFor(canonical, raw).Alternatives!.Where(s => s.ToDisplay is "Kochschinken" or "Hähnchenbrust"),
            s => Assert.True(s.Remaining!.AnyTraits.HasFlag(stays)));

    [Theory]
    [InlineData("walnüsse mit oder ohne rotwein", "Macadamianüsse")]
    [InlineData("walnüsse und/oder rotwein", "Macadamianüsse")]
    [InlineData("walnüsse oder/und rotwein", "Macadamianüsse")]
    [InlineData("reis oder walnüsse mit oder ohne rotwein", "Macadamianüsse")]
    [InlineData("salami ohne haut mit tomate", "Hähnchenbrust")]
    public void FoodThatMayBeInTheDishToo_KeepsItsHistamine(string canonical, string swap) =>
        Assert.NotEqual(ToleranceClass.WellTolerated, (LeftBy(swap, canonical) ?? IngredientLoad.Harmless with { Histamine = ToleranceClass.Avoid }).Histamine);

    [Theory]
    [InlineData("salami mit oder ohne salz")]
    [InlineData("salami mit oder ohne speck")]
    [InlineData("reis oder salami mit oder ohne salz")]
    [InlineData("speck und/oder salami")]
    [InlineData("speck oder salami")]
    public void SwapThatSuitsEveryFoodThatWarns_StillSettlesTheLine(string canonical) =>
        Assert.Equal(ToleranceClass.WellTolerated, LeftBy("Kochschinken", canonical)?.Histamine);

    [Fact]
    public void PickNextToAnOptionalFood_IsNotRatedByTheOtherChoice() =>
        Assert.Equal(ToleranceClass.WellTolerated, LeftBy("Reis", "reis oder salami mit oder ohne salz")?.Histamine);

    /// <summary>The names are the ones the parser gives these lines.</summary>
    [Theory]
    [InlineData("walnüsse oder schmand", "Walnüsse und / oder Schmand")]
    [InlineData("walnüsse und oder schmand", "Walnüsse und oder Schmand")]
    [InlineData("walnüsse oder schmand", "Walnüsse & / oder Schmand")]
    [InlineData("walnüsse und oder o. schmand", "Walnüsse u./o. Schmand")]
    [InlineData("walnüsse u oder o schmand", "Walnüsse u/o Schmand")]
    [InlineData("walnüsse and oder or schmand", "Walnüsse and/or Schmand")]
    [InlineData("walnüsse und/ oder schmand", "Walnüsse und/ oder Schmand")]
    [InlineData("walnüsse oder schmand", "Walnüsse oder Schmand, gerne auch beides")]
    [InlineData("walnüsse oder schmand", "Walnüsse oder Schmand (auch beides)")]
    [InlineData("walnüsse oder schmand", "Walnüsse oder Schmand, je zur Hälfte")]
    [InlineData("walnüsse oder schmand", "Walnüsse oder Schmand, am besten gemischt")]
    [InlineData("walnüsse oder schmand", "Walnüsse oder Schmand, zusammen verrührt")]
    [InlineData("walnüsse oder schmand gemischt", "Walnüsse oder Schmand gemischt")]
    [InlineData("walnüsse oder ausserdem schmand", "Walnüsse oder ausserdem Schmand")]
    [InlineData("walnüsse oder zusätzlich schmand", "Walnüsse oder zusätzlich Schmand")]
    [InlineData("walnüsse oder schmand obendrauf", "Walnüsse oder Schmand obendrauf")]
    [InlineData("walnüsse oder schmand", "Walnüsse + Schmand oder nur eines")]
    [InlineData("walnüsse oder schmand", "Walnüsse oder Schmand (50:50)")]
    [InlineData("walnüsse oder schmand 1:1", "Walnüsse oder Schmand 1:1")]
    [InlineData("walnüsse oder schmand", "Walnüsse oder Schmand, 1 : 1")]
    [InlineData("walnüsse oder schmand", "Walnüsse oder Schmand (50/50)")]
    [InlineData("walnüsse oder schmand", "Walnüsse oder Schmand 60 / 40")]
    [InlineData("walnüsse oder schmand", "Walnüsse oder Schmand, 50 %")]
    [InlineData("walnüsse oder schmand", "Walnüsse oder Schmand, je 50 g")]
    [InlineData("walnüsse oder schmand", "Walnüsse oder Schmand, halbe-halbe")]
    public void LineThatAllowsBoth_KeepsWhatTheOtherFoodCarries(string canonical, string raw)
    {
        var swaps = FlagFor(canonical, raw).Alternatives ?? [];

        Assert.All(swaps.Where(s => s.ToDisplay == "Laktosefreier Schmand"), s => Assert.True(s.Remaining!.AnyTraits.HasFlag(FoodTraits.Walnut)));
        Assert.All(swaps.Where(s => s.ToDisplay == "Macadamianüsse"), s => Assert.True(s.Remaining!.AnyTraits.HasFlag(FoodTraits.Milk)));
        Assert.DoesNotContain(swaps, s => s.ToDisplay.Contains("und", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("nudeln {0} schmand oder walnüsse", "Macadamianüsse")]
    [InlineData("schmand oder walnüsse {0} nudeln", "Laktosefreier Schmand")]
    public void FurtherFoodNextToAChoice_StaysWhateverJoinsIt(string wording, string swap)
    {
        foreach (var joiner in Joiners)
        {
            var line = string.Format(System.Globalization.CultureInfo.InvariantCulture, wording, joiner).Replace("  ", " ", StringComparison.Ordinal);
            Assert.True(LeftBy(swap, line)?.AnyTraits.HasFlag(FoodTraits.Gluten) ?? true, line);
        }
    }

    [Theory]
    [InlineData("salami oder schmand", "100 g Salami, fein gewürfelt, oder 2 EL Schmand")]
    [InlineData("salami oder schmand", "Salami (ersatzweise Schmand), nach Belieben")]
    [InlineData("salami oder schmand", "Salami oder Schmand, je nach Geschmack")]
    [InlineData("salami oder schmand", "1/2 Becher Salami oder Schmand")]
    [InlineData("geräucherte salami oder schmand", "geräucherte Salami oder Schmand")]
    public void PlainChoiceWithAmountsAndCuts_StaysAChoice(string canonical, string raw) =>
        Assert.Equal(FoodTraits.None, LeftBy("Hähnchenbrust", canonical, raw)!.AnyTraits & FoodTraits.Milk);

    [Theory]
    [InlineData("tomate und/oder reis")]
    [InlineData("reis und/oder tomate")]
    [InlineData("tomate und / oder reis")]
    [InlineData("tomate oder/und reis")]
    [InlineData("tomate und oder o. reis")]
    public void AndOr_RatesEveryFood(string canonical) =>
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(canonical, canonical)?.Histamine.Class);

    [Theory]
    [InlineData("blubber und/oder reis", "Blubber und/oder Reis")]
    [InlineData("reis und/oder blubber", "Reis und/oder Blubber")]
    [InlineData("soppressate und/oder reis", "Soppressate und/oder Reis")]
    [InlineData("soppressate und/oder grüne oliven", "Soppressate und/oder grüne Oliven")]
    public void AndOr_NamesAFoodNobodyKnows(string canonical, string raw) =>
        Assert.Equal(KnowledgeGap.Unknown, Kb.GapOf(canonical, raw));

    [Theory]
    [InlineData("rote und/oder gelbe tomaten", "rote und/oder gelbe Tomaten", "rote oder gelbe tomaten")]
    [InlineData("rote oder gelbe tomaten", "rote und / oder gelbe Tomaten", "rote oder gelbe tomaten")]
    [InlineData("rote oder grüne tomaten", "rote oder grüne Tomaten, beides geht", "rote oder grüne tomaten")]
    [InlineData("rote oder grüne tomaten", "Rote oder grüne Tomaten, halb und halb", "rote oder grüne tomaten")]
    [InlineData("frische oder tk tomaten", "Frische oder TK Tomaten, beides geht", "frische oder tk tomaten")]
    [InlineData("frische und/oder getrocknete tomaten", "frische und/oder getrocknete Tomaten", "frische oder getrocknete tomaten")]
    [InlineData("reis mit roten und/oder gelben tomaten", "Reis mit roten und/oder gelben Tomaten", "reis mit roten oder gelben tomaten")]
    [InlineData("gelbe und/oder orange tomaten", "gelbe und/oder orange Tomaten", "gelbe oder orange tomaten")]
    [InlineData("tomaten frisch und/oder tk", "Tomaten frisch und/oder TK", "tomaten frisch oder tk")]
    [InlineData("tomate oder walnuss", "Tomate und / oder Walnuss", "tomate oder walnuss")]
    [InlineData("salami und/oder speck", "Salami und/oder Speck", "salami oder speck")]
    public void AndOr_OpensNoGapOfItsOwn(string canonical, string raw, string same)
    {
        Assert.NotEqual(KnowledgeGap.Unknown, Kb.GapOf(same, same));
        Assert.Equal(Kb.GapOf(same, same), Kb.GapOf(canonical, raw));
    }

    [Theory]
    [InlineData("reis oder schmand", "Reis oder Schmand, für beide Seiten", "Reis")]
    [InlineData("reis oder schmand", "Reis oder Schmand, davon die Hälfte zum Bestreichen", "Reis")]
    [InlineData("reis oder schmand", "Reis oder Schmand für die Pfanne und/oder Form", "Reis")]
    [InlineData("reis oder schmand", "Zum Braten und/oder Backen: Reis oder Schmand", "Reis")]
    [InlineData("reis oder schmand", "Reis zum Kochen und/oder Braten oder Schmand", "Reis")]
    public void RemarkThatSaysNothingAboutTheChoice_LeavesThePicks(string canonical, string raw, string pick) =>
        Assert.Equal(LactoseLoad.None, LeftBy(pick, canonical, raw)?.Lactose);
}
