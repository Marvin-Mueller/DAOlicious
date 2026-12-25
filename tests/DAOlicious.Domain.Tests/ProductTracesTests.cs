namespace DAOlicious.Domain.Tests;

/// <summary>
/// "Avoid traces too" (ADR 0032 item 6): a "may contain" statement makes a product Red only for
/// someone who avoids that allergen even as a trace; for everyone else it is a line of its own.
/// </summary>
public class ProductTracesTests
{
    private static readonly IntoleranceSettings NutAvoider = new(false, false, true) { Avoid = FoodTraits.TreeNuts };
    private static readonly IntoleranceSettings NutTraces = NutAvoider with { TracesToo = FoodTraits.TreeNuts };

    private static ProductLabelLine Line(string name) => new(name, name, false);

    private static ProductFacts Facts(FoodTraits traces, ProductState state = ProductState.Ok, IReadOnlyCollection<string>? unknown = null) =>
        new(state, state == ProductState.Ok ? [Line("reis"), Line("salz")] : [], [], unknown ?? [], traces);

    [Fact]
    public void Trace_WithoutTheSwitch_IsGreen_AndShownApart()
    {
        var answer = ProductAnswer.For(Facts(FoodTraits.TreeNuts), [NutAvoider]);

        Assert.Equal(Verdict.Green, answer.Verdict);
        Assert.Equal(FoodTraits.TreeNuts, answer.AvoidedTraces);
        Assert.Equal(FoodTraits.None, answer.CountedTraces);
    }

    [Fact]
    public void Trace_WithTheSwitch_IsRed()
    {
        var answer = ProductAnswer.For(Facts(FoodTraits.TreeNuts), [NutTraces]);

        Assert.Equal(Verdict.Red, answer.Verdict);
        Assert.Equal(FoodTraits.TreeNuts, answer.CountedTraces);
        Assert.Empty(answer.Problems);
    }

    /// <summary>An LTP allergy covers walnut, but a trace of peach is no trace of a nut.</summary>
    [Fact]
    public void LtpTrace_IsNoTraceOfANut() =>
        Assert.Equal(FoodTraits.None, ProductAnswer.For(Facts(FoodTraits.LtpFoods), [NutTraces]).AvoidedTraces);

    [Fact]
    public void Trace_ForAGroup_CountsWhenOnePersonAvoidsTracesToo()
    {
        Assert.Equal(Verdict.Red, ProductAnswer.For(Facts(FoodTraits.TreeNuts), [NutAvoider, NutTraces]).Verdict);
    }

    [Fact]
    public void Trace_OfAnotherAllergen_DoesNotCount()
    {
        var answer = ProductAnswer.For(Facts(FoodTraits.Peanut | FoodTraits.Milk), [NutTraces]);

        Assert.Equal(Verdict.Green, answer.Verdict);
        Assert.Equal(FoodTraits.None, answer.AvoidedTraces);
    }

    [Fact]
    public void Switch_WithoutAvoidingTheTrait_MeansNothing()
    {
        var stale = new IntoleranceSettings(false, false, true) { TracesToo = FoodTraits.TreeNuts };

        Assert.Equal(Verdict.Green, ProductAnswer.For(Facts(FoodTraits.TreeNuts), [stale]).Verdict);
    }

    [Fact]
    public void WheatTrace_CountsForWheat_ButAGlutenTraceDoesNot()
    {
        var wheat = new IntoleranceSettings(false, false, true) { Avoid = FoodTraits.Wheat, TracesToo = FoodTraits.Wheat };

        Assert.Equal(Verdict.Red, ProductAnswer.For(Facts(FoodTraits.Gluten | FoodTraits.Wheat), [wheat]).Verdict);
        Assert.Equal(Verdict.Green, ProductAnswer.For(Facts(FoodTraits.Gluten), [wheat]).Verdict);
    }

