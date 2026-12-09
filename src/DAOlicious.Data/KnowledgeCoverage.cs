using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data;

/// <summary>
/// The knowledge coverage count the ingest stores after an import or re-rate
/// (<c>ingest_meta</c> row <c>knowledge_coverage</c>, <c>ingest/daolicious_ingest/coverage.py</c>,
/// features/unknown-lines.md stage 1b): how many stored recipe lines no rating list knows, and the
/// most frequent of those names. Read only for <c>/ops/status</c>, never for a verdict.
/// </summary>
public static class KnowledgeCoverage
{
    /// <summary><c>ingest_meta</c> key of the row (<c>COVERAGE_KEY</c> in <c>coverage.py</c>).</summary>
    public const string MetaKey = "knowledge_coverage";

    /// <summary>
    /// The stored count as JSON, or null when the file, the table or the row is missing
    /// (no import or re-rate since the count existed) or the value is not valid JSON.
    /// </summary>
    public static JsonElement? Read(string dbPath)
    {
        if (!File.Exists(dbPath))
        {
            return null;
        }

        try
        {
            using var conn = RecipeDbSchema.OpenReadOnly(dbPath);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT value FROM ingest_meta WHERE key = $key";
            _ = cmd.Parameters.AddWithValue("$key", MetaKey);
            if (cmd.ExecuteScalar() is not string value)
            {
                return null;
            }

            using var doc = JsonDocument.Parse(value);
            return doc.RootElement.Clone();
        }
        catch (SqliteException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
