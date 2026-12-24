namespace DAOlicious.Domain.Tests;

/// <summary>
/// The answer for a scanned product (ADR 0032, items 4 and 6): a traffic light only when every
/// line is known, Red beats unknown lines, traces never change the light.
/// </summary>
public class ProductAnswerTests
{
    private static readonly IntoleranceSettings Histamine = new(true, false, true);
    private static readonly IntoleranceSettings Lactose = new(false, true, true);
    private static readonly IntoleranceSettings Nuts = new(false, false, true, Avoid: FoodTraits.TreeNuts);

    private static ProductLabelLine Line(string name, bool nested = false) => new(name, name, nested);

    private static FlaggedIngredient Flag(string name, ToleranceClass histamine = ToleranceClass.WellTolerated, LactoseLoad lactose = LactoseLoad.None) =>
        new(name, StructuralRole.Defining, histamine, HistamineMechanisms.None, false, lactose, null, CanonicalName: name);

    private static FlaggedIngredient Gap(string name, KnowledgeGap gap) => Flag(name) with { Gap = gap };

    private static ProductFacts Facts(
        IReadOnlyList<ProductLabelLine> lines,
        IReadOnlyList<FlaggedIngredient>? flags = null,
        IReadOnlyCollection<string>? unknown = null,
        FoodTraits traces = FoodTraits.None,
        ProductState state = ProductState.Ok) =>
        new(state, lines, flags ?? [], unknown ?? [], traces);

    [Fact]
    public void AllLinesKnown_NoProblem_IsGreen()
    {
        var answer = ProductAnswer.For(Facts([Line("Wasser"), Line("Salz")]), [Histamine]);

        Assert.Equal(Verdict.Green, answer.Verdict);
        Assert.True(answer.IsKnown);
        Assert.Empty(answer.Missing);
    }

    [Fact]
    public void ProblematicLine_IsRed_WithTheReason()
    {
        var vinegar = Flag("Essig", histamine: ToleranceClass.Avoid);

        var answer = ProductAnswer.For(Facts([Line("Wasser"), Line("Essig")], [vinegar]), [Histamine]);

        Assert.Equal(Verdict.Red, answer.Verdict);
        Assert.Equal("Essig", Assert.Single(answer.Problems).DisplayName);
    }

    [Fact]
    public void FlagNotProblematicForTheAudience_StaysGreen()
    {
        var milk = Flag("Milch", lactose: LactoseLoad.High);

        var answer = ProductAnswer.For(Facts([Line("Milch")], [milk]), [Histamine]);

        Assert.Equal(Verdict.Green, answer.Verdict);
        Assert.Empty(answer.Problems);
    }

    [Fact]
    public void UnknownLine_IsNotSure_AndNamesIt()
    {
        var answer = ProductAnswer.For(Facts([Line("Wasser"), Line("E 999")], unknown: ["E 999"]), [Histamine]);

        Assert.Null(answer.Verdict);
        Assert.False(answer.IsKnown);
        Assert.Equal(["E 999"], answer.Missing);
    }

    [Fact]
    public void RedBeatsUnknownLines()
    {
        var milk = Flag("Milch", lactose: LactoseLoad.High);

        var answer = ProductAnswer.For(Facts([Line("Milch"), Line("Aroma")], [milk], ["Aroma"]), [Lactose]);

        Assert.Equal(Verdict.Red, answer.Verdict);
        Assert.Equal(["Aroma"], answer.Missing);
    }

    [Fact]
    public void CompoundWithKnownContents_DoesNotCountAsMissing()
    {
        var lines = new[] { Line("Gewürze"), Line("Pfeffer", nested: true), Line("Muskat", nested: true), Line("Salz") };

        var answer = ProductAnswer.For(Facts(lines, unknown: ["Gewürze"]), [Histamine]);

        Assert.Equal(Verdict.Green, answer.Verdict);
    }

    [Fact]
    public void CompoundWithUnknownContents_NamesBoth()
    {
        var lines = new[] { Line("Gewürze"), Line("Pfeffer", nested: true), Line("Geheim", nested: true) };

        var answer = ProductAnswer.For(Facts(lines, unknown: ["Gewürze", "Geheim"]), [Histamine]);

        Assert.Null(answer.Verdict);
        Assert.Equal(["Gewürze", "Geheim"], answer.Missing);
    }

    [Fact]
    public void UnknownLineWithoutContents_IsMissing()
    {
        var answer = ProductAnswer.For(Facts([Line("Aroma"), Line("Salz")], unknown: ["Aroma"]), [Histamine]);

        Assert.Equal(["Aroma"], answer.Missing);
    }

