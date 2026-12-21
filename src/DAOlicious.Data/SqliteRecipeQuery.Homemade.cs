using DAOlicious.Domain;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data;

/// <summary>
/// Homemade ingredients (ADR 0073): where the household links a line to its own recipe, the
/// ingest stored the recipe's flags for that household in <c>recipe_homemade_flags</c>. The list
/// and the recipe page read that row in place of the shared flags; nothing is merged here.
/// Only the request household's rows are read (household one without a household). A file
/// without the table reads as "no links".
/// </summary>
public sealed partial class SqliteRecipeQuery
{
    private const string HomemadeTable = "recipe_homemade_flags";

    private const string LinksTable = "homemade_links";

    /// <inheritdoc/>
    public IReadOnlyList<StoredHomemadeLink> HomemadeLinks()
    {
        using var conn = OpenConnection();
        if (!HasTable(conn, LinksTable))
        {
            return [];
        }

        // Only links to a recipe still in the file that the household sees, as the ingest
        // (_sees in homemade.py) rates them; the trash is the web's.
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"""
            SELECT l.canonical_name, l.recipe_id, r.title
            FROM   {LinksTable} l JOIN recipes r ON r.id = l.recipe_id
            WHERE  l.household_id = @household
            ORDER  BY l.canonical_name
            """;
        var householdId = household ?? RecipeHouseholds.Home;
        _ = cmd.Parameters.AddWithValue("@household", householdId);
        var sees = RecipeHouseholds.Visibility(conn, householdId);
        using var reader = cmd.ExecuteReader();
        var links = new List<StoredHomemadeLink>();
        while (reader.Read())
        {
            if (!sees(reader.GetString(1)))
            {
                continue;
            }

            links.Add(new StoredHomemadeLink(reader.GetString(0), reader.GetString(1), reader.IsDBNull(2) ? "" : reader.GetString(2)));
        }

        return links;
    }

    private static bool HasTable(SqliteConnection conn, string table)
    {
        using var exists = conn.CreateCommand();
        exists.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = @table";
        _ = exists.Parameters.AddWithValue("@table", table);
        return exists.ExecuteScalar() is not null;
    }

    /// <summary>The household's overlay of one recipe, as stored by the ingest.</summary>
    private sealed record HomemadeRow(IReadOnlyList<FlaggedIngredientDto> Flags, Verdict Verdict, bool Unfixable, bool Legacy);

    /// <summary><paramref name="rows"/> with the household's homemade overlay where it has one, re-sorted when any.</summary>
    private IReadOnlyList<ListRow> WithHomemade(SqliteConnection conn, IReadOnlyList<ListRow> rows)
    {
        var overlay = HomemadeRows(conn, household ?? RecipeHouseholds.Home, null);
        return overlay.Count == 0 ? rows : [.. rows
            .Select(r => overlay.TryGetValue(r.Id, out var mine) ? r with
            {
                StoredVerdict = mine.Verdict,
                StoredUnfixableCore = mine.Unfixable,
                Flags = mine.Flags,
                DefaultRelevant = RecipeEvaluation.Evaluate(mine.Flags, [IntoleranceSettings.Default]).Flags,
                DefaultUncertain = mine.Verdict == Verdict.Yellow
                    && RecipeEvaluation.Evaluate(mine.Flags, [IntoleranceSettings.Default]).Uncertain,
                Legacy = mine.Legacy,
                Traits = mine.Legacy ? null : ContainedTraits(mine.Flags),
            } : r)
            .OrderBy(r => r.StoredVerdict)
            .ThenBy(r => r.Title, StringComparer.Ordinal)];
    }

    /// <summary><paramref name="detail"/> with the household's homemade overlay when it has one.</summary>
    private RecipeDetail WithHomemade(SqliteConnection conn, RecipeDetail detail) =>
        HomemadeRows(conn, household ?? RecipeHouseholds.Home, detail.Id).TryGetValue(detail.Id, out var mine)
            ? detail with { Verdict = mine.Verdict, HasUnfixableCore = mine.Unfixable, Flags = mine.Flags, HasLegacyFlags = mine.Legacy }
            : detail;

    /// <summary>The household's overlay rows by recipe id; only <paramref name="recipeId"/> when given.</summary>
    private static Dictionary<string, HomemadeRow> HomemadeRows(SqliteConnection conn, string householdId, string? recipeId)
    {
        var result = new Dictionary<string, HomemadeRow>(StringComparer.Ordinal);
        if (!HasTable(conn, HomemadeTable))
        {
            return result;
        }

        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"""
            SELECT recipe_id, flags_json, flags_version, verdict, has_unfixable_core
            FROM   {HomemadeTable}
            WHERE  household_id = @household AND (@id IS NULL OR recipe_id = @id)
            """;
        _ = cmd.Parameters.AddWithValue("@household", householdId);
        _ = cmd.Parameters.AddWithValue("@id", (object?)recipeId ?? DBNull.Value);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result[reader.GetString(0)] = new HomemadeRow(
                DeserializeFlags(reader.GetString(1)), (Verdict)reader.GetInt32(3), reader.GetInt32(4) != 0, IsLegacy(reader, 2));
        }

        return result;
    }
}
