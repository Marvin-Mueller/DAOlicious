using DAOlicious.Domain;

namespace DAOlicious.Domain.Tests;

/// <summary>Which stored gaps count for whom (ADR 0070, docs/plans/unknown-lines.md stage 1).</summary>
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
}
