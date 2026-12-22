using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// A food the histamine list knows is no knowledge gap, so without a trait entry of its own its
/// allergens would be lost without a trace and the recipe would be Green for the person who
/// avoids them. The list rates these regional names as well tolerated.
/// </summary>
public class HistamineListAllergenTests
{
    private const string Fixture = """
        [
          { "name": "Teigwaren", "canonical_name": "teigwaren", "category": "Grains", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Obers", "canonical_name": "obers", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Schlagobers", "canonical_name": "schlagobers", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Topfen", "canonical_name": "topfen", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Wild", "canonical_name": "wild", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(
        SighiProfileRepository.LoadFromJsonStrings(Fixture, "[]"));

    private static readonly RecipeScorer Scorer = new(Kb, Kb);

    [Theory]
    [InlineData("spätzli", FoodTraits.Gluten)]
    [InlineData("spätzli", FoodTraits.Egg)]
    [InlineData("knöpfli", FoodTraits.Gluten)]
    [InlineData("knöpfli", FoodTraits.Egg)]
    [InlineData("obers", FoodTraits.Milk)]
    [InlineData("schlagobers", FoodTraits.Milk)]
    [InlineData("topfen", FoodTraits.Milk)]
    [InlineData("wild", FoodTraits.MammalMeat)]
    public void AvoidedAllergen_IsNeverGreen(string name, FoodTraits avoid) =>
        Assert.NotEqual(Verdict.Green, VerdictFor(name, new(HistamineActive: false, LactoseActive: false, AssumeFresh: true, Avoid: avoid)));

    [Theory]
    [InlineData("obers")]
    [InlineData("schlagobers")]
    [InlineData("topfen")]
    public void Lactose_IsNeverGreen(string name) =>
        Assert.NotEqual(Verdict.Green, VerdictFor(name, new(HistamineActive: false, LactoseActive: true, AssumeFresh: true)));

    [Theory]
    [InlineData("brombeere", "200 g Brombeeren, wild")]
    [InlineData("strauss petersilie", "1 Strauss Petersilie")]
    public void WordThatOnlyDescribesTheLine_IsNoMeat(string name, string raw) =>
        Assert.False(TraitMatcher.LoadEmbedded().Match(name, raw).Contains.HasFlag(FoodTraits.Meat));

    [Fact]
    public void LabelWordWithHyphen_BringsNoGluten() =>
        Assert.False(TraitMatcher.LoadEmbedded().Match("reismehl", "Reismehl (gluten-frei)").Contains.HasFlag(FoodTraits.Gluten));

    private static Verdict VerdictFor(string name, IntoleranceSettings settings) =>
        Scorer.Score([new RecipeIngredient($"250 g {name}", name, null, StructuralRole.Supporting, CookingContext.Any)], settings).Verdict;
}
