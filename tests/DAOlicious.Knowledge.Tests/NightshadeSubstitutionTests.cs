using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Nightshades that carry a dish (tomato sauce, potatoes, aubergine) get a noticeable swap, so
/// such recipes turn Yellow instead of Red for who avoids nightshades. The tomato sauce bases
/// (pumpkin, beetroot) fix the tomato's histamine too; a tomato line outside a sauce keeps it.
/// The zucchini swap fixes the aubergine's histamine too (NightshadeSwapLoadTests).
/// </summary>
public class NightshadeSubstitutionTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());
    /// <summary>
    /// Histamine cases must not depend on which SIGHI list is present: the demo excerpt has no
    /// passata, the full list does (CI runs with the excerpt).
    /// </summary>
    private static readonly KnowledgeBase HistamineKb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings("""
        [
          { "name": "Tomate", "canonical_name": "tomate", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HighHistamineContent", "HistamineLiberator"], "freshness_dependent": false },
          { "name": "Passata", "canonical_name": "passata", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HighHistamineContent", "HistamineLiberator"], "freshness_dependent": false }
        ]
        """, "[]"));

    private static readonly IntoleranceSettings Nightshades = new IntoleranceSettings(false, false, true) with { Avoid = FoodTraits.Nightshades };

    [Theory]
    [InlineData("Tomaten", CookingContext.Sauce, "Kürbis (püriert)")]
    [InlineData("Passata", CookingContext.Sauce, "Kürbis (püriert)")]
    [InlineData("Pelati", CookingContext.Sauce, "Kürbis (püriert)")]
    [InlineData("Kartoffeln", CookingContext.Any, "Süsskartoffel")]
    [InlineData("mehligkochende Kartoffeln", CookingContext.Baking, "Süsskartoffel")]
    [InlineData("Härdöpfel", CookingContext.Any, "Süsskartoffel")]
    [InlineData("Kartoffelpüree", CookingContext.Any, "Knollensellerie (als Püree)")]
    [InlineData("Aubergine", CookingContext.Any, "Zucchini")]
    [InlineData("Melanzane", CookingContext.Any, "Zucchini")]
    public void DishCarryingNightshades_GetASwap(string ingredient, CookingContext context, string expected)
    {
        var swap = Kb.FindAll(ingredient, ingredient, context).FirstOrDefault(s => !s.LabelCheck);

        Assert.NotNull(swap);
        Assert.Equal(expected, swap.ToDisplay);
        Assert.Equal(SubstitutionQuality.Noticeable, swap.Quality);
        Assert.True(swap.Fixes!.Traits.HasFlag(FoodTraits.Nightshades));
    }

    [Theory]
    [InlineData("Tomaten")]
    [InlineData("Cherrytomaten")]
    [InlineData("Paprikapulver")]
    [InlineData("Süsskartoffeln")]
    public void RawToppingsAndSpices_GetNoVegetableSwap(string ingredient) =>
        Assert.DoesNotContain(Kb.FindAll(ingredient, ingredient, CookingContext.RawTopping),
            s => s.Fixes?.Traits.HasFlag(FoodTraits.Nightshades) == true && !s.LabelCheck);

    [Fact]
    public void TomatoSauce_IsYellowForNightshades()
    {
        var verdict = Score(Nightshades, Sauce());
        Assert.Equal(Verdict.Yellow, verdict.Verdict);
        Assert.Equal("Kürbis (püriert)", verdict.Flags.Single().SuggestedSubstitution?.ToDisplay);
    }

    [Fact]
    public void Potatoes_SkipCeleriacForCeleryAllergy()
    {
        var both = Nightshades with { Avoid = FoodTraits.Nightshades | FoodTraits.Celery };
        var potatoes = new RecipeIngredient("800 g Kartoffeln", "Kartoffeln", null, StructuralRole.Defining, CookingContext.Baking);

        var assessment = Score(both, potatoes);

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal("Süsskartoffel", assessment.Flags.Single().SuggestedSubstitution?.ToDisplay);
    }

    [Theory]
    [InlineData("800 g Tomaten", "Tomaten", CookingContext.Sauce)]
    [InlineData("500 g Passata", "Passata", CookingContext.Sauce)]
    public void TomatoSauceBase_IsYellowForHistamine(string raw, string canonical, CookingContext context)
    {
        var histamine = new IntoleranceSettings(true, false, true);
        var line = new RecipeIngredient(raw, canonical, null, StructuralRole.Defining, context);

        var assessment = new RecipeScorer(HistamineKb, HistamineKb).Score([line], histamine);

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        var swap = assessment.Flags.Single().SuggestedSubstitution;
        Assert.Equal("Kürbis (püriert)", swap?.ToDisplay);
        Assert.True(swap!.Fixes!.Histamine);
    }

    [Fact]
    public void TomatoSauce_IsYellowForHistamineAndNightshadesTogether()
    {
        var both = new IntoleranceSettings(true, false, true) with { Avoid = FoodTraits.Nightshades };
        Assert.Equal(Verdict.Yellow, Score(both, Sauce()).Verdict);
    }

    [Fact]
    public void Shakshuka_StaysRedForHistamine()
    {
        // Tomatoes that carry a dish outside a sauce (shakshuka) get no swap: still Red.
        var histamine = new IntoleranceSettings(true, false, true);
        var shakshuka = new RecipeIngredient("800 g Tomaten", "Tomaten", null, StructuralRole.Defining, CookingContext.Any);
        Assert.Equal(Verdict.Red, Score(histamine, shakshuka).Verdict);
    }

    private static RecipeIngredient Sauce() =>
        new("800 g Tomaten", "Tomaten", null, StructuralRole.Defining, CookingContext.Sauce);

    private static RecipeAssessment Score(IntoleranceSettings settings, RecipeIngredient ingredient) =>
        new RecipeScorer(Kb, Kb).Score([ingredient], settings);
}
