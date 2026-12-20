namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Shown names of the Chefkoch audit of 2026-12-20 (docs/knowledge-base/accuracy-audits.md): a
/// line keeps its own food in the "Why?" breakdown while it takes the rating of a list entry
/// named for another one. A fixture with only the target entries keeps the test independent of
/// the full list.
/// </summary>
public class AuditThreeNamesTests
{
    private const string Fixture = """
        [
          { "name": "Quendel", "canonical_name": "thymian", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Quendel", "canonical_name": "quendel", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Pfeffer (schwarz)", "canonical_name": "pfeffer", "category": "Spices", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Pfeffer (weiss)", "canonical_name": "weisser pfeffer", "category": "Spices", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Hartkäse", "canonical_name": "emmentaler", "category": "Dairy", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Milch", "canonical_name": "vollmilch", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Sahne (Rahm)", "canonical_name": "sahne", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Frischmilch (pasteurisiert)", "canonical_name": "pasteurisierte milch", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly SighiProfileRepository Sighi = SighiProfileRepository.LoadFromJsonStrings(Fixture, "[]");

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(Sighi);

    [Theory]
    [InlineData("thymian", "Thymian")]
    [InlineData("emmentaler", "Emmentaler")]
    [InlineData("vollmilch", "Vollmilch")]
    [InlineData("quendel", "Quendel")]
    [InlineData("sahne", "Sahne (Rahm)")]
    [InlineData("pfeffer", "Pfeffer (schwarz)")]
    [InlineData("pasteurisierte milch", "Frischmilch (pasteurisiert)")]
    public void OwnNameIsShownWhenTheListNamesAnotherFood(string canonical, string shown) =>
        Assert.Equal(shown, Kb.DisplayName(canonical));

    [Theory]
    [InlineData("schwarzer pfeffer")]
    [InlineData("grüner pfeffer")]
    [InlineData("Bunter Pfeffer")]
    public void ColourWithoutAnEntryOfItsOwnShowsTheFoodItIsRatedBy(string canonical) =>
        Assert.Equal("Pfeffer (schwarz)", Kb.DisplayName(canonical));

    [Fact]
    public void LineInCapitalsKeepsTheTranslatableName()
    {
        var cheese = new Domain.RecipeIngredient("100 g EMMENTALER", "emmentaler", null, Domain.StructuralRole.Supporting);
        Assert.Equal("Emmentaler", new Domain.RecipeScorer(Kb, Kb).CollectFlags([cheese]).Single().DisplayName);
    }

    [Fact]
    public void OwnNameKeepsTheListRating() =>
        Assert.Equal(Sighi.HistamineOf("quendel"), Kb.LookupProfile("thymian")?.Histamine);

    [Theory]
    [InlineData("weißer pfeffer")]
    [InlineData("weisser pfeffer")]
    public void WhitePepperFindsItsOwnEntry(string canonical)
    {
        Assert.Equal("Pfeffer (weiss)", Kb.DisplayName(canonical));
        Assert.Equal(Domain.ToleranceClass.Avoid, Sighi.HistamineOf(canonical)?.Class);
    }
}
