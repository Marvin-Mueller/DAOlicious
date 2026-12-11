using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Sugar for the polyol sweeteners, scaled by each polyol's sweetness (traits.json, source
/// PTA), and the unsulphured form of sulphured dried fruit. Both close a listed substitute gap.
/// </summary>
public class PolyolSulphiteSwapTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("Isomalt", 0.5)]
    [InlineData("Maltit", 0.65)]
    [InlineData("Maltitol", 0.65)]
    [InlineData("Xylit", null)]
    [InlineData("Xylitol", null)]
    [InlineData("Birkenzucker", null)]
    [InlineData("Lactit", 0.35)]
    [InlineData("Laktit", 0.35)]
    [InlineData("Lactitol", 0.35)]
    public void Polyol_GetsSugar_ScaledBySweetness(string ingredient, double? ratio)
    {
        var swap = Assert.Single(Swaps(ingredient));

        Assert.Equal("Zucker", swap.ToDisplay);
        Assert.Equal(SubstitutionQuality.Noticeable, swap.Quality);
        Assert.Equal(FoodTraits.Sorbitol, swap.Fixes!.Traits);
        Assert.Equal(ratio, swap.Ratio);
        Assert.Contains("nicht mehr zuckerfrei", swap.Note, StringComparison.Ordinal);
    }

    [Fact]
    public void Erythritol_StaysWithoutSwap() =>
        Assert.Empty(Swaps("Erythrit"));

    [Theory]
    [InlineData("Aprikosen, geschwefelt")]
    [InlineData("geschwefelte Rosinen")]
    public void SulphuredDriedFruit_GetsTheUnsulphuredForm(string ingredient)
    {
        var swap = Assert.Single(Swaps(ingredient), s => s.Fixes!.Traits.HasFlag(FoodTraits.Sulphites));

        Assert.Equal("Ungeschwefelte Variante", swap.ToDisplay);
        Assert.Contains("ungeschwefelt", swap.Note, StringComparison.Ordinal);
    }

    [Fact]
    public void UnsulphuredSwap_KeepsTheFruitWithoutSulphites()
    {
        var line = new RecipeIngredient("50 g Rosinen, geschwefelt", "rosinen, geschwefelt", null, StructuralRole.Supporting, CookingContext.Baking);
        var flag = new RecipeScorer(Kb, Kb).CollectFlags([line]).Single();
        var remaining = flag.Alternatives!.Single(s => s.ToDisplay == "Ungeschwefelte Variante").Remaining!;

        // The fruit stays (fructose, salicylates), only the sulphites go; nothing new comes along.
        Assert.Equal(flag.Load.Contains & ~FoodTraits.Sulphites, remaining.Contains);
        Assert.Equal(FoodTraits.None, remaining.MayContain & FoodTraits.Sulphites);
    }

    private static List<Substitution> Swaps(string ingredient) =>
        [.. Enum.GetValues<CookingContext>()
            .SelectMany(c => Kb.FindAll(ingredient, ingredient, c))
            .Where(s => !s.LabelCheck && s.Fixes is not null)
            .DistinctBy(s => s.ToDisplay)];
}
