using DAOlicious.Domain;

namespace DAOlicious.Domain.Tests;

/// <summary>Which stored gaps count for whom (ADR 0070) and what they do to a recipe verdict (ADR 0074).</summary>
public class KnowledgeGapRuleTests
{
    private static FlaggedIngredient Gap(KnowledgeGap gap, string name = "sumach") => new(
        DisplayName: name, Role: StructuralRole.Supporting, HistamineClass: ToleranceClass.WellTolerated,
        Mechanisms: HistamineMechanisms.None, FreshnessDependent: false, Lactose: LactoseLoad.None,
        SuggestedSubstitution: null, CanonicalName: name, Gap: gap);

    private static readonly IntoleranceSettings Nothing = new(false, false, false);
    private static readonly IntoleranceSettings HistamineOnly = new(true, false, false);
    private static readonly IntoleranceSettings LactoseOnly = new(false, true, false);
    private static readonly IntoleranceSettings GlutenOnly = new(false, false, false, Avoid: FoodTraits.Gluten);

    [Fact]
    public void Allergens_CountOnlyForSomeoneWhoAvoidsLactoseOrATrait()
    {
        Assert.False(KnowledgeGapRule.Counts(Gap(KnowledgeGap.Allergens), HistamineOnly));
        Assert.True(KnowledgeGapRule.Counts(Gap(KnowledgeGap.Allergens), LactoseOnly));
        Assert.True(KnowledgeGapRule.Counts(Gap(KnowledgeGap.Allergens), GlutenOnly));
        Assert.False(KnowledgeGapRule.Counts(Gap(KnowledgeGap.Allergens), Nothing));
    }

    [Theory]
    [InlineData(FoodTraits.Gluten, false)]
    [InlineData(FoodTraits.Rye, false)]
    [InlineData(FoodTraits.Pistachio, false)]
    [InlineData(FoodTraits.Milk | FoodTraits.Sulphites, false)]
    [InlineData(FoodTraits.Meat, true)]
    [InlineData(FoodTraits.Alcohol, true)]
    [InlineData(FoodTraits.Buckwheat, true)]
    [InlineData(FoodTraits.PineNuts, true)] // no tree nut of the EU list
    [InlineData(FoodTraits.Milk | FoodTraits.Fructans, true)]
    public void Unlabelled_CountsOnlyForATraitTheLabelNeedNotName(FoodTraits avoid, bool counts) =>
        Assert.Equal(counts, KnowledgeGapRule.Counts(Gap(KnowledgeGap.Unlabelled), new IntoleranceSettings(true, true, true, Avoid: avoid)));

    [Fact]
    public void Unlabelled_CountsForAVeganDiet_NotForLactoseOrHistamineAlone()
    {
        Assert.True(KnowledgeGapRule.Counts(Gap(KnowledgeGap.Unlabelled), Nothing with { Diet = Diet.Vegan }));
        Assert.False(KnowledgeGapRule.Counts(Gap(KnowledgeGap.Unlabelled), LactoseOnly));
        Assert.False(KnowledgeGapRule.Counts(Gap(KnowledgeGap.Unlabelled), HistamineOnly));
    }

    [Theory]
    [InlineData(KnowledgeGap.None)]
    [InlineData(KnowledgeGap.None, KnowledgeGap.None, KnowledgeGap.None)]
    [InlineData(KnowledgeGap.Allergens, KnowledgeGap.None, KnowledgeGap.Allergens)]
    [InlineData(KnowledgeGap.Histamine, KnowledgeGap.Histamine, KnowledgeGap.Histamine)]
    [InlineData(KnowledgeGap.Unknown, KnowledgeGap.Histamine, KnowledgeGap.Allergens)] // both questions are open
    [InlineData(KnowledgeGap.Unknown, KnowledgeGap.Unknown, KnowledgeGap.None)]
    public void Combine_KeepsEveryOpenQuestion(KnowledgeGap expected, params KnowledgeGap[] gaps) =>
        Assert.Equal(expected, KnowledgeGapRule.Combine(gaps));

    [Fact]
    public void Unknown_CountsForAnyoneWithASetting()
    {
        Assert.True(KnowledgeGapRule.Counts(Gap(KnowledgeGap.Unknown), HistamineOnly));
        Assert.True(KnowledgeGapRule.Counts(Gap(KnowledgeGap.Unknown), LactoseOnly));
        Assert.True(KnowledgeGapRule.Counts(Gap(KnowledgeGap.Unknown), GlutenOnly));
        Assert.False(KnowledgeGapRule.Counts(Gap(KnowledgeGap.Unknown), Nothing));
    }

    [Fact]
    public void HistamineGap_CountsOnlyWithHistamineOn()
    {
        Assert.True(KnowledgeGapRule.Counts(Gap(KnowledgeGap.Histamine), HistamineOnly));
        Assert.False(KnowledgeGapRule.Counts(Gap(KnowledgeGap.Histamine), LactoseOnly));
        Assert.False(KnowledgeGapRule.Counts(Gap(KnowledgeGap.Histamine), GlutenOnly));
    }

