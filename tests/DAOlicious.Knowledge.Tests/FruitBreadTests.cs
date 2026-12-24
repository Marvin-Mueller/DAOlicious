using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Fruit bread is no plain bread: dried fruit makes up most of it, and nuts, sulphites and alcohol
/// depend on the product. Its gluten-free version keeps the fruit, so it settles the gluten only.
/// </summary>
public sealed class FruitBreadTests
{
    private const FoodTraits Fruit = FoodTraits.Fructose | FoodTraits.Sorbitol;

    private static readonly KnowledgeBase Kb =
        KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings("[]", "[]"));

    private static readonly RecipeScorer Scorer = new(Kb, Kb);

    private static IntoleranceProfile Profile(string canonical)
    {
        var profile = Kb.LookupProfile(canonical, canonical);
        Assert.NotNull(profile);
        return profile;
    }

    private static string[] SwapNames(string canonical, FoodTraits avoid) =>
    [
        .. Scorer.CollectFlags([new RecipeIngredient(canonical, canonical, null, StructuralRole.Supporting, CookingContext.Any)])
            .SelectMany(f => f.Candidates)
            .Where(s => s.Fixes?.Traits.HasFlag(avoid) == true)
            .Select(s => s.ToDisplay),
    ];

    [Theory]
    [InlineData("birnbrot")]
    [InlineData("glarner birnbrot")]
    [InlineData("birnenbrot")]
    [InlineData("birnen-brot")]
    [InlineData("birnweggen")]
    [InlineData("früchtebrot")]
    [InlineData("früchtebrote")]
    [InlineData("früchte-brot")]
    [InlineData("trockenfrüchtebrot")]
    [InlineData("dörrobstbrot")]
    [InlineData("kletzenbrot")]
    [InlineData("hutzelbrot")]
    [InlineData("schnitzbrot")]
    public void FruitBread_HoldsDriedFruit_AndMayHoldNutsAndSulphites(string name)
    {
        var profile = Profile(name);

        Assert.True(profile.Contains.HasFlag(FoodTraits.Gluten | FoodTraits.Wheat | Fruit));
        Assert.True(profile.MayContain.HasFlag(
            FoodTraits.TreeNuts | FoodTraits.Sulphites | FoodTraits.Alcohol | FoodTraits.Milk | FoodTraits.Egg));
    }

    [Theory]
    [InlineData("brot")]
    [InlineData("bauernbrot")]
    [InlineData("birne und brot")]
    public void PlainBread_StaysWithoutNuts(string name)
    {
        var profile = Profile(name);

        Assert.False((profile.Contains | profile.MayContain).HasFlag(FoodTraits.TreeNuts));
    }

    [Fact]
    public void WithoutNuts_ClearsTheNutsOnly()
    {
        var profile = Profile("früchtebrot ohne nüsse");

        Assert.False(profile.MayContain.HasFlag(FoodTraits.TreeNuts));
        Assert.True(profile.MayContain.HasFlag(FoodTraits.Sulphites));
        Assert.True(profile.Contains.HasFlag(FoodTraits.Gluten | Fruit));
    }

    [Theory]
    [InlineData("früchtebrotgewürz")]
    [InlineData("birnbrotgewürz")]
    [InlineData("kletzenbrotgewürz")]
    public void TheSpiceMix_IsNoBread(string name) =>
        Assert.False(Kb.LookupProfile(name, name)?.Contains.HasFlag(FoodTraits.Gluten) ?? false);

    [Fact]
    public void GlutenFreeFruitBread_SettlesTheGluten_NotTheFructansOfTheFruit()
    {
        Assert.Contains("Glutenfreies Früchtebrot", SwapNames("birnbrot", FoodTraits.Gluten));
        Assert.Contains("Glutenfreies Früchtebrot ohne Weizenstärke", SwapNames("birnbrot", FoodTraits.Wheat));
        Assert.DoesNotContain(
            SwapNames("birnbrot", FoodTraits.Fructans), n => n.StartsWith("Glutenfrei", StringComparison.Ordinal));
        Assert.True(Profile("glutenfreies früchtebrot").MayContain.HasFlag(FoodTraits.Fructans | FoodTraits.TreeNuts));
        Assert.False(Profile("glutenfreies früchtebrot").Contains.HasFlag(FoodTraits.Gluten));
    }
}
