namespace DAOlicious.Domain.Tests;

/// <summary>
/// Per-person evaluation (BRIEF §5): the same persisted flags give different verdicts
/// for people with different intolerances/thresholds; a group gets the strictest verdict.
/// </summary>
public class VerdictRuleTests
{
    private static readonly IntoleranceSettings HistamineOnly = new(true, false, true);
    private static readonly IntoleranceSettings LactoseOnly = new(false, true, true);

    private static FlaggedIngredient Flag(
        string name,
        ToleranceClass histamine = ToleranceClass.WellTolerated,
        LactoseLoad lactose = LactoseLoad.None,
        StructuralRole role = StructuralRole.Supporting,
        bool fresh = false,
        bool replaceable = false) =>
        new(name, role, histamine, HistamineMechanisms.None, fresh, lactose,
            replaceable
                ? new Substitution(name, "Ersatz", CookingContext.Any, SubstitutionQuality.Acceptable, "")
                : null);

    private static readonly FlaggedIngredient TomateDefining =
        Flag("Tomate", ToleranceClass.Avoid, role: StructuralRole.Defining);

    private static readonly FlaggedIngredient SahneReplaceable =
        Flag("Sahne", lactose: LactoseLoad.High, replaceable: true);

    [Fact]
    public void Shakshuka_IsRedForHistaminePerson_GreenForLactoseOnlyPerson()
    {
        IReadOnlyList<FlaggedIngredient> flags = [TomateDefining];

        Assert.Equal(Verdict.Red, VerdictRule.Evaluate(flags, HistamineOnly).Verdict);

        var lactose = VerdictRule.Evaluate(flags, LactoseOnly);
        Assert.Equal(Verdict.Green, lactose.Verdict);
        Assert.False(lactose.HasUnfixableCore);
        Assert.Empty(lactose.Flags);
    }

    [Fact]
    public void Group_GetsStrictestVerdict_AndUnionOfRelevantFlags()
    {
        IReadOnlyList<FlaggedIngredient> flags = [TomateDefining, SahneReplaceable];

        var lactose = VerdictRule.Evaluate(flags, LactoseOnly);
        Assert.Equal(Verdict.Yellow, lactose.Verdict);
        Assert.Equal("Sahne", Assert.Single(lactose.Flags).DisplayName);

        var both = VerdictRule.Evaluate(flags, [HistamineOnly, LactoseOnly]);
        Assert.Equal(Verdict.Red, both.Verdict);
        Assert.True(both.HasUnfixableCore);
        Assert.Equal(2, both.Flags.Count);
    }

    [Fact]
    public void Uncertain_IgnoredForRelaxedThreshold()
    {
        IReadOnlyList<FlaggedIngredient> flags =
            [Flag("Spinat", ToleranceClass.Uncertain, role: StructuralRole.Defining)];

        Assert.Equal(Verdict.Red, VerdictRule.Evaluate(flags, IntoleranceSettings.Default).Verdict);

        var relaxed = IntoleranceSettings.Default with { AvoidUncertainHistamine = false };
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate(flags, relaxed).Verdict);
    }

    [Fact]
    public void Avoid_StaysProblematicForRelaxedThreshold()
    {
        var relaxed = IntoleranceSettings.Default with { AvoidUncertainHistamine = false };
        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([TomateDefining], relaxed).Verdict);
    }

    [Fact]
    public void LowLactose_OnlyProblematicForStrictLactoseThreshold()
    {
        IReadOnlyList<FlaggedIngredient> flags = [Flag("Butter", lactose: LactoseLoad.Low)];

        Assert.Equal(Verdict.Green, VerdictRule.Evaluate(flags, IntoleranceSettings.Default).Verdict);

        var strict = IntoleranceSettings.Default with { AvoidLowLactose = true };
        Assert.Equal(Verdict.Yellow, VerdictRule.Evaluate(flags, strict).Verdict);
    }

    [Fact]
    public void FreshUncertain_DependsOnAssumeFresh()
    {
        IReadOnlyList<FlaggedIngredient> flags =
            [Flag("Kabeljau", ToleranceClass.Uncertain, role: StructuralRole.Defining, fresh: true)];

        Assert.Equal(Verdict.Green, VerdictRule.Evaluate(flags, IntoleranceSettings.Default).Verdict);

        var notFresh = IntoleranceSettings.Default with { AssumeFresh = false };
        Assert.Equal(Verdict.Red, VerdictRule.Evaluate(flags, notFresh).Verdict);
    }

    [Fact]
    public void IsCandidate_CoversEveryLoadThatSomeSettingsCouldFlag()
    {
        static IntoleranceProfile P(ToleranceClass c, LactoseLoad l)
        {
            return new(new HistamineProfile(c, HistamineMechanisms.None, false), new LactoseProfile(l));
        }

        Assert.False(VerdictRule.IsCandidate(P(ToleranceClass.WellTolerated, LactoseLoad.None)));
        Assert.True(VerdictRule.IsCandidate(P(ToleranceClass.Uncertain, LactoseLoad.None)));
        Assert.True(VerdictRule.IsCandidate(P(ToleranceClass.Avoid, LactoseLoad.None)));
        Assert.True(VerdictRule.IsCandidate(P(ToleranceClass.WellTolerated, LactoseLoad.Low)));
        Assert.True(VerdictRule.IsCandidate(P(ToleranceClass.WellTolerated, LactoseLoad.High)));
    }

    [Fact]
    public void ManySupportingLeftOut_TastesTooDifferent_IsRed()
    {
        var histamine = HistamineOnly;
        string[] names = ["Sojasauce", "Mirin", "Fischsauce"];
        var two = VerdictRule.Evaluate([.. names.Take(2).Select(n => Flag(n, ToleranceClass.Avoid))], histamine);
        var three = VerdictRule.Evaluate([.. names.Select(n => Flag(n, ToleranceClass.Avoid))], histamine);

        Assert.Equal(Verdict.Yellow, two.Verdict);
        Assert.Equal(Verdict.Red, three.Verdict);
        Assert.True(three.HasUnfixableCore);
        Assert.Equal(3, VerdictRule.LeftOutSupporting(three.Flags).Count);
    }

    [Fact]
    public void LeftOutCount_IgnoresGarnishAndReplacedLines()
    {
        var histamine = HistamineOnly;
        var result = VerdictRule.Evaluate(
        [
            Flag("Sojasauce", ToleranceClass.Avoid),
            Flag("Mirin", ToleranceClass.Avoid),
            Flag("Petersilie", ToleranceClass.Avoid, role: StructuralRole.Garnish),
            Flag("Tomate", ToleranceClass.Avoid, replaceable: true),
        ], histamine);

        Assert.Equal(Verdict.Yellow, result.Verdict);
    }
}
