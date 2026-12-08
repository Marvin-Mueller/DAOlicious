using DAOlicious.Domain;

namespace DAOlicious.Domain.Tests;

/// <summary>The two answers a menu may give (ADR 0033): never "fine", "probably not" only for described ingredients.</summary>
public sealed class DishEstimateTests
{
    private static readonly IntoleranceSettings Histamine = new(true, false, true);
    private static readonly IntoleranceSettings Lactose = new(false, true, true);

    private static FlaggedIngredient Flag(
        string name,
        ToleranceClass histamine = ToleranceClass.WellTolerated,
        LactoseLoad lactose = LactoseLoad.None,
        StructuralRole role = StructuralRole.Supporting,
        bool replaceable = false) =>
        new(name, role, histamine, HistamineMechanisms.None, false, lactose,
            replaceable ? new Substitution(name, "Ersatz", CookingContext.Any, SubstitutionQuality.Acceptable, "") : null,
            CanonicalName: name);

    private static DishEstimateResult Estimate(IReadOnlyList<FlaggedIngredient> flags, IntoleranceSettings person, params string[] likely) =>
        DishEstimate.For(VerdictRule.Evaluate(flags, [person]), f => likely.Contains(f.CanonicalName));

    [Fact]
    public void NothingFlagged_IsStillAsk_NeverFine()
    {
        var result = Estimate([], Histamine);

        Assert.Equal(DishAnswer.Ask, result.Answer);
        Assert.Empty(result.Points);
        Assert.Equal([DishAnswer.ProbablyNot, DishAnswer.Ask], Enum.GetValues<DishAnswer>());
    }

    [Fact]
    public void DescribedLoadBearingProblem_IsProbablyNot()
    {
        var result = Estimate([Flag("Tomate", ToleranceClass.Avoid, role: StructuralRole.Defining)], Histamine);

        Assert.Equal(DishAnswer.ProbablyNot, result.Answer);
        Assert.Equal([new DishPoint("Tomate", Likely: false, Blocking: true, CanonicalName: "Tomate")], result.Points);
    }

    [Fact]
    public void LikelyLoadBearingProblem_IsOnlyAsk()
    {
        var result = Estimate([Flag("Parmesan", ToleranceClass.Avoid, role: StructuralRole.Defining)], Histamine, "Parmesan");

        Assert.Equal(DishAnswer.Ask, result.Answer);
        Assert.Equal([new DishPoint("Parmesan", Likely: true, CanonicalName: "Parmesan")], result.Points);
    }

    [Fact]
    public void ReplaceableOrSupportingProblem_IsAsk_WithDescribedPointsFirst()
    {
        IReadOnlyList<FlaggedIngredient> flags =
        [
            Flag("Butter", lactose: LactoseLoad.High, replaceable: true),
            Flag("Rahm", lactose: LactoseLoad.High, role: StructuralRole.Defining, replaceable: true),
        ];

        var result = Estimate(flags, Lactose, "Butter");

        Assert.Equal(DishAnswer.Ask, result.Answer);
        Assert.Equal([new DishPoint("Rahm", false, CanonicalName: "Rahm"), new DishPoint("Butter", true, CanonicalName: "Butter")], result.Points);
    }

    [Fact]
    public void SameNameTwice_KeepsTheBlockingPoint_WhicheverComesFirst()
    {
        IReadOnlyList<FlaggedIngredient> flags =
        [
            Flag("Tomate", ToleranceClass.Avoid),
            Flag("Tomate", ToleranceClass.Avoid, role: StructuralRole.Defining),
        ];

        var result = Estimate(flags, Histamine);

        Assert.Equal(DishAnswer.ProbablyNot, result.Answer);
        Assert.Equal([new DishPoint("Tomate", Likely: false, Blocking: true, CanonicalName: "Tomate")], result.Points);
    }

    [Fact]
    public void FlagsThatConcernNobody_AreNoPoints()
    {
        var result = Estimate([Flag("Tomate", ToleranceClass.Avoid, role: StructuralRole.Defining)], Lactose);

        Assert.Equal(DishAnswer.Ask, result.Answer);
        Assert.Empty(result.Points);
    }
}
