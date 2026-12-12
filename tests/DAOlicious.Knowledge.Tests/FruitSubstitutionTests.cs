using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// The histamine list rates strawberries, banana, pineapple, kiwi and orange as "avoid" and
/// blueberries, blackberries, redcurrants and apple as well tolerated, so each of these fruits
/// gets a well-tolerated fruit as a histamine swap, never on a line that defines the dish
/// (strawberry tart, banana bread).
/// </summary>
public sealed class FruitSubstitutionTests
{
    /// <summary>Rows shaped like the list's own entries (the full list stays private, ADR 0016).</summary>
    private const string SighiJson = """
        [
          { "name": "Erdbeeren", "canonical_name": "erdbeere", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": ["OtherBiogenicAmines", "HistamineLiberator"], "freshness_dependent": false },
          { "name": "Banane", "canonical_name": "banane", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": ["OtherBiogenicAmines"], "freshness_dependent": false },
          { "name": "Ananas", "canonical_name": "ananas", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": ["OtherBiogenicAmines", "HistamineLiberator"], "freshness_dependent": false },
          { "name": "Kiwi", "canonical_name": "kiwi", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Orangen", "canonical_name": "orange", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": ["OtherBiogenicAmines", "HistamineLiberator"], "freshness_dependent": false },
          { "name": "Heidelbeere", "canonical_name": "heidelbeere", "category": "FruitsNutsSeeds", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Brombeere", "canonical_name": "brombeere", "category": "FruitsNutsSeeds", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Rote Johannisbeeren", "canonical_name": "rote johannisbeere", "category": "FruitsNutsSeeds", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Apfel", "canonical_name": "apfel", "category": "FruitsNutsSeeds", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb =
        KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(SighiJson, "[]"));

    private static readonly IntoleranceSettings Histamine = new(true, false, true);

    [Theory]
    [InlineData("erdbeere", "Heidelbeeren")]
    [InlineData("erdbeere", "Brombeeren")]
    [InlineData("banane", "Heidelbeeren")]
    [InlineData("ananas", "Apfel")]
    [InlineData("kiwi", "Rote Johannisbeeren")]
    [InlineData("kiwi", "Heidelbeeren")]
    [InlineData("kiwis", "Rote Johannisbeeren")]
    [InlineData("orange", "Apfel")]
    public void HistamineFruit_GetsWellToleratedFruit_InAnyContext(string canonical, string swap)
    {
        foreach (var context in Enum.GetValues<CookingContext>())
        {
            var found = Assert.Single(Kb.FindAll(canonical, canonical, context), s => s.ToDisplay == swap);
            Assert.True(found.Fixes!.Histamine);
            Assert.True(found.NotWhenDefining);
            Assert.Equal(SubstitutionQuality.Noticeable, found.Quality);
        }
    }

    [Fact]
    public void BananaInBatter_GetsGratedAppleFirst()
    {
        var swaps = Kb.FindAll("banane", "Banane", CookingContext.Baking);

        Assert.Equal("Geriebener Apfel", swaps[0].ToDisplay);
        Assert.DoesNotContain(Kb.FindAll("banane", "Banane", CookingContext.RawTopping), s => s.ToDisplay == "Geriebener Apfel");
    }

    [Theory]
    [InlineData("heidelbeere", "Heidelbeere")]
    [InlineData("brombeere", "Brombeere")]
    [InlineData("rote johannisbeere", "Rote Johannisbeeren")]
    [InlineData("apfel", "Apfel")]
    public void EverySwap_IsWellToleratedOnTheList(string canonical, string display) =>
        Assert.Equal(ToleranceClass.WellTolerated, Kb.LookupProfile(canonical, display)!.Histamine.Class);

    [Theory]
    [InlineData("2 Erdbeeren", "erdbeere", "Heidelbeeren")]
    [InlineData("1 Banane", "banane", "Heidelbeeren")]
    [InlineData("1 Kiwi", "kiwi", "Rote Johannisbeeren")]
    public void ToppingFruit_TurnsYellow(string raw, string canonical, string swap)
    {
        var assessment = Score(new RecipeIngredient(raw, canonical, null, StructuralRole.Supporting, CookingContext.RawTopping));

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal(swap, assessment.Flags.Single().SuggestedSubstitution?.ToDisplay);
    }

    [Theory]
    [InlineData("500 g Erdbeeren", "erdbeere", CookingContext.Baking)]
    [InlineData("3 reife Bananen", "banane", CookingContext.Baking)]
    public void FruitDefiningTheDish_KeepsNoSwap(string raw, string canonical, CookingContext context)
    {
        var assessment = Score(new RecipeIngredient(raw, canonical, null, StructuralRole.Defining, context));
        var flag = assessment.Flags.Single();

        Assert.Equal(Verdict.Red, assessment.Verdict);
        Assert.Null(flag.SuggestedSubstitution);
        Assert.DoesNotContain(flag.Alternatives!, s => s.Fixes?.Histamine == true);
    }

    private static RecipeAssessment Score(RecipeIngredient ingredient) =>
        new RecipeScorer(Kb, Kb).Score([ingredient], Histamine);
}
