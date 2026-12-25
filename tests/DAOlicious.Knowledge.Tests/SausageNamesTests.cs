using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>Cervelat, Wiener and Frankfurter under all their names, and of which animal they are [WURST].</summary>
public class SausageNamesTests
{
    private const FoodTraits Kinds = FoodTraits.MammalMeat | FoodTraits.Pork;

    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("4 Wiener")]
    [InlineData("4 Paar Wiener")]
    [InlineData("4 Wiener (à 50 g)")]
    [InlineData("4 Wiener klein geschnitten")]
    [InlineData("4 Wiener - in Scheiben")]
    [InlineData("4 Mini-Wiener")]
    [InlineData("Wiener 200 g")]
    [InlineData("Wiener, 4 Stück")]
    [InlineData("4 \"Wiener\"")]
    [InlineData("1 Wiener am Stück")]
    [InlineData("2 Wiener pro Person")]
    [InlineData("4 Kräuter-Wiener")]
    [InlineData("4 Semmeln, 4 Wiener")]
    [InlineData("4 Wienerle")]
    [InlineData("4 Frankfurterli")]
    [InlineData("4 Geflügelwiener")]
    [InlineData("4 Geflügel Wiener")]
    [InlineData("4 Wiener vom Geflügel")]
    [InlineData("4 Putenfrankfurter")]
    [InlineData("2 Poulet-Cervelat")]
    [InlineData("2 Hühnercervelats")]
    [InlineData("2 Truthahn Servelas")]
    [InlineData("2 Cervelat vom Poulet")]
    [InlineData("2 Cervelats aus Schweizer Poulet")]
    [InlineData("100 g Puten-Zervelatwurst")]
    [InlineData("100 g Zervelatwurst vom Geflügel")]
    [InlineData("100 g Cervelatwurst vom Geflügel")]
    [InlineData("100 g Cervelat-Wurst aus Putenfleisch")]
    [InlineData("4 Wiener heiß")]
    [InlineData("4 Wiener extra dick")]
    [InlineData("4 Wiener, für 4 Personen")]
    [InlineData("4 Wiener für Hot Dogs")]
    [InlineData("Für 4 Personen: 4 Wiener")]
    [InlineData("Für 4 Personen 4 Wiener")]
    [InlineData("4 Wiener klein und fein geschnitten")]
    [InlineData("4 Brötchen, 4 Wiener")]
    [InlineData("2 Bio Wiener TK")]
    [InlineData("2 Poulet-Landjäger")]
    [InlineData("2 Geflügelsalsiz")]
    public void SausageOfNoMammal_DependsOnTheProduct(string line)
    {
        var match = Matcher.Match(line);

        Assert.Equal(FoodTraits.Meat, match.Contains & (FoodTraits.Meat | Kinds));
        Assert.Equal(Kinds, match.MayContain & Kinds);
    }

    [Theory]
    [InlineData("4 Cervelas")]
    [InlineData("2 Servela")]
    [InlineData("1 Zervelat")]
    [InlineData("4 Rindswiener")]
    [InlineData("4 Wiener vom Rind")]
    [InlineData("2 Kalbs-Cervelas")]
    [InlineData("2 Cervelat oder Poulet-Cervelat")]
    [InlineData("2 Cervelats, 200 g Poulet")]
    [InlineData("2 Cervelat und Poulet")]
    [InlineData("2 Cervelat mit Poulet")]
    [InlineData("200 g Cervelat/Poulet")]
    [InlineData("200 g Poulet / Cervelat")]
    [InlineData("200 g Cervelat - Poulet")]
    [InlineData("200 g Poulet \u2013 Cervelat")]
    [InlineData("2 Cervelat/Poulet-Cervelat")]
    [InlineData("4 Geflügel-Kalbswienerli")]
    [InlineData("4 Kalbs-Wienerli (80 % Kalbfleisch)")]
    [InlineData("4 Kalbs-Wienerli vom Kalb")]
    [InlineData("4 Kalbswienerli (80 % Kalbfleisch)")]
    [InlineData("4 Kalbswienerli vom Kalb")]
    [InlineData("4 Kalbswiener vom Kalb")]
    [InlineData("2 Kalbsbratwürste (80 % Kalbfleisch)")]
    [InlineData("2 Kalbs-Bratwurst vom Kalb")]
    [InlineData("2 Kalbswürste vom Kalb")]
    [InlineData("100 g Kalbsleberwurst vom Kalb")]
    [InlineData("200 g Kalbsbrät vom Kalb")]
    public void SausageOfAMammal_KeepsMammalMeatAndMayBePork(string line)
    {
        var match = Matcher.Match(line);

        Assert.Equal(FoodTraits.MammalMeat, match.Contains & Kinds);
        Assert.Equal(FoodTraits.Pork, match.MayContain & Kinds);
    }

    [Fact]
    public void CanonicalNameWithoutTheAnimal_LeavesTheWordToTheLine()
    {
        var match = Matcher.Match("cervelats", "2 Cervelats (Poulet)");

        Assert.Equal(FoodTraits.None, match.Contains & Kinds);
        Assert.Equal(Kinds, match.MayContain & Kinds);
    }

    [Theory]
    [InlineData("1 heller Wiener Boden")]
    [InlineData("1 Wienerboden")]
    [InlineData("250 g Wiener Griessler")]
    [InlineData("1 Wiener Melange")]
    [InlineData("1 Tasse Kaffee, Wiener Art")]
    [InlineData("4 Wiener Brötchen")]
    [InlineData("1 Frankfurter Kranz")]
    [InlineData("1 Bund Frankfurter Kräuter")]
    [InlineData("1 Bund Frankfurter 7 Kräuter")]
    [InlineData("1 Packung Frankfurter \"Grüne Soße\"")]
    [InlineData("1 Packung Grüne Soße (Frankfurter)")]
    [InlineData("1 Bund Kräuter, Frankfurter")]
    [InlineData("250 g Wiener Bio-Griessler")]
    [InlineData("250 g Griessler (Wiener)")]
    [InlineData("250 g Mehl, Wiener")]
    [InlineData("1 Tortenboden (Wiener)")]
    [InlineData("4 vegane Wiener")]
    [InlineData("4 Tofu-Wiener")]
    [InlineData("1 Bund Frankfurter Bio Kräuter")]
    [InlineData("1 Bund Frankfurter TK Kräuter")]
    [InlineData("1 Bund Frankfurter frisch gehackte Kräuter")]
    [InlineData("250 g Wiener extra griffiges Mehl")]
    [InlineData("250 g Wiener extra fein gemahlenes Mehl")]
    [InlineData("2 EL Senf für Wiener")]
    [InlineData("2 EL Senf für 4 heiße Wiener")]
    [InlineData("2 EL Senf für die Wiener")]
    [InlineData("2 EL Senf für Wiener und Frankfurter")]
    [InlineData("4 Semmeln für Wiener")]
    [InlineData("4 Semmeln für Frankfurterli")]
    [InlineData("2 EL Senf für Servelas")]
    [InlineData("4 Brötchen (Wiener)")]
    public void CityWordOrPlantSausage_IsNoMeat(string line)
    {
        var match = Matcher.Match(line);

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & (FoodTraits.Meat | Kinds));
    }

    /// <summary>The salad may hold bacon by itself, so the city word must only add nothing to it.</summary>
    [Fact]
    public void CityWordBehindAPotatoSalad_AddsNothing()
    {
        var salad = Matcher.Match("500 g Kartoffelsalat");
        var match = Matcher.Match("500 g Kartoffelsalat (Wiener)");

        Assert.Equal((salad.Contains, salad.MayContain), (match.Contains, match.MayContain));
    }

    [Theory]
    [InlineData("Wiener Schnitzel vom Kalb")]
    [InlineData("Wiener-Schnitzel vom Kalb")]
    [InlineData("Kalbsschnitzel nach Wiener Art")]
    [InlineData("Wiener Bio Schnitzel vom Kalb")]
    public void WienerSchnitzelOfVeal_IsNoSausage(string line) =>
        Assert.Equal(FoodTraits.None, Matcher.Match(line).MayContain & FoodTraits.Pork);

    [Theory]
    [InlineData("4 Kalbswiener")]
    [InlineData("4 Kalbs-Wiener")]
    [InlineData("4 Kalbs Wienerli")]
    public void VealWiener_MayHoldMilk(string line) =>
        Assert.True(Matcher.Match(line).MayContain.HasFlag(FoodTraits.Milk));

    [Theory]
    [InlineData("wiener")]
    [InlineData("geflügelwiener")]
    [InlineData("rinds-wiener")]
    [InlineData("frankfurter")]
    [InlineData("poulet cervelas")]
    [InlineData("cervelat vom poulet")]
    [InlineData("wiener vom geflügel")]
    [InlineData("cervelat vom schwein")]
    [InlineData("wiener vom lamm")]
    [InlineData("wurst vom rind")]
    [InlineData("salami aus rindfleisch")]
    public void Histamine_IsThatOfTheSausageNotOfFreshMeat(string canonical)
    {
        if (!TestSighi.HasFullList)
        {
            return; // the demo list has no sausages
        }

        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, canonical));
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(canonical)?.Histamine.Class);
    }

    [Theory]
    [InlineData("chipolata", "chipolata vom kalb")]
    [InlineData("cipollata", "cipollata vom kalb")]
    [InlineData("brät", "brät vom kalb")]
    [InlineData("kalbswurst", "kalbswurst vom kalb")]
    public void Histamine_OfASausageDoesNotDependOnTheAnimalBehind(string sausage, string canonical)
    {
        Assert.Equal(Kb.GapOf(sausage, sausage), Kb.GapOf(canonical, canonical));
        Assert.Equal(Kb.LookupProfile(sausage)?.Histamine, Kb.LookupProfile(canonical)?.Histamine);
    }

    /// <summary>Only the animal leaves the name: what stands behind it is still eaten.</summary>
    [Theory]
    [InlineData("bratwurst vom kalb mit tomatensauce", "bratwurst mit tomatensauce")]
    [InlineData("cordon bleu vom kalb mit tomatensauce", "tomatensauce")]
    [InlineData("cordon bleu vom kalb mit rohschinken", "rohschinken")]
    [InlineData("cervelat aus tofu mit rohschinken", "rohschinken")]
    [InlineData("wurst aus rohschinken", "rohschinken")]
    [InlineData("bratwürste vom schwein", "bratwurst")]
    [InlineData("bockwürste vom schwein", "bockwurst")]
    [InlineData("cordon bleu vom schwein", "schwein")]
    [InlineData("saltimbocca vom schwein", "schwein")]
    public void Histamine_OfTheRestOfTheNameStays(string canonical, string sameAs)
    {
        if (!TestSighi.HasFullList)
        {
            return; // the demo list lacks most of these foods
        }

        Assert.False(Kb.GapOf(canonical, canonical) is KnowledgeGap.Histamine or KnowledgeGap.Unknown);
        Assert.NotEqual(ToleranceClass.WellTolerated, Kb.LookupProfile(canonical)?.Histamine.Class);
        // Next to a food that is always a problem, the veal keeps its hint to buy it fresh.
        Assert.Equal(WithoutFreshHint(sameAs), WithoutFreshHint(canonical));

        static HistamineProfile? WithoutFreshHint(string name)
        {
            return Kb.LookupProfile(name)?.Histamine is { } histamine ? histamine with { FreshnessDependent = false } : null;
        }
    }

    /// <summary>Nobody rated the sausage itself, so the line warns of what comes along and stays open.</summary>
    [Theory]
    [InlineData("bockwürstli vom kalb", "tomatensauce")]
    [InlineData("bockwürstli vom kalb", "sauerkraut")]
    [InlineData("bockwürstli aus schweizer kalbfleisch", "sauerkraut")]
    public void UnratedSausage_KeepsItsGapNextToARatedFood(string sausage, string company)
    {
        if (!TestSighi.HasFullList)
        {
            return;
        }

        var line = $"{sausage} mit {company}";
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(sausage, sausage));
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(line, line));
        Assert.Equal(Kb.LookupProfile(company)?.Histamine, Kb.LookupProfile(line)?.Histamine);
    }
}
