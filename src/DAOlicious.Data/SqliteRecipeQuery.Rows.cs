using DAOlicious.Domain;
using Microsoft.Data.Sqlite;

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
    private readonly Lock _rowsGate = new();
    private RowsSnapshot? _rows;

    /// <summary>One recipe as the list needs it, parsed once (fixed for a given database state).</summary>
    private sealed record ListRow(
        string Id,
        string Title,
        string SourceUrl,
        Verdict StoredVerdict,
        bool StoredUnfixableCore,
        IReadOnlyList<FlaggedIngredientDto> Flags,
        IReadOnlyList<RecipeIngredientDto> Ingredients,
        IReadOnlyList<FlaggedIngredientDto> DefaultRelevant,
        bool Legacy,
        string? ImagePath,
        int? TotalTime,
        string[] SearchNames,
        string[] CanonicalNames,
        string[] Tags,
        string? AddedAt,
        FoodTraits? Traits);

    private sealed record RowsSnapshot(FileStamp? Stamp, IReadOnlyList<ListRow> Rows);

    /// <summary>
    /// Size and last write time of the database file and its WAL. Every commit writes one of the
    /// two (rollback journal: the main file; WAL mode: the -wal file), and replacing the file
    /// (restore) changes the main file's stamp. Read per request: two stat calls, no SQL.
    /// <c>PRAGMA data_version</c> was the alternative, but it only compares within one connection
    /// that would have to stay open and does not notice a file that was swapped by a rename.
    /// </summary>
    private readonly record struct FileStamp(long Length, DateTime Written, long WalLength, DateTime WalWritten);

    /// <summary>
    /// The parsed rows, from memory while the file is unchanged. Databases without a file
    /// (in-memory, as in some tests) are read every time, since they have no stamp.
    /// </summary>
    private IReadOnlyList<ListRow> ListRows()
    {
        var stamp = StampOf(_databaseFile);
        lock (_rowsGate)
        {
            if (stamp is not null && _rows is { } cached && cached.Stamp == stamp)
            {
                return cached.Rows;
            }

            // Stamp taken before reading: a write during the read gives a newer stamp, so the
            // next request reads again instead of keeping a half-old list.
            var rows = ReadListRows();
            _rows = new RowsSnapshot(stamp, rows);
            return rows;
        }
    }

    private static FileStamp? StampOf(string? file)
    {
        if (file is null)
        {
            return null;
        }

        var db = new FileInfo(file);
        if (!db.Exists)
        {
            return null;
        }

        var wal = new FileInfo(file + "-wal");
        return wal.Exists
            ? new FileStamp(db.Length, db.LastWriteTimeUtc, wal.Length, wal.LastWriteTimeUtc)
            : new FileStamp(db.Length, db.LastWriteTimeUtc, -1, default);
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
                   {ListExtrasColumns(conn)}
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
            var (searchNames, canonicalNames) = IngredientNames(ingredients);
            rows.Add(new ListRow(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                (Verdict)reader.GetInt32(3),
                reader.GetInt32(4) != 0,
                flags,
                ingredients,
                // flags_json holds every candidate; the stored verdict is for the default
                // profile, so the default summary is filtered for the default profile too.
                RecipeEvaluation.Evaluate(flags, [IntoleranceSettings.Default]).Flags,
                legacy,
                reader.IsDBNull(7) ? null : reader.GetString(7),
                ReadTotalTime(reader, 8),
                searchNames,
                canonicalNames,
                ReadTags(reader, 12),
                reader.IsDBNull(13) ? null : reader.GetString(13),
                legacy ? null : ContainedTraits(flags)));
        }

        return rows;
    }

    /// <summary>Display names of the flags behind a verdict, in the chosen language.</summary>
    private static string[] Summary(IEnumerable<FlaggedIngredientDto> relevant, ContentLanguage language) =>
        [.. relevant
            .Where(f => !string.IsNullOrWhiteSpace(f.DisplayName))
            .Select(f => RecipeTranslations.Localize(f, language).DisplayName)];
}
