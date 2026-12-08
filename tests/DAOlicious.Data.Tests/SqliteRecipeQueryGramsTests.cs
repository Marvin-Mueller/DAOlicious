using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>Grams per serving in the stored flags (flags_version 6, docs/features/personal-thresholds.md).</summary>
public sealed partial class SqliteRecipeQueryTests
{
    [Fact]
    public void Flags_CarryTheirGrams_AndOlderFlagsHaveNone()
    {
        var withGrams = MilkFlagsV3.Replace("\"lactose\": \"High\",", "\"lactose\": \"High\", \"grams\": 62.5,", StringComparison.Ordinal);
        _connection.Execute($"""
            INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, instructions_json, ingested_at)
            VALUES ('milk-1', 'Milchsuppe', 'https://example.org/m', 0, 0, '[]', '{withGrams.Replace("'", "''", StringComparison.Ordinal)}', '[]', '2026-12-07'),
                   ('milk-2', 'Milchsuppe alt', 'https://example.org/n', 0, 0, '[]', '{MilkFlagsV3.Replace("'", "''", StringComparison.Ordinal)}', '[]', '2026-12-07')
            """);

        Assert.Equal(62.5m, Assert.Single(_query.GetById("milk-1")!.Flags).Grams);
        Assert.Null(Assert.Single(_query.GetById("milk-2")!.Flags).Grams);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-3.0)]
    public void ToDomain_NoPositiveAmount_IsUnknown(double grams)
    {
        var flag = new FlaggedIngredientDto("Milch", "Defining", "WellTolerated", [], false, "High", null, CanonicalName: "Milch", Grams: (decimal)grams);
        var person = ToleratedAmounts.Add(LactoseOnly[0], "Milch", 100);

        Assert.Null(RecipeEvaluation.ToDomain(flag).Grams);
        Assert.True(VerdictRule.IsProblematic(RecipeEvaluation.ToDomain(flag), person));
        Assert.False(VerdictRule.IsProblematic(RecipeEvaluation.ToDomain(flag with { Grams = 80m }), person));
    }
}
