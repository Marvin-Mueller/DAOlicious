namespace DAOlicious.Domain.Tests;

/// <summary>
/// Products with small amounts (ADR 0032 item 5, wish 13d): a line that is only a small amount
/// per serving by the label order makes the answer Yellow for someone who takes small amounts,
/// never Green; for everyone else it stays Red; unknown lines still win over it.
/// </summary>
public class ProductSmallAmountTests
{
    private static readonly IntoleranceSettings FructoseAvoider = new(false, false, true) { Avoid = FoodTraits.Fructose };
    private static readonly IntoleranceSettings SmallFine = FructoseAvoider with { SmallAmountsFine = FoodTraits.Fructose };
    private static readonly IntoleranceSettings Histamine = new(true, false, true);

    private static ProductLabelLine Line(string name) => new(name, name, false);

    private static FlaggedIngredient Honey(DoseClass dose) =>
        new("Honig", StructuralRole.Defining, ToleranceClass.WellTolerated, HistamineMechanisms.None, false, LactoseLoad.None, null,
            Contains: FoodTraits.Fructose | FoodTraits.Honey, CanonicalName: "honig",
            Doses: new Dictionary<FoodTraits, DoseClass> { [FoodTraits.Fructose] = dose });

    private static ProductFacts Facts(FlaggedIngredient honey, IReadOnlyCollection<string>? unknown = null) =>
        new(ProductState.Ok, [Line("haferflocken"), Line("honig"), Line("salz")], [honey], unknown ?? [], FoodTraits.None);

    [Fact]
    public void SmallLine_ForSomeoneWhoTakesSmallAmounts_IsYellow_WithTheLine()
    {
        var answer = ProductAnswer.For(Facts(Honey(DoseClass.Small)), [SmallFine]);

        Assert.Equal(Verdict.Yellow, answer.Verdict);
        Assert.Empty(answer.Problems);
        Assert.Equal("Honig", Assert.Single(answer.Lifted).DisplayName);
    }

    [Fact]
    public void SmallLine_WithoutTheSwitch_IsRed()
    {
        var answer = ProductAnswer.For(Facts(Honey(DoseClass.Small)), [FructoseAvoider]);

        Assert.Equal(Verdict.Red, answer.Verdict);
        Assert.Empty(answer.Lifted);
    }

    [Theory]
    [InlineData(DoseClass.Large)]
    [InlineData(DoseClass.Unknown)]
    public void LargeOrUnknownLine_IsRed_EvenWithTheSwitch(DoseClass dose)
    {
        var answer = ProductAnswer.For(Facts(Honey(dose)), [SmallFine]);

        Assert.Equal(Verdict.Red, answer.Verdict);
        Assert.Equal("Honig", Assert.Single(answer.Problems).DisplayName);
    }

    [Fact]
    public void Group_OnePersonWithoutTheSwitch_IsRed()
    {
        var answer = ProductAnswer.For(Facts(Honey(DoseClass.Small)), [SmallFine, FructoseAvoider]);

        Assert.Equal(Verdict.Red, answer.Verdict);
    }

    [Fact]
    public void SomeoneWhoDoesNotAvoidTheTrait_IsGreen_WithoutLiftedLines()
    {
        var answer = ProductAnswer.For(Facts(Honey(DoseClass.Small)), [Histamine]);

        Assert.Equal(Verdict.Green, answer.Verdict);
        Assert.Empty(answer.Lifted);
    }

    [Fact]
    public void UnknownLine_WinsOverASmallAmount()
    {
        var answer = ProductAnswer.For(Facts(Honey(DoseClass.Small), unknown: ["salz"]), [SmallFine]);

        Assert.Null(answer.Verdict);
        Assert.Equal(["salz"], answer.Missing);
        Assert.Empty(answer.Lifted);
    }
}
