using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// A line that joins several foods ("Salz und Pfeffer", "Tomaten und Gurken") is rated by every
/// food it names, not only by its last word; real products stay whole.
/// </summary>
public class JoinedFoodsTests
{
    private const string SighiFixture = """
        [
          { "name": "Tomate", "canonical_name": "tomate", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Gurke", "canonical_name": "gurke", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Pfeffer", "canonical_name": "pfeffer", "category": "Spices", "class": "Uncertain", "mechanisms": [], "freshness_dependent": false },
          { "name": "Hartkäse", "canonical_name": "hartkäse", "category": "Dairy", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(
        SighiProfileRepository.LoadFromJsonStrings(SighiFixture, "[]"));

    [Theory]
    [InlineData("salz und pfeffer", new[] { "salz", "pfeffer" })]
    [InlineData("meersalz & pfeffer", new[] { "meersalz", "pfeffer" })]
    [InlineData("tofu-würstchen und 2 schnitzel", new[] { "tofu-würstchen", "schnitzel" })]
    [InlineData("öl und salz und pfeffer", new[] { "öl", "salz", "pfeffer" })]
    public void Parts_SplitsAtTheJoiner(string canonical, string[] expected) =>
        Assert.Equal(expected, JoinedFoods.Parts(canonical));

    [Theory]
    [InlineData("salz- und pfeffermischung")] // suspended compound: one product
    [InlineData("pfeffer")]
    [InlineData("rundkornreis")] // "und" inside a word
    [InlineData("salz und 2")] // no food after the joiner
    public void Parts_KeepsOneFoodWhole(string canonical) =>
        Assert.Empty(JoinedFoods.Parts(canonical));

    [Fact]
    public void FirstFood_CountsToo_NotOnlyTheLastWord()
    {
        var profile = Kb.LookupProfile("tomaten und gurken", "Tomaten und Gurken");

        Assert.NotNull(profile);
        Assert.Equal(ToleranceClass.Avoid, profile.Histamine.Class);
        Assert.True(profile.Histamine.Mechanisms.HasFlag(HistamineMechanisms.HistamineLiberator));
    }

    [Fact]
    public void NeutralPart_LeavesTheOtherFoodsRating()
    {
        var profile = Kb.LookupProfile("salz und pfeffer", "Salz und Pfeffer");

        Assert.NotNull(profile);
        Assert.Equal(ToleranceClass.Uncertain, profile.Histamine.Class);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf("salz und pfeffer", "Salz und Pfeffer"));
    }

    [Fact]
    public void LactoseOfAnyPart_Counts()
    {
        var profile = Kb.LookupProfile("salz und sahne", "Salz und Sahne");

        Assert.NotNull(profile);
        Assert.NotEqual(LactoseLoad.None, profile.Lactose.Load);
    }

    /// <summary>The names the ingest writes for "Rahm, laktosefrei, Zucker" (comma_lists.py).</summary>
    [Theory]
    [InlineData("laktosefrei rahm und zucker", "Rahm, laktosefrei, Zucker", LactoseLoad.None)]
    [InlineData("vegan rahm und zucker", "Rahm, vegan, Zucker", LactoseLoad.None)]
    [InlineData("laktosefrei milch und rahm", "Milch (laktosefrei), Rahm", LactoseLoad.High)]
    public void LactoseFree_HoldsOnlyForItsFood(string canonical, string raw, LactoseLoad expected)
    {
        var profile = Kb.LookupProfile(canonical, raw);

        Assert.NotNull(profile);
        Assert.Equal(expected, profile.Lactose.Load);
    }

    /// <summary>Aged cheese ripens with or without its lactose; a vegan one is another food.</summary>
    [Theory]
    [InlineData("laktosefrei parmesan und salz", ToleranceClass.Avoid, KnowledgeGap.None)]
    [InlineData("laktosefreier parmesan", ToleranceClass.Avoid, KnowledgeGap.None)]
    [InlineData("geriebener laktosefreier parmesan", ToleranceClass.Avoid, KnowledgeGap.None)]
    [InlineData("vegan parmesan und salz", ToleranceClass.WellTolerated, KnowledgeGap.Histamine)]
    [InlineData("laktosefreier veganer parmesan", ToleranceClass.WellTolerated, KnowledgeGap.Histamine)]
    public void LactoseFree_KeepsTheHistamineOfItsFood(string canonical, ToleranceClass histamine, KnowledgeGap gap)
    {
        var profile = Kb.LookupProfile(canonical, canonical);

        Assert.NotNull(profile);
        Assert.Equal(histamine, profile.Histamine.Class);
        Assert.Equal(LactoseLoad.None, profile.Lactose.Load);
        Assert.Equal(gap, Kb.GapOf(canonical, canonical));
    }

    [Theory]
    [InlineData("salz und asant", KnowledgeGap.Unknown)] // one food no list knows
    [InlineData("gurken und weizenmehl", KnowledgeGap.Histamine)] // flour: traits known, not on this list
    [InlineData("tomaten und gurken", KnowledgeGap.None)]
    public void Gap_IsTheWorstOfTheFoods(string canonical, KnowledgeGap expected) =>
        Assert.Equal(expected, Kb.GapOf(canonical, canonical));
}
