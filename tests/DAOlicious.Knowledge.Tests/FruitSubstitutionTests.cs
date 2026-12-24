using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// The histamine list rates strawberries, raspberries, banana, pineapple, kiwi, papaya, grapefruit, orange,
/// mandarin and clementine as "avoid" and blueberries, blackberries, redcurrants, honeydew melon and apple as well tolerated,
/// so each of these fruits gets a well-tolerated fruit as a histamine swap, never on a line that
/// defines the dish (strawberry tart, banana bread).
/// </summary>
public sealed class FruitSubstitutionTests
{
    /// <summary>Rows shaped like the list's own entries (the full list stays private, ADR 0016).</summary>
    private const string SighiJson = """
        [
          { "name": "Erdbeeren", "canonical_name": "erdbeere", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": ["OtherBiogenicAmines", "HistamineLiberator"], "freshness_dependent": false },
          { "name": "Himbeere", "canonical_name": "himbeere", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Papaya", "canonical_name": "papaya", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Grapefruit", "canonical_name": "grapefruit", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Orangensaft", "canonical_name": "orangensaft", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Honigmelone", "canonical_name": "honigmelone", "category": "FruitsNutsSeeds", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Karotte", "canonical_name": "karotte", "category": "FruitsNutsSeeds", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Banane", "canonical_name": "banane", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": ["OtherBiogenicAmines"], "freshness_dependent": false },
          { "name": "Ananas", "canonical_name": "ananas", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": ["OtherBiogenicAmines", "HistamineLiberator"], "freshness_dependent": false },
          { "name": "Kiwi", "canonical_name": "kiwi", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Orangen", "canonical_name": "orange", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": ["OtherBiogenicAmines", "HistamineLiberator"], "freshness_dependent": false },
          { "name": "Mandarine", "canonical_name": "mandarine", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Mandarine", "canonical_name": "clementine", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Mandarine", "canonical_name": "klementine", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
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
    [InlineData("tk-erdbeeren", "Heidelbeeren")]
    [InlineData("himbeere", "Brombeeren")]
    [InlineData("himbeere", "Heidelbeeren")]
    [InlineData("tk-himbeeren", "Brombeeren")]
    [InlineData("frische waldhimbeeren", "Brombeeren")]
    [InlineData("himbeeren und erdbeeren", "Brombeeren")]
    [InlineData("reife papaya", "Honigmelone")]
    [InlineData("grüne papaya", "Karotten")]
    [InlineData("grüne papayas", "Karotten")]
    [InlineData("geraspelte grüne papaya", "Karotten")]
    [InlineData("grüne geraspelte papaya", "Karotten")]
    [InlineData("unreife papaya", "Karotten")]
    [InlineData("grüne, unreife papaya", "Karotten")]
    [InlineData("rosa grapefruit", "Rote Johannisbeeren")]
    [InlineData("grapefruit", "Apfel")]
    [InlineData("orangensaft", "Apfelsaft")]
    [InlineData("frisch gepresster orangensaft", "Weisser Traubensaft")]
    [InlineData("blutorangensaft", "Apfelsaft")]
    [InlineData("banane", "Heidelbeeren")]
    [InlineData("ananas", "Apfel")]
    [InlineData("kiwi", "Rote Johannisbeeren")]
    [InlineData("kiwi", "Heidelbeeren")]
    [InlineData("orange", "Apfel")]
    [InlineData("mandarine", "Apfel")]
    [InlineData("clementine", "Apfel")]
    [InlineData("klementine", "Apfel")]
    [InlineData("bio-klementinen", "Apfel")]
    [InlineData("mandarinen im eigenen saft", "Apfel")]
    [InlineData("mandarinen ohne schale", "Apfel")]
    [InlineData("kernlose mandarinen", "Apfel")]
    [InlineData("bio-clementinen", "Apfel")]
    [InlineData("reife kiwis", "Rote Johannisbeeren")]
    [InlineData("kiwis oder clementinen", "Heidelbeeren")]
    [InlineData("kiwis oder clementinen", "Apfel")]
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

    [Theory]
    [InlineData("mandarinensaft")]
    [InlineData("clementinensaft")]
    [InlineData("kiwisaft")]
    [InlineData("grapefruitsaft")]
    [InlineData("grapefruitschale")]
    [InlineData("saft von 1 grapefruit")]
    [InlineData("papayasaft")]
    [InlineData("himbeerensaft")]
    [InlineData("orangensaft und abrieb")]
    [InlineData("mandarinenschale")]
    [InlineData("clementinenschale")]
    [InlineData("saft von 2 mandarinen")]
    [InlineData("schale von 1 mandarine")]
    [InlineData("saft und abrieb einer bio-clementine")]
    [InlineData("schale mandarine")]
    [InlineData("schale 1 klementine")]
    [InlineData("abrieb 1 bio-mandarine")]
    [InlineData("saft aus 2 mandarinen")]
    [InlineData("saft 1 clementine")]
    public void JuiceAndZest_GetNoFruitSwap(string canonical)
    {
        foreach (var context in Enum.GetValues<CookingContext>())
        {
            Assert.DoesNotContain(Kb.FindAll(canonical, canonical, context), s => s.Fixes?.Histamine == true);
        }
    }

    [Theory]
    [InlineData("himbeereis")]
    [InlineData("himbeeren-joghurt")]
    [InlineData("himbeerkonfitüre")]
    [InlineData("himbeerenkonfitüre")]
    [InlineData("himbeerextrakt")]
    [InlineData("erdbeereis")]
    [InlineData("erdbeeressig")]
    [InlineData("papaya-sorbet")]
    [InlineData("papayapulver")]
    [InlineData("erdbeeren marmelade")]
    [InlineData("himbeeren sorbet")]
    [InlineData("kiwi marmelade")]
    [InlineData("orangensaft konzentrat")]
    [InlineData("orangensaftkonzentrat")]
    [InlineData("orangensaft-gelee")]
    [InlineData("kiwi-joghurt")]
    [InlineData("kiwi joghurt")]
    [InlineData("kiwi-eis")]
    [InlineData("mandarinen-quark")]
    [InlineData("mandarinen-likör")]
    [InlineData("klementinen-sorbet")]
    [InlineData("quark mit mandarinen")]
    public void ProductNamedAfterAFruit_GetsNoFruitSwap(string canonical)
    {
        foreach (var context in Enum.GetValues<CookingContext>())
        {
            Assert.DoesNotContain(Kb.FindAll(canonical, canonical, context), s => s.Fixes?.Histamine == true);
        }
    }

    [Theory]
    [InlineData("clementine", "Clementine")]
    [InlineData("klementine", "Klementine")]
    public void Clementine_KeepsItsOwnName(string canonical, string shown) => Assert.Equal(shown, Kb.DisplayName(canonical));

    [Theory]
    [InlineData("grüne papaya", "1 grüne Papaya")]
    [InlineData("grüne papayas", "2 grüne Papayas")]
    [InlineData("geraspelte grüne papaya", "1 geraspelte grüne Papaya")]
    [InlineData("grüne geraspelte papaya", "1 grüne geraspelte Papaya")]
    [InlineData("unreife papaya", "1 unreife Papaya")]
    [InlineData("grüne, unreife papaya", "1 EL grüne, unreife Papaya")]
    public void GreenPapaya_IsAVegetable_SoNoMelonReplacesIt(string canonical, string raw) =>
        Assert.DoesNotContain(Kb.FindAll(canonical, raw, CookingContext.Any), s => s.ToDisplay == "Honigmelone");

    [Fact]
    public void GreenOfAnotherFood_LeavesThePapayaRipe() =>
        Assert.DoesNotContain(Kb.FindAll("grüne kiwis und papaya", "grüne Kiwis und Papaya", CookingContext.Any), s => s.ToDisplay == "Karotten");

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
    [InlineData("honigmelone", "Honigmelone")]
    [InlineData("karotte", "Karotten")]
    [InlineData("apfel", "Apfel")]
    public void EverySwap_IsWellToleratedOnTheList(string canonical, string display) =>
        Assert.Equal(ToleranceClass.WellTolerated, Kb.LookupProfile(canonical, display)!.Histamine.Class);

    [Theory]
    [InlineData("2 Erdbeeren", "erdbeere", "Heidelbeeren")]
    [InlineData("100 g Himbeeren", "himbeere", "Brombeeren")]
    [InlineData("1 Papaya", "papaya", "Honigmelone")]
    [InlineData("1 Grapefruit", "grapefruit", "Rote Johannisbeeren")]
    [InlineData("1 dl Orangensaft", "orangensaft", "Apfelsaft")]
    [InlineData("1 Banane", "banane", "Heidelbeeren")]
    [InlineData("1 Kiwi", "kiwi", "Rote Johannisbeeren")]
    [InlineData("2 Mandarinen", "mandarine", "Apfel")]
    [InlineData("2 Clementinen", "clementine", "Apfel")]
    public void ToppingFruit_TurnsYellow(string raw, string canonical, string swap)
    {
        var assessment = Score(new RecipeIngredient(raw, canonical, null, StructuralRole.Supporting, CookingContext.RawTopping));

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal(swap, assessment.Flags.Single().SuggestedSubstitution?.ToDisplay);
    }

    [Theory]
    [InlineData("500 g Erdbeeren", "erdbeere", CookingContext.Baking)]
    [InlineData("500 g Himbeeren", "himbeere", CookingContext.Baking)]
    [InlineData("3 reife Bananen", "banane", CookingContext.Baking)]
    [InlineData("8 Clementinen", "clementine", CookingContext.Any)]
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