    [Fact]
    public void UncheckedAllergens_AreNotSure_AndNamed_ForSomeoneWhoAvoidsThem()
    {
        var facts = Facts([Line("Wasser"), Line("Aroma")], [Gap("Aroma", KnowledgeGap.Allergens)]);

        foreach (var person in new[] { Nuts, Lactose })
        {
            var answer = ProductAnswer.For(facts, [Histamine, person]);

            Assert.Null(answer.Verdict);
            Assert.Equal(["Aroma"], answer.Unchecked);
            Assert.Empty(answer.Missing);
        }
    }

    [Fact]
    public void UncheckedAllergens_DoNotMatter_ForHistamineOnlyOrWhoToleratesTheFood()
    {
        var facts = Facts([Line("Aroma")], [Gap("Aroma", KnowledgeGap.Allergens)]);
        var tolerant = Nuts with { Tolerated = ["Aroma"] };

        foreach (var person in new[] { Histamine, tolerant })
        {
            var answer = ProductAnswer.For(facts, [person]);

            Assert.Equal(Verdict.Green, answer.Verdict);
            Assert.Empty(answer.Unchecked);
        }
    }

    [Fact]
    public void RedBeatsUncheckedAllergens_ButStillNamesThem()
    {
        var facts = Facts(
            [Line("Milch"), Line("Aroma")], [Flag("Milch", lactose: LactoseLoad.High), Gap("Aroma", KnowledgeGap.Allergens)]);

        var answer = ProductAnswer.For(facts, [Lactose]);

        Assert.Equal(Verdict.Red, answer.Verdict);
        Assert.Equal(["Aroma"], answer.Unchecked);
    }

    [Fact]
    public void CountedTraces_StillNameUncheckedAllergens()
    {
        var facts = Facts([Line("Aroma")], [Gap("Aroma", KnowledgeGap.Allergens)], traces: FoodTraits.Hazelnut);

        var answer = ProductAnswer.For(facts, [Nuts with { TracesToo = FoodTraits.TreeNuts }]);

        Assert.Equal(Verdict.Red, answer.Verdict);
        Assert.Equal(["Aroma"], answer.Unchecked);
    }

    [Fact]
    public void UnknownLine_IsNotAlsoNamedAsUnchecked()
    {
        var facts = Facts([Line("Gemüse")], [Gap("Gemüse", KnowledgeGap.Allergens)], ["Gemüse"]);

        var answer = ProductAnswer.For(facts, [Nuts]);

        Assert.Equal(["Gemüse"], answer.Missing);
        Assert.Empty(answer.Unchecked);
    }

    [Fact]
    public void Compound_LeavesTheQuestionToItsRecognisedContents()
    {
        var lines = new[] { Line("Gewürze"), Line("Pfeffer", nested: true), Line("Aroma", nested: true) };

        var answer = ProductAnswer.For(
            Facts(lines, [Gap("Aroma", KnowledgeGap.Allergens)], ["Gewürze"]), [Nuts]);

        Assert.Null(answer.Verdict);
        Assert.Empty(answer.Missing);
        Assert.Equal(["Aroma"], answer.Unchecked);
    }

    [Theory]
    [InlineData("Aroma", "Vanille")]
    [InlineData("Hefeextrakt", "Salz")]
    public void UncheckedAllergens_StayOpen_WhenTheBracketsAreRecognised(string name, string content)
    {
        var lines = new[] { Line("Zucker"), Line(name), Line(content, nested: true) };

        var answer = ProductAnswer.For(Facts(lines, [Gap(name, KnowledgeGap.Allergens)]), [Lactose]);

        Assert.Null(answer.Verdict);
        Assert.Equal([name], answer.Unchecked);
    }

    [Fact]
    public void LactoseFreeProduct_UncheckedAllergensDoNotMatter_ForLactoseOnly()
    {
        var answer = ProductAnswer.For(LactoseFreeMilkWithFlavouring(), [Lactose]);

        Assert.Equal(Verdict.Green, answer.Verdict);
        Assert.Empty(answer.Unchecked);
    }

    [Fact]
    public void LactoseFreeProduct_UncheckedAllergensStillMatter_ForAnAvoidedTrait_WithoutTheIngestsMark()
    {
        foreach (var audience in new IntoleranceSettings[][] { [Nuts with { LactoseActive = true }], [Lactose, Nuts] })
        {
            var answer = ProductAnswer.For(LactoseFreeMilkWithFlavouring(), audience);

            Assert.Null(answer.Verdict);
            Assert.Equal(["Aroma"], answer.Unchecked);
        }
    }

    [Fact]
    public void LactoseFreeProduct_NamesUnknownLinesWithoutTheIngestsMark()
    {
        var facts = Facts([Marked("Würze")], unknown: ["Würze"]) with { LactoseFree = true };

        Assert.Equal(["Würze"], ProductAnswer.For(facts, [Lactose]).Missing);
    }

