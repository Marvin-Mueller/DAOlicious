using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// A powder or paste of several foods is rated by the strictest, not by the last one. Small fixture with made-up
/// classes, so the tests run without the full list (ADR 0016) and say nothing about it.
/// </summary>
public class PowderOfFoodsTests
{
    private const string SighiFixtureJson = """
        [
          { "name": "Tomate", "canonical_name": "tomate", "category": "Other", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Paprika", "canonical_name": "paprika", "category": "Other", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Basilikum", "canonical_name": "basilikum", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Zwiebel", "canonical_name": "zwiebel", "category": "Other", "class": "Uncertain", "mechanisms": ["OtherBiogenicAmines"], "freshness_dependent": false },
          { "name": "Zwiebelpulver", "canonical_name": "zwiebelpulver", "category": "Other", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Kirsche", "canonical_name": "kirsche", "category": "Other", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Kirsch", "canonical_name": "kirsch", "category": "Other", "class": "Avoid", "mechanisms": ["DaoInhibitor"], "freshness_dependent": false },
          { "name": "Milch", "canonical_name": "milch", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Milchpulver", "canonical_name": "milchpulver", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Buttermilch", "canonical_name": "buttermilch", "category": "Dairy", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Butter", "canonical_name": "butter", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Zitrone", "canonical_name": "zitrone", "category": "Other", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Ei", "canonical_name": "ei", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Eier", "canonical_name": "eier", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Spinat", "canonical_name": "spinat", "category": "Other", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Kürbis", "canonical_name": "kürbis", "category": "Other", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Tomatenmark", "canonical_name": "tomatenmark", "category": "Other", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Agar-Agar", "canonical_name": "agar-agar", "category": "Other", "class": "Uncertain", "mechanisms": ["OtherBiogenicAmines"], "freshness_dependent": false },
          { "name": "Vanillearoma", "canonical_name": "vanillearoma", "category": "Other", "class": "Uncertain", "mechanisms": ["OtherBiogenicAmines"], "freshness_dependent": false },
          { "name": "Pfeffer", "canonical_name": "pfeffer", "category": "Spices", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Pistazie", "canonical_name": "pistazie", "category": "Other", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Speck", "canonical_name": "speck", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Lachs", "canonical_name": "lachs", "category": "Fish", "class": "Uncertain", "mechanisms": ["HighHistamineContent"], "freshness_dependent": true },
          { "name": "Walnuss", "canonical_name": "walnuss", "category": "Other", "class": "Avoid", "mechanisms": ["OtherBiogenicAmines"], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(SighiFixtureJson, "[]"));

    private static HistamineProfile? Histamine(string name) => Kb.LookupProfile(name, name)?.Histamine;

    private static bool IsOpen(string name) => Kb.GapOf(name, name) is KnowledgeGap.Histamine or KnowledgeGap.Unknown;

    [Theory]
    [InlineData("tomaten-paprika-paste")]
    [InlineData("paprika-tomaten-paste")]
    [InlineData("tomaten-paprikapaste")]
    [InlineData("tomaten paprika paste")]
    [InlineData("tomaten/paprika-paste")]
    [InlineData("tomaten - paprika - paste")]
    [InlineData("milde tomaten-paprika-paste")]
    [InlineData("tomaten-paprika-paste ohne zucker")]
    [InlineData("paprika-tomaten-basilikum-paste")]
    [InlineData("tomaten-basilikum-pulver")]
    [InlineData("tomaten-basilikum-granulat")]
    [InlineData("tomaten-basilikum-würfel")]
    // Powders with an entry of their own hide the food in front no less.
    [InlineData("tomaten-milchpulver")]
    [InlineData("tomaten-zwiebelpulver")]
    // Both foods stand on the allergen-free list, which also takes them for one word.
    [InlineData("spinat-basilikum-paste")]
    [InlineData("spinat-kürbis-pulver")]
    // "Ei" is no plural ending of the food in front.
    [InlineData("walnuss-ei-paste")]
    [InlineData("walnuss-tomaten-mark-paste")]
    [InlineData("butter milch paste")]
    // The lookup goes by the fish, wherever it stands.
    [InlineData("lachs-speck-paste")]
    public void StrictestFood_RatesThePowder(string name)
    {
        Assert.Equal(ToleranceClass.Avoid, Histamine(name)?.Class);
        Assert.False(IsOpen(name));
    }

    [Theory]
    [InlineData("paprika-basilikum-paste")]
    [InlineData("kirsch-paprika-pulver")]
    [InlineData("tomaten-freie paprika-paste")]
    [InlineData("glutenfreier paprika-basilikum-würfel")]
    [InlineData("bio-zwiebelpulver")]
    [InlineData("zitronen-gras-paprika-paste")]
    [InlineData("zitronen gras paprika paste")]
    [InlineData("butter/milch-pulver")]
    [InlineData("butter-milch-freie paprika-paste")]
    [InlineData("tomaten-zitronen-freie paprika-paste")]
    [InlineData("tomaten freie paprika-paste")]
    [InlineData("tomaten-loses paprika-pulver")]
    [InlineData("tomaten-arme paprika-paste")]
    [InlineData("frei von tomaten paprika-paste")]
    // The powder has a milder entry than the food, and it counts at either end.
    [InlineData("zwiebel-paprika-pulver")]
    [InlineData("paprika-zwiebel-pulver")]
    public void WithoutAStricterFood_StaysWellTolerated(string name) =>
        Assert.Equal(ToleranceClass.WellTolerated, Histamine(name)?.Class);

    [Theory]
    [InlineData("vegane speck-paprika-paste")]
    [InlineData("vegane buttermilch-paprika-paste")]
    [InlineData("pistazien für tomaten-paprika-paste")]
    public void FoodThatIsNotInThePowder_DoesNotCount(string name) => Assert.NotEqual(ToleranceClass.Avoid, Histamine(name)?.Class);

    [Fact]
    public void VegetarianPowder_StillHoldsItsMilk() =>
        Assert.Equal(ToleranceClass.Avoid, Histamine("vegetarische buttermilch-paprika-paste")?.Class);

    [Fact]
    public void TwoWordsOfOneFood_AreThatFood() =>
        Assert.Equal(ToleranceClass.Avoid, Histamine("butter-milch-pulver")?.Class);

    [Fact]
    public void EveryFood_GivesItsMechanisms() =>
        Assert.Equal(
            HistamineMechanisms.HistamineLiberator | HistamineMechanisms.OtherBiogenicAmines,
            Histamine("tomaten-zwiebel-paste")?.Mechanisms);

    [Fact]
    public void UnratedLastFood_KeepsTheWarningButNoMilderRating()
    {
        Assert.Equal(ToleranceClass.Avoid, Histamine("tomaten-blubber-paste")?.Class);
        Assert.True(IsOpen("tomaten-blubber-paste"));
        Assert.True(IsOpen("tomaten-blubber-paste ohne haut mit paprika"));
        Assert.True(IsOpen("tomaten-blubber-paste mit oder ohne basilikum"));
        Assert.True(IsOpen("paprika-blubber-paste"));
        Assert.Equal(ToleranceClass.Avoid, Histamine("lachs-speck-soßen-pulver")?.Class);
        Assert.True(IsOpen("zwiebel-blubber-paste"));
    }

    /// <summary>What was done to the powder stands behind it, and the gap must not get lost with it.</summary>
    [Theory]
    [InlineData("speck-blubber-würfel gekocht mit oder ohne paprika")]
    [InlineData("walnuss-blubber-paste gekocht mit oder ohne paprika")]
    [InlineData("walnuss-blubber-paste fein mit oder ohne paprika")]
    public void UnratedLastFood_StaysOpenWithWordsBehindThePowder(string name)
    {
        Assert.Equal(ToleranceClass.Avoid, Histamine(name)?.Class);
        Assert.True(IsOpen(name));
    }

    [Theory]
    [InlineData("agar-agar-pulver", ToleranceClass.Uncertain)]
    [InlineData("agar-agarpulver", ToleranceClass.Uncertain)]
    [InlineData("vanille-puddingpulver", ToleranceClass.Uncertain)]
    [InlineData("vanille-pudding-pulver", ToleranceClass.Uncertain)]
    [InlineData("vanille pudding pulver", ToleranceClass.Uncertain)]
    [InlineData("tomaten-agar-agar-pulver", ToleranceClass.Avoid)]
    [InlineData("pistazien-kern-paste", ToleranceClass.WellTolerated)]
    [InlineData("lachs-soßen-pulver", ToleranceClass.Uncertain)]
    public void PowderTheListsKnowAsAWhole_IsNoGap(string name, ToleranceClass expected)
    {
        Assert.Equal(expected, Histamine(name)?.Class);
        Assert.False(IsOpen(name));
    }

    /// <summary>Nobody rated these spices, and their last word alone would be pepper.</summary>
    [Theory]
    [InlineData("rosa-pfeffer-pulver")]
    [InlineData("rosa pfeffer pulver")]
    [InlineData("rosa-pfeffer-paste")]
    [InlineData("jamaika-pfeffer-pulver")]
    [InlineData("lang-pfeffer-pulver")]
    [InlineData("paprika-rosa-pfeffer-paste")]
    public void SpiceThatIsNoPepper_StaysOpen(string name)
    {
        Assert.NotEqual(ToleranceClass.Avoid, Histamine(name)?.Class);
        Assert.True(IsOpen(name));
    }

    [Fact]
    public void ShortLastFood_IsRatedByItsOwnEntry()
    {
        Assert.False(IsOpen("paprika-ei-paste"));
        Assert.True(IsOpen("blubber-ei-paste"));
    }

    [Fact]
    public void SaltAsLastFood_IsNoGap() => Assert.False(IsOpen("lachs-salz-paste"));

    [Theory]
    [InlineData("walnuss-tomaten-paste")]
    [InlineData("tomaten-walnuss-paste")]
    [InlineData("walnuss-tomaten-paste ohne zucker")]
    [InlineData("walnuss-tomaten-paste mit basilikum")]
    [InlineData("walnuss-tomaten-paste gekocht")]
    [InlineData("walnuss-tomaten-paste fein")]
    [InlineData("walnuss-tomaten-paste fein gewürzt mit basilikum")]
    [InlineData("walnuss-butter-milch-pulver")]
    [InlineData("walnuss-tomaten-mark-paste")]
    public void SwapOfOneFood_DoesNotSettleTheHistamineOfTheOther(string name)
    {
        Assert.Contains(Kb.FindAll("walnuss", "walnuss", CookingContext.Any), s => s.Fixes is { Histamine: true });
        Assert.DoesNotContain(Kb.FindAll(name, name, CookingContext.Any), s => s.Fixes is null or { Histamine: true });
    }

    [Theory]
    [InlineData("tomaten-ersatz-pulver")]
    [InlineData("paprika-tomaten-ersatz-pulver")]
    public void Substitute_IsNotRatedAsTheFoodItReplaces(string name)
    {
        Assert.NotEqual(ToleranceClass.Avoid, Histamine(name)?.Class);
        Assert.True(IsOpen(name));
    }
}