    [Fact]
    public void NoGap_NeverCounts() =>
        Assert.False(KnowledgeGapRule.Counts(Gap(KnowledgeGap.None), HistamineOnly with { Avoid = FoodTraits.Gluten }));

    [Fact]
    public void OwnExperience_ComesFirst()
    {
        var tolerated = HistamineOnly with { Tolerated = ["sumach"] };
        var notTolerated = HistamineOnly with { NotTolerated = ["sumach"] };

        Assert.False(KnowledgeGapRule.Counts(Gap(KnowledgeGap.Unknown), tolerated));
        // Not tolerated is a problem of its own (a reason under "why?"), not a gap.
        Assert.False(KnowledgeGapRule.Counts(Gap(KnowledgeGap.Unknown), notTolerated));
        Assert.True(VerdictRule.IsProblematic(Gap(KnowledgeGap.Unknown), notTolerated));
    }

    [Fact]
    public void Group_CountsWhenOnePersonIsConcerned() =>
        Assert.True(KnowledgeGapRule.CountsForAny(Gap(KnowledgeGap.Histamine), [GlutenOnly, HistamineOnly]));

    [Fact]
    public void GapFlag_IsProblematicForNobody_ByTheLists()
    {
        IntoleranceSettings[] everyone = [Nothing, HistamineOnly, LactoseOnly with { AvoidLowLactose = true }, GlutenOnly];

        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([Gap(KnowledgeGap.Unknown), Gap(KnowledgeGap.Histamine, "zatar")], everyone).Verdict);
    }

    private static FlaggedIngredient Tomato(StructuralRole role = StructuralRole.Defining) => new(
        DisplayName: "Tomate", Role: role, HistamineClass: ToleranceClass.Avoid,
        Mechanisms: HistamineMechanisms.HistamineLiberator, FreshnessDependent: false, Lactose: LactoseLoad.None,
        SuggestedSubstitution: null, CanonicalName: "tomate");

    [Fact]
    public void EvaluateRecipe_GreenWithAGapThatCounts_IsYellowAndUncertain()
    {
        var rated = KnowledgeGapRule.EvaluateRecipe([Gap(KnowledgeGap.Unknown, "pfeffer")], [GlutenOnly]);

        Assert.Equal(Verdict.Yellow, rated.Verdict);
        Assert.True(rated.Uncertain);
        Assert.False(rated.HasUnfixableCore);
        Assert.Empty(rated.Flags); // nothing to replace
    }

    [Theory]
    [InlineData(StructuralRole.Defining)]
    [InlineData(StructuralRole.Supporting)]
    [InlineData(StructuralRole.Garnish)] // a garnish no list knows is not known to be harmless either
    public void EvaluateRecipe_AnyRole_IsUncertain(StructuralRole role) =>
        Assert.True(KnowledgeGapRule.EvaluateRecipe([Gap(KnowledgeGap.Unknown) with { Role = role }], [LactoseOnly]).Uncertain);

    [Fact]
    public void EvaluateRecipe_GapThatCountsForNobody_StaysGreen()
    {
        var rated = KnowledgeGapRule.EvaluateRecipe([Gap(KnowledgeGap.Histamine), Gap(KnowledgeGap.Unknown, "zatar")], [Nothing]);

        Assert.Equal(Verdict.Green, rated.Verdict);
        Assert.False(rated.Uncertain);
    }

    [Fact]
    public void EvaluateRecipe_ToleratedGap_StaysGreen() =>
        Assert.Equal(Verdict.Green, KnowledgeGapRule.EvaluateRecipe([Gap(KnowledgeGap.Unknown)], [GlutenOnly with { Tolerated = ["sumach"] }]).Verdict);

    [Fact]
    public void EvaluateRecipe_NeverChangesRedOrMarksItUncertain()
    {
        var rated = KnowledgeGapRule.EvaluateRecipe([Tomato(), Gap(KnowledgeGap.Histamine)], [HistamineOnly]);

        Assert.Equal(Verdict.Red, rated.Verdict);
        Assert.False(rated.Uncertain);
    }

    [Fact]
    public void EvaluateRecipe_YellowFromTheLists_IsNotUncertain()
    {
        var rated = KnowledgeGapRule.EvaluateRecipe([Tomato(StructuralRole.Supporting), Gap(KnowledgeGap.Unknown)], [HistamineOnly]);

        Assert.Equal(Verdict.Yellow, rated.Verdict);
        Assert.False(rated.Uncertain);
    }

    [Fact]
    public void EvaluateRecipe_InAGroup_OnePersonConcernedIsEnough()
    {
        var rated = KnowledgeGapRule.EvaluateRecipe([Gap(KnowledgeGap.Histamine)], [GlutenOnly, HistamineOnly]);

        Assert.Equal(Verdict.Yellow, rated.Verdict);
        Assert.True(rated.Uncertain);
    }
}