    [Theory]
    [InlineData(FoodTraits.Gluten, FoodTraits.Wheat, true)]
    [InlineData(FoodTraits.Gluten | FoodTraits.Wheat, FoodTraits.Wheat, false)]
    [InlineData(FoodTraits.Milk, FoodTraits.Wheat, false)]
    [InlineData(FoodTraits.Gluten, FoodTraits.Wheat | FoodTraits.Gluten, false)]
    [InlineData(FoodTraits.Gluten, FoodTraits.Gluten, false)]
    [InlineData(FoodTraits.Gluten, FoodTraits.Milk, false)]
    public void GlutenTrace_MayBeWheat_OnlyForSomeoneWhoAvoidsWheatAlone(FoodTraits traces, FoodTraits avoid, bool expected)
    {
        var person = new IntoleranceSettings(false, false, true) { Avoid = avoid };

        Assert.Equal(expected, ProductAnswer.For(Facts(traces), [person]).GlutenMayBeWheat);
        Assert.Equal(expected, ProductAnswer.For(Facts(traces, ProductState.NoIngredients), [person]).GlutenMayBeWheat);
    }

    [Fact]
    public void GlutenTrace_MayBeWheat_ForOnePersonOfAGroup()
    {
        var wheat = new IntoleranceSettings(false, false, true) { Avoid = FoodTraits.Wheat };
        var gluten = new IntoleranceSettings(false, false, true) { Avoid = FoodTraits.Gluten };

        var answer = ProductAnswer.For(Facts(FoodTraits.Gluten), [gluten, wheat]);

        Assert.True(answer.GlutenMayBeWheat);
        Assert.Equal(FoodTraits.Gluten, answer.AvoidedTraces);
    }

    [Theory]
    [InlineData(GlutenGrains.Rye)]
    [InlineData(GlutenGrains.Barley | GlutenGrains.Oats)]
    public void GlutenTrace_OfANamedGrain_IsNoWheat(GlutenGrains grains)
    {
        var wheat = new IntoleranceSettings(false, false, true) { Avoid = FoodTraits.Wheat };
        var gluten = new IntoleranceSettings(false, false, true) { Avoid = FoodTraits.Gluten };
        var facts = Facts(FoodTraits.Gluten) with { TraceGrains = grains };

        Assert.False(ProductAnswer.For(facts, [wheat]).GlutenMayBeWheat);
        Assert.Equal(FoodTraits.Gluten, ProductAnswer.For(facts, [gluten]).AvoidedTraces);
    }

    [Fact]
    public void NutsTrace_CountsForSomeoneWhoAvoidsOneNut()
    {
        var hazelnut = new IntoleranceSettings(false, false, true) { Avoid = FoodTraits.Hazelnut, TracesToo = FoodTraits.Hazelnut };

        var answer = ProductAnswer.For(Facts(FoodTraits.TreeNuts), [hazelnut]);

        Assert.Equal(Verdict.Red, answer.Verdict);
        Assert.Equal(FoodTraits.TreeNuts, answer.CountedTraces);
    }

    [Fact]
    public void LegumesFamily_CoversASoyTrace()
    {
        var legumes = new IntoleranceSettings(false, false, true) { Avoid = FoodTraits.Legumes, TracesToo = FoodTraits.Legumes };

        Assert.Equal(Verdict.Red, ProductAnswer.For(Facts(FoodTraits.Soy), [legumes]).Verdict);
    }

    [Theory]
    [InlineData(ProductState.NoIngredients)]
    [InlineData(ProductState.OtherLanguage)]
    public void CountedTrace_IsAKnownProblem_EvenWithoutAList(ProductState state)
    {
        var answer = ProductAnswer.For(Facts(FoodTraits.TreeNuts, state), [NutTraces]);

        Assert.Equal(Verdict.Red, answer.Verdict);
        Assert.Equal(state, answer.State);
    }

    [Fact]
    public void CountedTrace_WinsOverUnknownLines()
    {
        var answer = ProductAnswer.For(Facts(FoodTraits.TreeNuts, unknown: ["salz"]), [NutTraces]);

        Assert.Equal(Verdict.Red, answer.Verdict);
        Assert.Equal(["salz"], answer.Missing);
    }

    [Fact]
    public void WithoutAList_AnUncountedTrace_StaysNotSure()
    {
        Assert.Null(ProductAnswer.For(Facts(FoodTraits.TreeNuts, ProductState.NoIngredients), [NutAvoider]).Verdict);
    }
}
