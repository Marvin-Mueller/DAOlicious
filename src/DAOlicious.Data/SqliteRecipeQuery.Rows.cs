using DAOlicious.Domain;
using Microsoft.Data.Sqlite;
using static DAOlicious.Data.RecipeListFacts;

namespace DAOlicious.Data;

/// <summary>
/// The parsed list rows of <see cref="SqliteRecipeQuery"/>: every list request used to read all
/// rows and deserialize every <c>flags_json</c> again. Now the rows are read and parsed once and
/// kept in memory until the database file changes; filtering and the per-party rating
/// (<see cref="VerdictRule"/> via <see cref="RecipeEvaluation"/>) still run per request on the
/// parsed rows. Still read-only and deterministic: the same file gives the same rows.
/// </summary>
public sealed partial class SqliteRecipeQuery
{
    /// <summary>
    /// A file written less than this before its stamp was taken is "racily clean": file times
    /// move in coarse kernel ticks, so a second commit in the same tick could leave the stamp
    /// as it was. Rows read from such a state are served but not kept.
    /// </summary>
    private static readonly TimeSpan RacyWindow = TimeSpan.FromSeconds(2);

    private Snapshot<IReadOnlyList<ListRow>>? _rows;

    /// <summary>
    /// One recipe as the list needs it, parsed once (fixed for a given database state). The
    /// cached rows, including the arrays <see cref="SearchNames"/>, <see cref="CanonicalNames"/>,
    /// <see cref="MainNames"/> and <see cref="Tags"/>, are shared by every request: never change them.
    /// </summary>
    private sealed record ListRow(
        string Id,
        string Title,
        string SourceUrl,
        Verdict StoredVerdict,
        bool StoredUnfixableCore,
        IReadOnlyList<FlaggedIngredientDto> Flags,
        RecipeIngredientDto[] Ingredients,
        IReadOnlyList<FlaggedIngredientDto> DefaultRelevant,
        bool Legacy,
        string? ImagePath,
        int? TotalTime,
        string[] SearchNames,
        string[] CanonicalNames,
        string[] Tags,
        string? AddedAt,
        FoodTraits? Traits,
        string[] MainNames,
        RecipeScores? Scores,
        RecipeSeason? Season,
        bool HasOwnTitle = false,
        bool DefaultUncertain = false,
        bool? Oven = null);

    /// <summary>What was read from the database file while it had the stamp.</summary>
    private sealed record Snapshot<T>(RecipeDbFileStamp Stamp, T Value);

    /// <summary>The parsed rows, from memory while the file is unchanged.</summary>
    private IReadOnlyList<ListRow> ListRows() => WhileUnchanged(ref _rows, ReadListRows);

    /// <summary>
    /// A value read from the database, kept while the file is unchanged. Databases without a file
    /// (in-memory, as in some tests) are read every time, since they have no stamp. The read
    /// runs outside any lock: two parallel re-reads are cheaper than a queue of waiting requests.
    /// </summary>
    private T WhileUnchanged<T>(ref Snapshot<T>? kept, Func<T> read)
    {
        var takenAt = DateTime.UtcNow;
        var stamp = RecipeDbFileStamp.Of(_databaseFile);
        if (stamp is { } current && Volatile.Read(ref kept) is { } cached && cached.Stamp == current)
        {
            return cached.Value;
        }

        // Stamp taken before reading: a write during the read gives a newer stamp, so the
        // next request reads again instead of keeping a half-old value.
        var value = read();
        Volatile.Write(ref kept, stamp is { } s && s.Newest < takenAt - RacyWindow ? new Snapshot<T>(s, value) : null);
        return value;
    }

    /// <summary>The database file behind a connection string; null for in-memory databases.</summary>
    private static string? DatabaseFile(string connectionString)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);
        var source = builder.DataSource;
        return builder.Mode == SqliteOpenMode.Memory
               || string.IsNullOrWhiteSpace(source)
               || source.Equals(":memory:", StringComparison.OrdinalIgnoreCase)
               || source.StartsWith("file:", StringComparison.OrdinalIgnoreCase)
            ? null
            : Path.GetFullPath(source);
    }

    private List<ListRow> ReadListRows()
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
#pragma warning disable CA2100 // fixed column names or literals — no user input
        cmd.CommandText = $"""
            SELECT id, title, source_url, verdict, has_unfixable_core, flags_json, {FlagsVersionExpression(conn)}, image_path,
                   {ListExtrasColumns(conn)}, {ColumnOrNull(conn, "nutrition_json")}, {ColumnOrNull(conn, "season_json")},
                   {ColumnOrNull(conn, "step_tags_json")}
            FROM   recipes
            ORDER  BY verdict, title
            """;
#pragma warning restore CA2100

        var rows = new List<ListRow>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var flags = DeserializeFlags(reader.GetString(5));
            var legacy = IsLegacy(reader, 6);
            var ingredients = reader.IsDBNull(11) ? [] : DeserializeIngredients(reader.GetString(11));
            var (searchNames, canonicalNames) = NamesOf(ingredients);
            // flags_json holds every candidate; the stored verdict is for the default
            // profile, so the default summary is filtered for the default profile too.
            var forDefault = RecipeEvaluation.Evaluate(flags, [IntoleranceSettings.Default]);
            var stored = (Verdict)reader.GetInt32(3);
            rows.Add(new ListRow(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                stored,
                reader.GetInt32(4) != 0,
                flags,
                ingredients,
                forDefault.Flags,
                legacy,
                reader.IsDBNull(7) ? null : reader.GetString(7),
                ReadTotalTime(reader, 8),
                searchNames,
                canonicalNames,
                ReadTags(reader, 12),
                reader.IsDBNull(13) ? null : reader.GetString(13),
                legacy ? null : ContainedTraits(flags),
                MainNames(ingredients),
                RecipeScores.Parse(reader.IsDBNull(14) ? null : reader.GetString(14)),
                RecipeSeason.Parse(reader.IsDBNull(15) ? null : reader.GetString(15)),
                // Uncertain only where the stored verdict agrees (a row from before ADR 0074 is
                // re-rated on the next start; until then it keeps its stored colour and label).
                DefaultUncertain: stored == Verdict.Yellow && forDefault.Uncertain,
                Oven: StepTags.Parse(reader.IsDBNull(16) ? null : reader.GetString(16)).NeedsOven()));
        }

        return rows;
    }
}
