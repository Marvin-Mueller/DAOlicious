using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>Stored amount classes (flags_version 5, ADR 0028) are read leniently and only ever lift what they say.</summary>
public sealed class DoseFlagsReadTests
{
    private static FlaggedIngredientDto Honey(IReadOnlyDictionary<string, string>? doses) =>
        new("Honig", "Defining", "WellTolerated", [], false, "None", null,
            Contains: ["Fructose", "Honey"], CanonicalName: "honig", Doses: doses);

    private static readonly IntoleranceSettings SmallFine =
        new(false, false, true) { Avoid = FoodTraits.Fructose, SmallAmountsFine = FoodTraits.Fructose };

    [Fact]
    public void ToDomain_ReadsTheClasses()
    {
        var flag = RecipeEvaluation.ToDomain(Honey(new Dictionary<string, string> { ["Fructose"] = "small", ["Sorbitol"] = "large" }));

        Assert.Equal(DoseClass.Small, flag.Doses![FoodTraits.Fructose]);
        Assert.Equal(DoseClass.Large, flag.Doses[FoodTraits.Sorbitol]);
        Assert.Equal(FoodTraits.Fructose, flag.SmallDose);
    }

    [Fact]
    public void ToDomain_UnknownValues_LiftNothing()
    {
        var flag = RecipeEvaluation.ToDomain(Honey(new Dictionary<string, string> { ["Fructose"] = "tiny", ["Starch"] = "small" }));

        Assert.Equal(DoseClass.Unknown, Assert.Single(flag.Doses!).Value);
        Assert.Equal(FoodTraits.None, flag.SmallDose);
        Assert.Null(RecipeEvaluation.ToDomain(Honey(null)).Doses);
    }

    [Fact]
    public void SmallHoney_IsGreen_ForSomeoneWhoTakesSmallAmounts_AndRedOtherwise()
    {
        var flags = new[] { Honey(new Dictionary<string, string> { ["Fructose"] = "small" }) };

        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([.. flags.Select(RecipeEvaluation.ToDomain)], SmallFine).Verdict);
        Assert.Equal(Verdict.Red, VerdictRule.Evaluate(
            [.. flags.Select(RecipeEvaluation.ToDomain)], SmallFine with { SmallAmountsFine = FoodTraits.None }).Verdict);
    }
}
