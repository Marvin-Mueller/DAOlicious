using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>Gluten-free swaps for pasta shapes, dumplings, filled pasta, flatbreads, baguette and crumbs (sources.md, PBS).</summary>
public class PastaAndBreadSwapTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("Lasagneblätter", "Glutenfreie Lasagneblätter")]
    [InlineData("Lasagne-Platten", "Glutenfreie Lasagneblätter")]
    [InlineData("Cannelloni", "Glutenfreie Cannelloni")]
    [InlineData("Tagliatelle", "Glutenfreie Tagliatelle")]
    [InlineData("Pappardelle", "Glutenfreie Tagliatelle")]
    [InlineData("Fusilli", "Glutenfreie Fusilli")]
    [InlineData("Linguine", "Glutenfreie Spaghetti")]
    [InlineData("Rigatoni", "Glutenfreie Pasta")]
    [InlineData("Eierteigwaren", "Glutenfreie Nudeln")]
    [InlineData("Orzo", "Glutenfreie Orzo")]
    [InlineData("Kritharaki", "Glutenfreie Orzo")]
    [InlineData("Gnocchi", "Glutenfreie Gnocchi")]
    [InlineData("Spätzle", "Glutenfreie Spätzle")]
    [InlineData("Knöpfli", "Glutenfreie Spätzle")]
    [InlineData("Tortellini", "Glutenfreie Tortellini")]
    [InlineData("Tortelloni", "Glutenfreie Tortelloni")]
    [InlineData("Ravioli", "Glutenfreie Ravioli")]
    [InlineData("Maultaschen", "Glutenfreie Maultaschen")]
    public void Pasta_GetsTheGlutenFreeOne(string ingredient, string expected)
    {
        Assert.Equal(expected, SwapFor(ingredient, FoodTraits.Gluten)?.ToDisplay);
        Assert.Equal(expected, SwapFor(ingredient, FoodTraits.Gluten | FoodTraits.Wheat)?.ToDisplay);
    }

    [Theory]
    [InlineData("Baguette", "Glutenfreies Baguette")]
    [InlineData("Parisette", "Glutenfreies Baguette")]
    [InlineData("Ciabatta", "Glutenfreies Ciabatta")]
    [InlineData("Fladenbrot", "Glutenfreies Fladenbrot")]
    [InlineData("Pita", "Glutenfreie Pita")]
    [InlineData("Naan", "Glutenfreies Naan")]
    [InlineData("Laugenbrezeln", "Glutenfreie Brezeln")]
    [InlineData("Croutons", "Glutenfreie Croutons")]
    [InlineData("Panko", "Glutenfreies Panko")]
    [InlineData("Weizentortillas", "Glutenfreie Tortillas")]
    [InlineData("Wraps", "Glutenfreie Wraps")]
    public void Bread_GetsTheGlutenFreeOne_AndAWordOnWheatStarch(string ingredient, string expected)
    {
        Assert.Equal(expected, SwapFor(ingredient, FoodTraits.Gluten)?.ToDisplay);
        Assert.Equal(expected, SwapFor(ingredient, FoodTraits.Fructans)?.ToDisplay);

        var withoutStarch = SwapFor(ingredient, FoodTraits.Wheat);
        Assert.Equal(expected + " ohne Weizenstärke", withoutStarch?.ToDisplay);
        Assert.Contains("Zutatenliste prüfen", withoutStarch!.Note, StringComparison.Ordinal);
    }

    /// <summary>The swap changes the dough. The egg, the filling and what it is seasoned with stay.</summary>
    [Theory]
    [InlineData("Spätzle", FoodTraits.Egg)]
    [InlineData("Tortellini", FoodTraits.Egg)]
    [InlineData("Käse-Ravioli", FoodTraits.Milk)]
    [InlineData("Fleischravioli", FoodTraits.Meat)]
    [InlineData("Ravioli", FoodTraits.Fructans)]
    [InlineData("Maultaschen", FoodTraits.Fructans)]
    [InlineData("Knoblauchbaguette", FoodTraits.Fructans)]
    public void Filling_StaysAProblem(string ingredient, FoodTraits kept)
    {
        Assert.NotNull(SwapFor(ingredient, FoodTraits.Gluten));
        Assert.Null(SwapFor(ingredient, FoodTraits.Gluten | kept));
    }

    /// <summary>A food without gluten needs no swap, and a ready lasagne is more than its sheets.</summary>
    [Theory]
    [InlineData("Maistortillas")]
    [InlineData("Tortillachips")]
    [InlineData("glutenfreie Tagliatelle")]
    [InlineData("glutenfreie Gnocchi")]
    [InlineData("glutenfreie Ravioli")]
    [InlineData("Gemüselasagne")]
    [InlineData("Lasagne Bolognese")]
    public void NoSwap_WhereNoneFits(string ingredient)
    {
        var line = new RecipeIngredient($"100 g {ingredient}", ingredient, null, StructuralRole.Supporting);

        Assert.DoesNotContain(new RecipeScorer(Kb, Kb).CollectFlags([line]).SelectMany(f => f.Candidates), s => !s.LabelCheck && s.ToDisplay.StartsWith("Glutenfrei", StringComparison.Ordinal));
    }

    /// <summary>Two foods with gluten: the swap for one leaves the other.</summary>
    [Theory]
    [InlineData("Tagliatelle und Panko", "200 g Tagliatelle mit 50 g Panko")]
    [InlineData("Ravioli und Baguette", "Ravioli und Baguette")]
    public void SwapForOneFood_LeavesTheOther(string name, string raw) =>
        Assert.Null(SwapFor(name, FoodTraits.Gluten, raw));

    [Fact]
    public void EverySwapAndItsNote_IsTranslated()
    {
        var names = new NameTranslations();
        string[] foods =
        [
            "Lasagneblätter", "Cannelloni", "Tagliatelle", "Fusilli", "Orzo", "Gnocchi", "Spätzle", "Tortellini", "Tortelloni", "Ravioli",
            "Maultaschen", "Baguette", "Ciabatta", "Fladenbrot", "Pita", "Naan", "Laugenbrezeln", "Croutons", "Panko", "Weizentortillas", "Wraps",
        ];
        var swaps = foods.SelectMany(f => new[] { SwapFor(f, FoodTraits.Gluten), SwapFor(f, FoodTraits.Wheat) });

        foreach (var text in swaps.SelectMany(s => new[] { s!.ToDisplay, s.Note! }))
        {
            Assert.True(names.For(text) is { } found && found.ContainsKey("en") && found.ContainsKey("es"), text);
        }
    }

    private static Substitution? SwapFor(string ingredient, FoodTraits avoid) => SwapFor(ingredient, avoid, $"200 g {ingredient}");

    private static Substitution? SwapFor(string ingredient, FoodTraits avoid, string raw)
    {
        var settings = new IntoleranceSettings(false, false, true) with { Avoid = avoid };
        var line = new RecipeIngredient(raw, ingredient, null, StructuralRole.Supporting, CookingContext.Any);
        return VerdictRule.ChooseSubstitution(new RecipeScorer(Kb, Kb).Score([line], settings).Flags.Single(), [settings]);
    }
}
