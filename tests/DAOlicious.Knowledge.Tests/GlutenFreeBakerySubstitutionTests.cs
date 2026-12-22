using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Gluten-free swaps for croissants and Zopf (sources.md, GFB). Gluten-free croissants are sold
/// with gluten-free wheat starch and chicory fibre, so they fix gluten only; a Zopf is baked with
/// a flour mix and fixes wheat and fructans too.
/// </summary>
public class GlutenFreeBakerySubstitutionTests
{
    private const string Croissants = "Glutenfreie Croissants";
    private const string Zopf = "Zopf aus glutenfreier Mehlmischung";
    private const string ButterZopf = "Butterzopf aus glutenfreier Mehlmischung";

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("Croissants", Croissants)]
    [InlineData("Gipfeli", Croissants)]
    [InlineData("Buttergipfeli", Croissants)]
    [InlineData("Zopf", Zopf)]
    [InlineData("Hefezopf", Zopf)]
    [InlineData("Butterzopf", ButterZopf)]
    public void GlutenAvoider_GetsTheSwap(string ingredient, string expected)
    {
        var (verdict, swap) = Rate(ingredient, FoodTraits.Gluten);

        Assert.Equal(Verdict.Yellow, verdict);
        Assert.Equal(expected, swap?.ToDisplay);
    }

    [Theory]
    [InlineData("Croissants")]
    [InlineData("Gipfeli")]
    [InlineData("Buttergipfeli")]
    public void GlutenFreeCroissants_AreNoSwapForWheatFructansMilkOrEgg(string ingredient)
    {
        foreach (var second in (FoodTraits[])[FoodTraits.Wheat, FoodTraits.Fructans, FoodTraits.Milk, FoodTraits.Egg])
        {
            Assert.Null(Rate(ingredient, FoodTraits.Gluten | second).Swap);
        }
    }

    [Theory]
    [InlineData("Zopf", Zopf)]
    [InlineData("Butterzopf", ButterZopf)]
    public void WheatAndFructanAvoiders_BakeTheZopfWithAFlourMix(string ingredient, string expected)
    {
        var swap = Rate(ingredient, FoodTraits.Gluten | FoodTraits.Wheat | FoodTraits.Fructans).Swap;

        Assert.Equal(expected, swap?.ToDisplay);
        Assert.Contains("Weizenstärke", swap!.Note, StringComparison.Ordinal);
    }

    [Fact]
    public void ButterZopf_KeepsItsMilk()
    {
        var swap = Rate("Butterzopf", FoodTraits.Gluten).Swap;

        Assert.True(swap!.Remaining!.Contains.HasFlag(FoodTraits.Milk));
        Assert.Null(Rate("Butterzopf", FoodTraits.Gluten | FoodTraits.Milk).Swap);
    }

    [Theory]
    [InlineData(Croissants)]
    [InlineData(Zopf)]
    [InlineData(ButterZopf)]
    public void EverySwap_IsTranslated(string display)
    {
        var names = new NameTranslations();
        string[] ingredients = ["Croissants", "Zopf", "Butterzopf"];
        var note = ingredients.Select(i => Rate(i, FoodTraits.Gluten).Swap!).Single(s => s.ToDisplay == display).Note;

        foreach (var text in (string[])[display, note!])
        {
            Assert.True(names.For(text) is { } found && found.ContainsKey("en") && found.ContainsKey("es"), text);
        }
    }

    /// <summary>The adapted recipe shows a swap without its bracket, so "gluten-free" has to stand before it.</summary>
    [Theory]
    [InlineData(Croissants)]
    [InlineData(Zopf)]
    [InlineData(ButterZopf)]
    public void TranslatedSwap_SaysGlutenFreeBeforeItsBracket(string display)
    {
        var found = new NameTranslations().For(display)!;

        Assert.Contains("gluten-free", found["en"].Split('(')[0], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("sin gluten", found["es"].Split('(')[0], StringComparison.OrdinalIgnoreCase);
    }

    private static (Verdict Verdict, Substitution? Swap) Rate(string ingredient, FoodTraits avoid)
    {
        var settings = new IntoleranceSettings(false, false, true) with { Avoid = avoid };
        var line = new RecipeIngredient("4 " + ingredient, ingredient, null, StructuralRole.Supporting, CookingContext.Any);
        var assessment = new RecipeScorer(Kb, Kb).Score([line], settings);
        return (assessment.Verdict, VerdictRule.ChooseSubstitution(assessment.Flags.Single(), [settings]));
    }
}
