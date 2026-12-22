using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Wheat allergy apart from gluten (wheat-allergy, sources BFR and LAEKH): wheat and its kinds
/// carry <see cref="FoodTraits.Wheat"/>, rye, barley and oats do not, and gluten-free wheat
/// starch keeps the wheat while "glutenfrei" removes it from gluten-free products.
/// </summary>
public class WheatTraitTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    [Theory]
    [InlineData("250 g Weizenmehl")]
    [InlineData("200 g Dinkelmehl")]
    [InlineData("100 g Grünkern")]
    [InlineData("300 g Mehl")]
    [InlineData("500 g Spaghetti")]
    [InlineData("2 Scheiben Toastbrot")]
    [InlineData("150 g Couscous")]
    [InlineData("3 EL Sojasauce")]
    [InlineData("4 Brötchen")]
    [InlineData("1 Pck. Blätterteig")]
    public void WheatAndItsKinds_CarryWheat(string line)
    {
        var match = Matcher.Match(string.Empty, line);
        Assert.True(match.Contains.HasFlag(FoodTraits.Wheat), line);
        Assert.True(match.Contains.HasFlag(FoodTraits.Gluten), line);
    }

    [Theory]
    [InlineData("200 g Roggenmehl")]
    [InlineData("100 g Gerstenmehl")]
    [InlineData("80 g Hafermehl")]
    [InlineData("100 g Haferflocken")]
    [InlineData("150 g Perlgraupen")]
    [InlineData("1 EL Gerstenmalz")]
    public void RyeBarleyAndOats_CarryGlutenButNoWheat(string line)
    {
        var match = Matcher.Match(string.Empty, line);
        Assert.True(match.Contains.HasFlag(FoodTraits.Gluten), line);
        Assert.False(match.Contains.HasFlag(FoodTraits.Wheat), line);
        Assert.False(match.MayContain.HasFlag(FoodTraits.Wheat), line);
    }

    [Theory]
    [InlineData("50 g glutenfreie Weizenstärke")]
    [InlineData("50 g Weizenstärke, glutenfrei")]
    public void GlutenFreeWheatStarch_IsWheatWithoutGluten(string line)
    {
        var match = Matcher.Match(string.Empty, line);
        Assert.True(match.Contains.HasFlag(FoodTraits.Wheat), line);
        Assert.False(match.Contains.HasFlag(FoodTraits.Gluten), line);
    }

    [Theory]
    [InlineData("500 g glutenfreie Nudeln")]
    [InlineData("250 g glutenfreies Mehl")]
    public void GlutenFreeProducts_CarryNoWheat(string line)
    {
        var match = Matcher.Match(string.Empty, line);
        Assert.False(match.Contains.HasFlag(FoodTraits.Wheat), line);
        Assert.False(match.Contains.HasFlag(FoodTraits.Gluten), line);
    }

    [Fact]
    public void RyeBread_MayHoldWheat()
    {
        var match = Matcher.Match(string.Empty, "4 Scheiben Roggenbrot");
        Assert.True(match.Contains.HasFlag(FoodTraits.Gluten));
        Assert.False(match.Contains.HasFlag(FoodTraits.Wheat));
        Assert.True(match.MayContain.HasFlag(FoodTraits.Wheat));
    }

    /// <summary>
    /// Either the swap solves wheat, or its own entry says that wheat may stay (gluten-free
    /// croissants are made with gluten-free wheat starch), so nobody is told it is wheat-free.
    /// </summary>
    [Fact]
    public void GlutenFreeSwaps_SolveWheatTooOrNameIt()
    {
        foreach (var entry in Matcher.Entries.Where(e => e.Contains.HasFlag(FoodTraits.Wheat) && e.Contains.HasFlag(FoodTraits.Gluten)))
        {
            foreach (var alternative in entry.Alternatives.Where(a => a.FixesTraits.HasFlag(FoodTraits.Gluten)))
            {
                var namesWheat = Matcher.Match(alternative.ToDisplay).MayContain.HasFlag(FoodTraits.Wheat);
                Assert.True(alternative.FixesTraits.HasFlag(FoodTraits.Wheat) != namesWheat, $"{entry.Key}: {alternative.ToDisplay}");
            }
        }
    }

    [Fact]
    public void RyeFlour_KeepsTheFlourSwaps()
    {
        var swaps = KnowledgeBase.Create(TestSighi.Load()).FindAll("roggenmehl", "200 g Roggenmehl", CookingContext.Baking);
        Assert.Contains(swaps, s => s.ToDisplay == "Glutenfreie Mehlmischung");
    }
}
