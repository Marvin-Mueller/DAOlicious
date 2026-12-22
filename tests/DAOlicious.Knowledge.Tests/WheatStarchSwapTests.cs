using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Gluten-free products may be made with gluten-free wheat starch (sources.md VIS, LAEKH), which a
/// wheat allergy still reacts to: only a swap that says "ohne Weizenstärke" may claim to fix wheat.
/// </summary>
public class WheatStarchSwapTests
{
    private const string WithoutStarch = " ohne Weizenstärke";

    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    public static TheoryData<string, string> Swaps => new()
    {
        { "Brot", "Glutenfreies Brot" },
        { "Brötchen", "Glutenfreie Brötchen" },
        { "Zwieback", "Glutenfreier Zwieback" },
        { "Kekse", "Glutenfreie Kekse" },
        { "Cookies", "Glutenfreie Cookies" },
        { "Butterkekse", "Glutenfreie Butterkekse" },
        { "Ingwerkekse", "Glutenfreie Ingwerkekse" },
        { "Löffelbiskuits", "Glutenfreie Löffelbiskuits" },
        { "Paniermehl", "Glutenfreies Paniermehl" },
        { "Semmelbrösel", "Glutenfreies Paniermehl" },
        { "Mehl", "Glutenfreie Mehlmischung" },
    };

    [Theory]
    [MemberData(nameof(Swaps))]
    public void WheatAvoider_GetsTheSwapWithoutWheatStarch(string ingredient, string swap)
    {
        Assert.Equal(swap, Choose(ingredient, FoodTraits.Gluten)?.ToDisplay);
        Assert.Equal(swap + WithoutStarch, Choose(ingredient, FoodTraits.Wheat)?.ToDisplay);
        Assert.Equal(swap + WithoutStarch, Choose(ingredient, FoodTraits.Gluten | FoodTraits.Wheat)?.ToDisplay);
    }

    /// <summary>Rye has no wheat of its own, so the wheat has to come in through the swap's own load.</summary>
    [Theory]
    [InlineData("Roggenmehl", "Glutenfreie Mehlmischung")]
    [InlineData("Roggenbrot", "Glutenfreies Brot")]
    public void RyeForGlutenAndWheat_GetsTheSwapWithoutWheatStarch(string ingredient, string swap) =>
        Assert.Equal(swap + WithoutStarch, Choose(ingredient, FoodTraits.Gluten | FoodTraits.Wheat)?.ToDisplay);

    [Fact]
    public void ButterBiscuits_ForMilkAndWheat_AreVeganWithoutWheatStarch() =>
        Assert.Equal("Glutenfreie vegane Kekse" + WithoutStarch, Choose("Butterkekse", FoodTraits.Milk | FoodTraits.Wheat)?.ToDisplay);

    [Fact]
    public void GlutenFreeButterBiscuits_KeepTheSwapForMilk() =>
        Assert.Equal("Vegane Butterkekse", Choose("Glutenfreie Butterkekse", FoodTraits.Milk)?.ToDisplay);

    [Fact]
    public void WheatClaimOfAGlutenFreeSwap_IsExplained()
    {
        foreach (var swap in Matcher.Entries.SelectMany(e => e.Alternatives)
            .Where(a => a.FixesTraits.HasFlag(FoodTraits.Wheat) && a.ToDisplay.Contains("glutenfrei", StringComparison.OrdinalIgnoreCase)))
        {
            Assert.True(
                swap.ToDisplay.EndsWith(WithoutStarch, StringComparison.Ordinal)
                || swap.Note.Contains("Weizenstärke", StringComparison.Ordinal)
                || swap.Note.StartsWith("Aus Mais", StringComparison.Ordinal),
                swap.ToDisplay);
        }
    }

    [Theory]
    [InlineData("4 Scheiben glutenfreies Brot")]
    [InlineData("2 glutenfreie Brötchen")]
    [InlineData("250 g glutenfreies Mehl")]
    [InlineData("250 g glutenfreie Mehlmischung")]
    [InlineData("3 EL glutenfreies Paniermehl")]
    public void GlutenFreeProductInARecipe_DependsOnTheLabelForWheat(string line)
    {
        var plain = Matcher.Match(line);
        Assert.False(plain.Contains.HasFlag(FoodTraits.Wheat) || plain.Contains.HasFlag(FoodTraits.Gluten), line);
        Assert.True(plain.MayContain.HasFlag(FoodTraits.Wheat), line);
        Assert.False(plain.MayContain.HasFlag(FoodTraits.Gluten) || plain.MayContain.HasFlag(FoodTraits.Fructans), line);
        Assert.False(Matcher.Match(line + WithoutStarch).MayContain.HasFlag(FoodTraits.Wheat), line);
    }

    [Theory]
    [MemberData(nameof(Swaps))]
    public void SwapWithoutWheatStarch_IsTranslated(string ingredient, string swap)
    {
        var names = new NameTranslations();
        var chosen = Choose(ingredient, FoodTraits.Wheat)!;

        Assert.StartsWith(swap, chosen.ToDisplay, StringComparison.Ordinal);
        foreach (var text in (string[])[chosen.ToDisplay, chosen.Note!])
        {
            Assert.True(names.For(text) is { } found && found.ContainsKey("en") && found.ContainsKey("es"), text);
        }
    }

    private static Substitution? Choose(string ingredient, FoodTraits avoid)
    {
        var settings = new IntoleranceSettings(false, false, true) with { Avoid = avoid };
        var line = new RecipeIngredient("200 g " + ingredient, ingredient, null, StructuralRole.Supporting, CookingContext.Any);
        return VerdictRule.ChooseSubstitution(new RecipeScorer(Kb, Kb).Score([line], settings).Flags.Single(), [settings]);
    }
}
