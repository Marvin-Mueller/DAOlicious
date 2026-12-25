using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data;

/// <summary>
/// A recipe the nightly search found and rated, which nobody has imported (ADR 0094): title,
/// address and rating only, never the recipe's text.
/// </summary>
/// <param name="Id">The id the recipe gets when it is imported.</param>
/// <param name="SourceUrl">The portal's page.</param>
/// <param name="Portal">The portal's name ("Fooby").</param>
/// <param name="Title">The dish as the portal names it.</param>
/// <param name="TotalTimeMinutes">Total time; null when the page names none.</param>
/// <param name="Lines">One entry per ingredient line, with canonical name and role only.</param>
/// <param name="Flags">The stored flags, compared with the party's settings at runtime.</param>
/// <param name="FoundOn">The day it was found.</param>
public sealed record Discovery(
    string Id,
    string SourceUrl,
    string Portal,
    string Title,
    int? TotalTimeMinutes,
    IReadOnlyList<RecipeIngredientDto> Lines,
    IReadOnlyList<FlaggedIngredientDto> Flags,
    DateOnly FoundOn);

/// <summary>Read side of the <c>discoveries</c> table (written only by the ingest, <c>discover.py</c>).</summary>
public interface IDiscoveries
{
    /// <summary>
    /// Every find rated in the current flags format, newest first; empty for a file without the
    /// table (older DB). Finds in another format wait for nobody: they leave after a week.
    /// </summary>
    IReadOnlyList<Discovery> All();
}

/// <summary>SQLite implementation of <see cref="IDiscoveries"/> over <c>recipes.db</c>.</summary>
public sealed class SqliteDiscoveries(string connectionString) : IDiscoveries
{
    /// <inheritdoc />
    public IReadOnlyList<Discovery> All()
    {
        using var conn = new SqliteConnection(connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'discoveries'";
        if (cmd.ExecuteScalar() is null)
        {
            return [];
        }

        cmd.CommandText = """
            SELECT id, source_url, portal, title, total_time_minutes, lines_json, flags_json, found_on
            FROM discoveries WHERE flags_version = $version ORDER BY found_on DESC, id
            """;
        _ = cmd.Parameters.AddWithValue("$version", RecipeDbSchema.FlagsVersion);
        using var reader = cmd.ExecuteReader();
        List<Discovery> finds = [];
        while (reader.Read())
        {
            // Lines or flags that cannot be read would hide what somebody does not tolerate: no find then.
            var flagsJson = reader.GetString(6);
            var flags = SqliteRecipeQuery.DeserializeFlags(flagsJson);
            if (Lines(reader.GetString(5)) is { } lines
                && (flags.Length > 0 || flagsJson == "[]")
                && DateOnly.TryParseExact(reader.GetString(7), "yyyy-MM-dd", out var foundOn))
            {
                finds.Add(new Discovery(
                    reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3),
                    reader.IsDBNull(4) ? null : reader.GetInt32(4),
                    lines, flags, foundOn));
            }
        }

        return finds;
    }

    private static RecipeIngredientDto[]? Lines(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return [.. document.RootElement.EnumerateArray().Select(line => new RecipeIngredientDto(
                string.Empty, Text(line, "canonical_name"), Amount: null, Unit: null, Text(line, "role")))];
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private static string Text(JsonElement line, string property) =>
        line.TryGetProperty(property, out var value) ? value.GetString() ?? string.Empty : string.Empty;
}