    [Fact]
    public void AFoodThatStandsOnTheLabelTwice_IsNamedOnce()
    {
        var lines = new[] { Line("Würze"), Line("Aroma"), Line("Hefeextrakt"), Line("Aroma"), Line("Würze") };
        var flags = new[] { Gap("Aroma", KnowledgeGap.Allergens), Gap("Hefeextrakt", KnowledgeGap.Allergens) };

        var answer = ProductAnswer.For(Facts(lines, flags, ["Würze"]), [Nuts]);

        Assert.Equal(["Würze"], answer.Missing);
        Assert.Equal(["Aroma", "Hefeextrakt"], answer.Unchecked);
    }

    [Fact]
    public void UnlabelledContents_AreOpenOnlyForWhatTheLabelNeedNotName()
    {
        var facts = Facts([Line("Zucker"), Line("Aroma"), Line("Aroma")], [Gap("Aroma", KnowledgeGap.Unlabelled)]);
        IntoleranceSettings vegetarian = new(false, false, true, Avoid: FoodTraits.Meat);

        var allergic = ProductAnswer.For(facts, [Lactose, Nuts, Histamine]);
        var open = ProductAnswer.For(facts, [Lactose, vegetarian]);

        Assert.Equal(Verdict.Green, allergic.Verdict);
        Assert.Empty(allergic.Unlabelled);
        Assert.Null(open.Verdict);
        Assert.Equal(["Aroma"], open.Unlabelled);
        Assert.Empty(open.Unchecked);
    }

    [Fact]
    public void YeastExtractOnALabel_IsNeverGreenForSomeoneWhoAvoidsSalicylates()
    {
        var facts = Facts([Line("Zucker"), Line("Hefeextrakt")], [Gap("Hefeextrakt", KnowledgeGap.Unlabelled)]);

        var answer = ProductAnswer.For(facts, [Lactose with { Avoid = FoodTraits.Salicylates }]);

        Assert.Null(answer.Verdict);
        Assert.Equal(["Hefeextrakt"], answer.Unlabelled);
    }

    [Fact]
    public void RedBeatsUnlabelledContents_ButStillNamesThem()
    {
        var facts = Facts([Line("Milch"), Line("Aroma")], [Flag("Milch", lactose: LactoseLoad.High), Gap("Aroma", KnowledgeGap.Unlabelled)]);

        var answer = ProductAnswer.For(facts, [Lactose with { Avoid = FoodTraits.Alcohol }]);

        Assert.Equal(Verdict.Red, answer.Verdict);
        Assert.Equal(["Aroma"], answer.Unlabelled);
    }

    private static ProductLabelLine Marked(string name) => Line(name) with { Raw = name + " (laktosefrei)" };

    private static ProductFacts LactoseFreeMilkWithFlavouring() =>
        Facts([Marked("Milch"), Marked("Aroma")], [Gap("Aroma", KnowledgeGap.Allergens)]) with { LactoseFree = true };

    [Fact]
    public void HistamineGap_IsNotNamedAsUnchecked()
    {
        var answer = ProductAnswer.For(Facts([Line("Aroma")], [Gap("Aroma", KnowledgeGap.Histamine)]), [Histamine, Nuts]);

        Assert.Empty(answer.Unchecked);
    }

    [Theory]
    [InlineData(ProductState.NoIngredients)]
    [InlineData(ProductState.OtherLanguage)]
    [InlineData(ProductState.NotFound)]
    public void NoUsableList_IsNeverGreen(ProductState state)
    {
        var answer = ProductAnswer.For(Facts([], state: state), [Histamine]);

        Assert.Null(answer.Verdict);
        Assert.Equal(state, answer.State);
    }

    [Fact]
    public void OkWithoutLines_IsNotSure()
    {
        var answer = ProductAnswer.For(Facts([]), [Histamine]);

        Assert.Null(answer.Verdict);
        Assert.Equal(ProductState.NoIngredients, answer.State);
    }

    [Fact]
    public void Traces_AreShownForAvoidedTraits_ButNeverChangeTheLight()
    {
        var facts = Facts([Line("Hafer")], traces: FoodTraits.Hazelnut | FoodTraits.Sesame);

        var answer = ProductAnswer.For(facts, [Nuts]);

        Assert.Equal(Verdict.Green, answer.Verdict);
        Assert.Equal(FoodTraits.Hazelnut, answer.AvoidedTraces);
    }

    [Fact]
    public void Group_TakesTheStrictestAnswer()
    {
        var milk = Flag("Milch", lactose: LactoseLoad.High);

        var answer = ProductAnswer.For(Facts([Line("Milch")], [milk]), [Histamine, Lactose]);

        Assert.Equal(Verdict.Red, answer.Verdict);
    }
}
