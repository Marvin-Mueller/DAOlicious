using Microsoft.Data.Sqlite;

namespace DAOlicious.Data;

/// <summary>
/// Consistent copies of an SQLite file for backups. <c>VACUUM INTO</c> works on a
/// read-only connection and is safe while the app (or an import) uses the DB.
/// </summary>
public static class DatabaseSnapshot
{
    /// <summary>Writes a consistent, compacted copy of <paramref name="sourcePath"/> to <paramref name="targetPath"/>.</summary>
    public static void CopyTo(string sourcePath, string targetPath)
    {
        using var conn = Open(sourcePath);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "VACUUM INTO $target";
        _ = cmd.Parameters.AddWithValue("$target", targetPath);
        _ = cmd.ExecuteNonQuery();
    }

    /// <summary>Number of recipes in the given recipe DB (for backup verification).</summary>
    public static long CountRecipes(string dbPath)
    {
        using var conn = Open(dbPath);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM recipes";
        return Convert.ToInt64(cmd.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
    }

    private static SqliteConnection Open(string path)
    {
        var conn = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
        }.ToString());
        conn.Open();
        return conn;
    }
}
