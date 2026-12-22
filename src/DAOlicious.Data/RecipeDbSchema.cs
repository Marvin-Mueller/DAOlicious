using System.Data.Common;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data;

/// <summary>
/// The versioned contract of <c>recipes.db</c> between the Python ingest (writes) and this
/// read side (<c>data/recipes-db-contract.json</c>, <c>docs/data-contract.md</c>). The ingest
/// stamps its schema version into <c>PRAGMA user_version</c>; the app reads it only to report
/// it, and keeps reading older files through its column checks.
/// </summary>
public static class RecipeDbSchema
{
    /// <summary>Newest schema version this read side knows (<c>SCHEMA_VERSION</c> in <c>write_db.py</c>).</summary>
    public const int KnownVersion = 18;

    /// <summary>Newest <c>flags_json</c> format this read side understands (<c>RecipeOutputDto.CurrentFlagsVersion</c>).</summary>
    public const int FlagsVersion = 10;

    /// <summary>
    /// Schema version stamped in the file: 0 = from before the version existed, null = the
    /// file is missing or cannot be read (no import yet, broken file).
    /// </summary>
    public static int? ReadVersion(string dbPath)
    {
        if (!File.Exists(dbPath))
        {
            return null;
        }

        try
        {
            using var conn = OpenReadOnly(dbPath);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "PRAGMA user_version";
            return Convert.ToInt32(cmd.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
        }
        catch (SqliteException)
        {
            return null;
        }
    }

    /// <summary>
    /// Whether a failed read means there is no usable recipe DB yet (missing file, not a
    /// database), as opposed to a passing problem such as a lock.
    /// </summary>
    public static bool IsMissing(DbException exception) =>
        exception is SqliteException
        {
            SqliteErrorCode: 14 // SQLITE_CANTOPEN
                or 26 // SQLITE_NOTADB
                or 1 // SQLITE_ERROR (generic, also thrown for a missing file)
        };

    /// <summary>
    /// A read-only, unpooled connection to the file, for the small status reads that must not
    /// hold the file open (schema version, <see cref="KnowledgeCoverage"/>).
    /// </summary>
    internal static SqliteConnection OpenReadOnly(string dbPath)
    {
        var conn = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
        }.ToString());
        try
        {
            conn.Open();
            return conn;
        }
        catch
        {
            conn.Dispose();
            throw;
        }
    }
}
