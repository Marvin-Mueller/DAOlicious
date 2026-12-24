using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Gluten-free swaps for yeast buns, nut corners, pastry sticks, muffins and crescents (sources.md, PSW), and the
/// wheat starch that bread and biscuits called gluten-free may hold.
/// </summary>
public class PastrySwapTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("Zimtschnecken", "Glutenfreie Zimtschnecken")]
    [InlineData("Nussschnecken", "Glutenfreie Nussschnecken")]
    [InlineData("Käse-Schnecken", "Glutenfreies Schneckengebäck")]
    [InlineData("Nussecken", "Glutenfreie Gebäckecken")]
    [InlineData("Kokosecken", "Glutenfreie Kokosecken")]
    [InlineData("Käsestangen", "Glutenfreie Gebäckstangen")]
    [InlineData("Blätterteigstangen", "Glutenfreie Blätterteigstangen")]
    [InlineData("Pizzastangen", "Glutenfreie Pizzastangen")]
    [InlineData("Schokomuffins", "Glutenfreie Muffins")]
    [InlineData("Rehrückenkuchen", "Glutenfreier Rehrückenkuchen")]
    [InlineData("Zopf", "Glutenfreier Zopf")]
    [InlineData("Biskuitboden", "Biskuit aus glutenfreier Mehlmischung")]
    [InlineData("Nusshörnchen", "Glutenfreie Gebäckhörnchen")]
    [InlineData("Schoko-Hörnchen", "Glutenfreie Gebäckhörnchen")]
    public void Pastry_GetsTheGlutenFreeOne(string ingredient, string expected)
    {
        Assert.Equal(expected, SwapFor(ingredient, FoodTraits.Gluten)?.ToDisplay);
        Assert.Equal(expected + " ohne Weizenstärke", SwapFor(ingredient, FoodTraits.Wheat)?.ToDisplay);
    }

    /// <summary>The swap changes the dough. The filling, the chocolate and the onion stay.</summary>
    [Theory]
    [InlineData("Nussecken", FoodTraits.TreeNuts)]
    [InlineData("Käsestangen", FoodTraits.Milk)]
    [InlineData("Speckstangen", FoodTraits.Pork)]
    [InlineData("Rehrückenkuchen", FoodTraits.Nickel)]
    [InlineData("Rehrückenkuchen", FoodTraits.Egg)]
    [InlineData("Zwiebelschnecken", FoodTraits.Fructans)]
    [InlineData("Pistazienecken", FoodTraits.Fructans)]
    public void Filling_StaysAProblem(string ingredient, FoodTraits filling)
    {
        Assert.NotNull(SwapFor(ingredient, FoodTraits.Gluten));
        Assert.Null(SwapFor(ingredient, FoodTraits.Gluten | filling));
    }

    /// <summary>It may be a snail, pasta, an ice cream cone or only the purpose of the line.</summary>
    [Theory]
    [InlineData("Blubberschnecken")]
    [InlineData("Hörnchen")]
    [InlineData("Vollkornhörnchen")]
    [InlineData("Eishörnchen")]
    [InlineData("Hefeteig für Zimtschnecken")]
    public void NoCertainPastry_GetsNoPastrySwap(string ingredient) => Assert.Null(SwapFor(ingredient, FoodTraits.Gluten));

    /// <summary>The ingest names the crescents of a recipe as pasta or as a pastry; the written line stays as it is.</summary>
    [Fact]
    public void SettledCrescents_GetTheSwapOfTheirKind()
    {
        Assert.Equal("Glutenfreie Nudeln", SwapFor("hörnchennudeln", FoodTraits.Gluten, "300 g Hörnchen")?.ToDisplay);
        Assert.Equal("Glutenfreie Gebäckhörnchen", SwapFor("frühstückshörnchen", FoodTraits.Gluten, "4 Hörnchen")?.ToDisplay);
        Assert.False(Kb.LookupProfile("hörnchennudeln", "300 g Hörnchen")!.MayContain.HasFlag(FoodTraits.TreeNuts));
    }

    [Theory]
    [InlineData("glutenfreie Muffins")]
    [InlineData("glutenfreie Guetzli")]
    [InlineData("glutenfreie Vollkornkekse")]
    [InlineData("Kekse (glutenfrei)")]
    [InlineData("glutenfreies Baguette")]
    [InlineData("glutenfreie Cracker")]
    [InlineData("glutenfreie Waffeln")]
    [InlineData("glutenfreier Blätterteig")]
    public void GlutenFreeBakeryProduct_MayHoldWheatStarch(string ingredient)
    {
        var line = Kb.LookupProfile(ingredient, ingredient)!;

        Assert.True(line.MayContain.HasFlag(FoodTraits.Wheat));
        Assert.False((line.Contains | line.MayContain).HasFlag(FoodTraits.Gluten));
    }

    [Theory]
    [InlineData("glutenfreie Nudeln")]
    [InlineData("glutenfreie Haferflocken")]
    [InlineData("glutenfreies Maismehl")]
    [InlineData("glutenfreie Muffins ohne Weizenstärke")]
    public void OtherGlutenFreeFood_HoldsNoWheat(string ingredient)
    {
        var line = Kb.LookupProfile(ingredient, ingredient);

        // A checked food without any trait has no profile in the demo list.
        Assert.False(line is not null && (line.Contains | line.MayContain).HasFlag(FoodTraits.Wheat));
    }

    private static Substitution? SwapFor(string ingredient, FoodTraits avoid, string? raw = null)
    {
        var settings = new IntoleranceSettings(false, false, true) with { Avoid = avoid };
        var line = new RecipeIngredient(raw ?? $"4 {ingredient}", ingredient, null, StructuralRole.Supporting, CookingContext.Any);
        return VerdictRule.ChooseSubstitution(new RecipeScorer(Kb, Kb).Score([line], settings).Flags.Single(), [settings]);
    }
}
