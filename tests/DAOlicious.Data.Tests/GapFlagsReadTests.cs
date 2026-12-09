using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>
/// Stored knowledge gaps (flags_version 7, ADR 0070): read leniently, named for the people they
/// matter to, and never a verdict reason in stage 1 (docs/plans/unknown-lines.md).
/// </summary>
public sealed class GapFlagsReadTests
{
    private static FlaggedIngredientDto Gap(string? gap, string name = "sumach") =>
        new(name, "Defining", "WellTolerated", [], false, "None", null, Contains: [], MayContain: [], CanonicalName: name, Gap: gap);

    private static readonly FlaggedIngredientDto Tomato =
        new("Tomate", "Defining", "Avoid", ["HistamineLiberator"], false, "None", null, CanonicalName: "tomate");

    private static readonly IntoleranceSettings HistamineOnly = new(true, false, false);
    private static readonly IntoleranceSettings GlutenOnly = new(false, false, false, Avoid: FoodTraits.Gluten);

    [Theory]
    [InlineData("histamine", KnowledgeGap.Histamine)]
    [InlineData("Unknown", KnowledgeGap.Unknown)]
    [InlineData("allergens", KnowledgeGap.Unknown)] // a newer kind this app does not know is never "known"
    public void ToDomain_ParsesTheGapLeniently(string stored, KnowledgeGap expected) =>
        Assert.Equal(expected, RecipeEvaluation.ToDomain(Gap(stored)).Gap);

    [Fact]
    public void GapFlag_ReadWithoutItsGap_IsProblematicForNobody()
    {
        // What an older app image (rollback) sees: the flag without the field it does not know.
        var asOldReader = Gap(gap: null);
        IntoleranceSettings[] everyone = [HistamineOnly, GlutenOnly, new(true, true, false, AvoidLowLactose: true)];

        Assert.Equal(Verdict.Green, RecipeEvaluation.Evaluate([asOldReader], everyone).Verdict);
    }

    [Fact]
    public void EvaluatedFor_NamesTheGapsThatCount_AndKeepsTheVerdict()
    {
        var detail = new RecipeDetail("r1", "Suppe", "https://example.com", Verdict.Red, true, [],
            [Tomato, Gap("unknown"), Gap("histamine", "zatar")], []);

        var forHistamine = detail.EvaluatedFor([HistamineOnly]);
        var forGluten = detail.EvaluatedFor([GlutenOnly]);

        Assert.Equal(Verdict.Red, forHistamine.Verdict);
        Assert.Equal(["sumach", "zatar"], forHistamine.GapFlags!.Select(f => f.CanonicalName));
        Assert.Equal(["tomate"], forHistamine.Flags.Select(f => f.CanonicalName));
        Assert.Equal(Verdict.Green, forGluten.Verdict);
        Assert.Equal(["sumach"], forGluten.GapFlags!.Select(f => f.CanonicalName));
        Assert.Empty(forGluten.Flags);
    }

    [Fact]
    public void EvaluatedFor_ATolerantPerson_SeesNoGap() =>
        Assert.Empty(new RecipeDetail("r1", "Suppe", "https://example.com", Verdict.Green, false, [], [Gap("unknown")], [])
            .EvaluatedFor([HistamineOnly with { Tolerated = ["sumach"] }]).GapFlags!);
}
