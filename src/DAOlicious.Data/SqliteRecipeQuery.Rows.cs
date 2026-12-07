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
    /// <summary>
    /// A file written less than this before its stamp was taken is "racily clean": file times
    /// move in coarse kernel ticks, so a second commit in the same tick could leave the stamp
    /// as it was. Rows read from such a state are served but not kept.
    /// </summary>
    private static readonly TimeSpan RacyWindow = TimeSpan.FromSeconds(2);

    private RowsSnapshot? _rows;

    /// <summary>
    /// One recipe as the list needs it, parsed once (fixed for a given database state). The
    /// cached rows, including the arrays <see cref="SearchNames"/>, <see cref="CanonicalNames"/>
    /// and <see cref="Tags"/>, are shared by every request: never change them.
    /// </summary>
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

    private sealed record RowsSnapshot(FileStamp Stamp, IReadOnlyList<ListRow> Rows);

    /// <summary>
    /// Size, last write time and SQLite header counters of the database file and its WAL. Every
    /// commit in rollback mode bumps the file change counter (header bytes 24..27); in WAL mode
    /// it appends frames to the -wal file, and a WAL restart changes its checkpoint sequence and
    /// salts (WAL header bytes 12..23). Replacing the file (restore) changes the main file's
    /// stamp. A missing and an empty WAL count the same: SQLite creates and deletes an empty one
    /// as connections open and close. Read per request: two stat calls and two tiny reads, no SQL.
    /// <c>PRAGMA data_version</c> was the alternative, but it only compares within one connection
    /// that would have to stay open and does not notice a file that was swapped by a rename.
    /// </summary>
    private readonly record struct FileStamp(
        long Length, DateTime Written, uint ChangeCounter,
        long WalLength, DateTime WalWritten, UInt128 WalHeader)
    {
        public DateTime Newest => Written > WalWritten ? Written : WalWritten;
    }

    /// <summary>
    /// The parsed rows, from memory while the file is unchanged. Databases without a file
    /// (in-memory, as in some tests) are read every time, since they have no stamp. The read
    /// runs outside any lock: two parallel re-reads are cheaper than a queue of waiting requests.
    /// </summary>
    private IReadOnlyList<ListRow> ListRows()
    {
        var takenAt = DateTime.UtcNow;
        var stamp = StampOf(_databaseFile);
        if (stamp is { } current && Volatile.Read(ref _rows) is { } cached && cached.Stamp == current)
        {
            return cached.Rows;
        }

        // Stamp taken before reading: a write during the read gives a newer stamp, so the
        // next request reads again instead of keeping a half-old list.
        var rows = ReadListRows();
        Volatile.Write(ref _rows, stamp is { } s && s.Newest < takenAt - RacyWindow
            ? new RowsSnapshot(s, rows)
            : null);
        return rows;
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

        try
        {
            var counter = (uint)ReadHeader(file, 24, 4, db.Length);
            var wal = new FileInfo(file + "-wal");
            return wal.Exists && wal.Length > 0
                ? new FileStamp(db.Length, db.LastWriteTimeUtc, counter,
                    wal.Length, wal.LastWriteTimeUtc, ReadHeader(wal.FullName, 12, 12, wal.Length))
                : new FileStamp(db.Length, db.LastWriteTimeUtc, counter, 0, default, 0);
        }
        catch (IOException)
        {
            // The file vanished or is being swapped right now: no stamp, read without caching.
            return null;
        }
    }

    /// <summary>Up to 16 header bytes at <paramref name="offset"/> as one number; 0 if the file is shorter.</summary>
    private static UInt128 ReadHeader(string path, int offset, int count, long length)
    {
        if (length < offset + count)
        {
            return 0;
        }

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);
        Span<byte> buffer = stackalloc byte[count];
        stream.Position = offset;
        stream.ReadExactly(buffer);
        UInt128 value = 0;
        foreach (var b in buffer)
        {
            value = (value << 8) | b;
        }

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
