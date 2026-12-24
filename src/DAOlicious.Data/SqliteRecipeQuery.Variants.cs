using System.Text.Json;
using System.Text.Json.Serialization;
using DAOlicious.Domain;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data;

/// <summary>
/// Reading written variants (table recipe_variants, ADR 0034) and own versions:
/// only rows on the original and the request household's own rows
/// (<c>own:&lt;household&gt;</c>, household one without a household); another household's
/// version is never read.
/// </summary>
public sealed partial class SqliteRecipeQuery
{
    private const string VariantsTable = "recipe_variants";

    /// <inheritdoc />
    public IReadOnlyList<StoredVariant> Variants(string recipeId)
    {
        ArgumentNullException.ThrowIfNull(recipeId);
        using var conn = OpenConnection();
        if (!VariantsTableExists(conn) || (household is not null && !RecipeHouseholds.Sees(conn, household, recipeId)))
        {
            // A DB from before schema version 4 (no variant was ever written), or a recipe this
            // household does not have (ADR 0036).
            return [];
        }

        using var cmd = conn.CreateCommand();
#pragma warning disable CA2100 // fixed column names or literals — no user input
        cmd.CommandText = $"""
            SELECT {VariantColumns(conn)}
            FROM   {VariantsTable}
            WHERE  recipe_id = @id AND (base = @original OR base = @own)
            ORDER  BY base, concerns
            """;
#pragma warning restore CA2100
        _ = cmd.Parameters.AddWithValue("@id", recipeId);
        _ = cmd.Parameters.AddWithValue("@original", StoredVariant.OriginalBase);
        _ = cmd.Parameters.AddWithValue("@own", StoredVariant.OwnBase(household ?? RecipeHouseholds.Home));
        using var reader = cmd.ExecuteReader();
        var variants = new List<StoredVariant>();
        while (reader.Read())
        {
            variants.Add(ReadVariant(reader));
        }

        return variants;
    }

    /// <summary>The columns <see cref="ReadVariant"/> reads, in its order (17 columns from 0).</summary>
    private static string VariantColumns(SqliteConnection conn) => $"""
        base, concerns, verdict, ingredients_json, flags_json, instructions_json, changes_json,
        prep_time_minutes, cook_time_minutes, rest_time_minutes, total_time_minutes,
        flags_version, source_hash, written_at,
        {VariantColumnOrNull(conn, "title")}, {VariantColumnOrNull(conn, "servings")},
        {VariantColumnOrNull(conn, "nutrition_json")}
        """;

    /// <summary>One variant row selected with <see cref="VariantColumns"/>.</summary>
    private static StoredVariant ReadVariant(SqliteDataReader reader)
    {
        var ingredientsJson = reader.GetString(3);
        var lines = DeserializeIngredients(ingredientsJson);
        var replaces = ReadReplaces(ingredientsJson, lines.Length);
        return new StoredVariant(
            reader.GetString(0),
            reader.GetString(1),
            (Verdict)reader.GetInt32(2),
            [.. lines.Select((line, i) => new VariantLine(line, replaces[i]))],
            DeserializeFlags(reader.GetString(4)),
            DeserializeInstructions(reader.GetString(5)),
            ReadChanges(reader.GetString(6)),
            reader.IsDBNull(7) ? null : reader.GetInt32(7),
            reader.IsDBNull(8) ? null : reader.GetInt32(8),
            reader.IsDBNull(9) ? null : reader.GetInt32(9),
            reader.IsDBNull(10) ? null : reader.GetInt32(10),
            IsLegacy(reader, 11),
            reader.GetString(12),
            reader.GetString(13),
            reader.IsDBNull(14) ? null : reader.GetString(14),
            reader.IsDBNull(15) ? null : reader.GetInt32(15),
            DeserializeNutrition(reader.IsDBNull(16) ? null : reader.GetString(16)),
            RecipeScores.Parse(reader.IsDBNull(16) ? null : reader.GetString(16)));
    }

    /// <summary>A column of recipe_variants, or "NULL" in a file from before schema 11.</summary>
    private static string VariantColumnOrNull(SqliteConnection conn, string column)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT COUNT(*) FROM pragma_table_info('{VariantsTable}') WHERE name = @name";
        _ = cmd.Parameters.AddWithValue("@name", column);
        var exists = Convert.ToInt64(cmd.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture) > 0;
        return exists ? column : "NULL";
    }

    private static bool VariantsTableExists(SqliteConnection connection)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = '{VariantsTable}'";
        return Convert.ToInt64(cmd.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture) > 0;
    }

    /// <summary>Base line index per variant line (-1 = new helper ingredient); -1 where unreadable.</summary>
    private static int[] ReadReplaces(string json, int count)
    {
        var result = Enumerable.Repeat(-1, count).ToArray();
        try
        {
            var raw = JsonSerializer.Deserialize<ReplacesJson?[]>(json, JsonOptions) ?? [];
            for (var i = 0; i < Math.Min(raw.Length, count); i++)
            {
                result[i] = raw[i]?.Replaces ?? -1;
            }
        }
        catch (JsonException)
        {
            // Lines stay "new": the page then marks more, never less.
        }

        return result;
    }

    private static VariantChange[] ReadChanges(string json)
    {
        try
        {
            return [.. (JsonSerializer.Deserialize<ChangeJson?[]>(json, JsonOptions) ?? [])
                .OfType<ChangeJson>()
                .Where(c => !string.IsNullOrWhiteSpace(c.Kind) && !string.IsNullOrWhiteSpace(c.Reason))
                .Select(c => new VariantChange(c.Kind!, c.Where, c.Reason!))];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private sealed class ReplacesJson
    {
        [JsonPropertyName("replaces")] public int? Replaces { get; set; }
    }

    private sealed class ChangeJson
    {
        [JsonPropertyName("kind")] public string? Kind { get; set; }
        [JsonPropertyName("where")] public int Where { get; set; }
        [JsonPropertyName("reason")] public string? Reason { get; set; }
    }
}
