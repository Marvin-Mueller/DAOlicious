using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>Measured histamine values in the stored flags (ADR 0075), an optional field without a new flags version.</summary>
public sealed partial class SqliteRecipeQueryTests
{
    [Fact]
    public void Flags_CarryMeasuredHistamine_AndOlderOrBrokenOnesHaveNone()
    {
        const string flags = """
            [{"display_name": "Parmesan", "role": "garnish", "histamine_class": "Avoid", "mechanisms": [],
              "freshness_dependent": false, "lactose": "Low", "canonical_name": "parmesan",
              "histamine_measured": {"group": "raw-milk-cheese", "source": "CB20", "samples": 20, "median": 18.38, "mean": 59.37, "max": 389.86}},
             {"display_name": "Spinat", "role": "defining", "histamine_class": "Avoid", "mechanisms": [],
              "freshness_dependent": false, "lactose": "None", "canonical_name": "spinat",
              "histamine_measured": {"group": "spinach", "source": "SP18", "samples": 18, "mean": 31.77, "max": 69.71}},
             {"display_name": "Tomate", "role": "defining", "histamine_class": "Avoid", "mechanisms": [],
              "freshness_dependent": false, "lactose": "None", "canonical_name": "tomate"},
             {"display_name": "Salami", "role": "defining", "histamine_class": "Avoid", "mechanisms": [],
              "freshness_dependent": false, "lactose": "None", "canonical_name": "salami",
              "histamine_measured": {"group": "dry-fermented-sausage", "samples": 209, "mean": 32.15, "max": 357.7}}]
            """;
        _connection.Execute($"""
            INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, instructions_json, ingested_at)
            VALUES ('measured-1', 'Pasta', 'https://example.org/m', 2, 0, '[]', '{flags}', '[]', '2026-12-10')
            """);

        var read = _query.GetById("measured-1")!.Flags;

        Assert.Equal(new MeasuredHistamine("raw-milk-cheese", "CB20", 20, 18.38m, 59.37m, 389.86m), read[0].HistamineMeasured);
        Assert.Null(read[1].HistamineMeasured!.Median);
        Assert.Null(read[2].HistamineMeasured);
        Assert.Null(read[3].HistamineMeasured);
    }
}
