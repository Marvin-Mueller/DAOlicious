using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// What the nightshade swaps carry themselves in the current knowledge base (#433): sweet potato,
/// pumpkin, beetroot and zucchini have no fructose, sorbitol, FODMAP or pollen entry; celeriac
/// carries celery and with it the birch and mugwort cross-reaction. These tests pin the current
/// load, not a verified suitability (larger servings are not checked). The scorer takes the first
/// swap whose load suits every problem of the person. Zucchini fixes the aubergine's histamine too.
/// </summary>
public class NightshadeSwapLoadTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    /// <summary>
    /// Histamine cases must not depend on which SIGHI list is present: the demo excerpt has no
    /// aubergine, the full list does (class 2, CI runs with the excerpt).
    /// </summary>
    private static readonly KnowledgeBase AubergineKb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings("""
        [
          { "name": "Aubergine", "canonical_name": "aubergine", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Melanzane", "canonical_name": "melanzane", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Eierfrucht", "canonical_name": "eierfrucht", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false }
        ]
        """, "[]"));

    private const FoodTraits Pollen =
        FoodTraits.BirchPollenFoods | FoodTraits.GrassPollenFoods | FoodTraits.MugwortPollenFoods | FoodTraits.RagweedPollenFoods;

    private static IntoleranceSettings Avoiding(FoodTraits traits) =>
        new IntoleranceSettings(false, false, true) with { Avoid = FoodTraits.Nightshades | traits };

    [Theory]
    [InlineData("Kartoffeln", CookingContext.Any, "Süsskartoffel")]
    [InlineData("Kartoffelpüree", CookingContext.Any, "Süsskartoffel (als Püree)")]
    [InlineData("Tomaten", CookingContext.Sauce, "Kürbis (püriert)")]
    [InlineData("Tomaten", CookingContext.Sauce, "Rote Bete (gekocht, püriert)")]
    public void Swap_HasNoFodmapPollenOrCeleryEntry(string ingredient, CookingContext context, string swap)
    {
        var remaining = RemainingOf(ingredient, context, swap);

        Assert.Equal(FoodTraits.None, remaining.AnyTraits & (Fodmap.Traits | Pollen | FoodTraits.Celery));
    }

    [Fact]
    public void Courgette_CarriesItsRagweedCrossReactionOnly() =>
        Assert.Equal(
            FoodTraits.RagweedPollenFoods,
            RemainingOf("Aubergine", CookingContext.Any, "Zucchini").AnyTraits & (Fodmap.Traits | Pollen | FoodTraits.Celery));

    [Theory]
    [InlineData("Kartoffeln", "Knollensellerie")]
    [InlineData("Kartoffelpüree", "Knollensellerie (als Püree)")]
    public void Celeriac_CarriesCeleryAndItsPollenCrossReaction(string ingredient, string swap)
    {
        var remaining = RemainingOf(ingredient, CookingContext.Any, swap);

        Assert.True(remaining.Contains.HasFlag(FoodTraits.Celery));
        Assert.True(remaining.Contains.HasFlag(FoodTraits.BirchPollenFoods));
        Assert.True(remaining.Contains.HasFlag(FoodTraits.MugwortPollenFoods));
        Assert.Equal(FoodTraits.None, remaining.AnyTraits & Fodmap.Traits);
    }

    [Theory]
    [InlineData("Kartoffeln", CookingContext.Baking, "Süsskartoffel")]
    [InlineData("Kartoffelpüree", CookingContext.Any, "Knollensellerie (als Püree)")]
    [InlineData("Tomaten", CookingContext.Sauce, "Kürbis (püriert)")]
    [InlineData("Aubergine", CookingContext.Any, "Zucchini")]
    public void FodmapTraitsAndNightshades_StaysYellow(string ingredient, CookingContext context, string expected) =>
        AssertYellowWith(Avoiding(Fodmap.Traits), ingredient, context, expected);

    [Fact]
    public void GrassPollenAndNightshades_TomatoSauceStaysYellow() =>
        AssertYellowWith(Avoiding(FoodTraits.GrassPollenFoods), "Tomaten", CookingContext.Sauce, "Kürbis (püriert)");

    [Theory]
    [InlineData(FoodTraits.BirchPollenFoods)]
    [InlineData(FoodTraits.MugwortPollenFoods)]
    [InlineData(FoodTraits.Celery)]
    public void CeleriacProblem_PotatoPureeTakesTheSweetPotato(FoodTraits second) =>
        AssertYellowWith(Avoiding(second), "Kartoffelpüree", CookingContext.Any, "Süsskartoffel (als Püree)");

    [Theory]
    [InlineData("Aubergine")]
    [InlineData("Melanzane")]
    [InlineData("Eierfrucht")]
    public void Aubergine_IsYellowForHistamineWithZucchini(string ingredient)
    {
        var histamine = new IntoleranceSettings(true, false, true);
        AssertYellowWith(histamine, ingredient, CookingContext.Any, "Zucchini", AubergineKb);
        AssertYellowWith(histamine with { Avoid = FoodTraits.Nightshades }, ingredient, CookingContext.Any, "Zucchini", AubergineKb);
    }

    private static IngredientLoad RemainingOf(string ingredient, CookingContext context, string swap)
    {
        var line = new RecipeIngredient("800 g " + ingredient, ingredient, null, StructuralRole.Defining, context);
        var flag = new RecipeScorer(Kb, Kb).Score([line], Avoiding(FoodTraits.None)).Flags.Single();
        var candidate = flag.Candidates.Single(s => s.ToDisplay == swap);
        Assert.NotNull(candidate.Remaining);
        return candidate.Remaining;
    }

    private static void AssertYellowWith(IntoleranceSettings settings, string ingredient, CookingContext context, string expected, KnowledgeBase? kb = null)
    {
        kb ??= Kb;
        var line = new RecipeIngredient("800 g " + ingredient, ingredient, null, StructuralRole.Defining, context);
        var assessment = new RecipeScorer(kb, kb).Score([line], settings);

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal(expected, VerdictRule.ChooseSubstitution(assessment.Flags.Single(), [settings])?.ToDisplay);
    }
}
