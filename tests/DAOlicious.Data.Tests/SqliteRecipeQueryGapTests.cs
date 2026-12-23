using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>Knowledge gaps in the stored flags (flags_version 7, ADR 0070).</summary>
public sealed partial class SqliteRecipeQueryTests
{
    [Fact]
    public void Flags_CarryTheirGap_AndOlderFlagsHaveNone()
    {
        const string flags = """
            [{"display_name": "Sumach", "role": "supporting", "histamine_class": "WellTolerated", "mechanisms": [],
              "freshness_dependent": false, "lactose": "None", "canonical_name": "sumach", "gap": "unknown"},
             {"display_name": "Tomate", "role": "defining", "histamine_class": "Avoid", "mechanisms": [],
              "freshness_dependent": false, "lactose": "None", "canonical_name": "tomate"}]
            """;
        _connection.Execute($"""
            INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, instructions_json, ingested_at)
            VALUES ('gap-1', 'Suppe', 'https://example.org/g', 0, 0, '[]', '{flags}', '[]', '2026-12-09')
            """);

        var read = _query.GetById("gap-1")!.Flags;

        Assert.Equal("unknown", read[0].Gap);
        Assert.Null(read[1].Gap);
        Assert.Equal(KnowledgeGap.Unknown, RecipeEvaluation.ToDomain(read[0]).Gap);
        Assert.Equal(KnowledgeGap.None, RecipeEvaluation.ToDomain(read[1]).Gap);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Query_PutsUncheckedRecipesBehindKnownSwaps(bool forAudience)
    {
        const string flags = """
            [{"display_name": "Sumach", "role": "supporting", "histamine_class": "WellTolerated", "mechanisms": [],
              "freshness_dependent": false, "lactose": "None", "canonical_name": "sumach", "gap": "unknown"}]
            """;
        // The title sorts before every other recipe, so only the missing check can move it back.
        _connection.Execute($"""
            INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, instructions_json, ingested_at)
            VALUES ('unchecked-1', 'Aal mit Sumach', 'https://example.org/u', 1, 0, '[]', '{flags}', '[]', '2026-12-09')
            """);

        var results = _query.Query(new RecipeFilter(HideRed: false, Audience: forAudience ? [IntoleranceSettings.Default] : null));

        Assert.True(Assert.Single(results, r => r.Id == "unchecked-1").Uncertain);
        Assert.Contains(results, r => r.PickOrder == 1);
        Assert.Contains(results, r => r.PickOrder == 3);
        Assert.Equal(results.Select(r => r.PickOrder).Order(), results.Select(r => r.PickOrder));
    }
}
