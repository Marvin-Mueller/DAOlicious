namespace DAOlicious.Data;

/// <summary>
/// Size and last write time of the recipe database file and its WAL, taken with <c>stat</c> only.
/// Every commit writes the main file (rollback mode) or appends to or rewrites the -wal file
/// (WAL mode), so one of the two write times moves; a write in the same coarse kernel tick
/// as the stamp is for the reader to handle (<c>SqliteRecipeQuery.RacyWindow</c>). Replacing the
/// file (restore) changes the main file's stamp. A missing and an empty WAL count the same:
/// SQLite creates and deletes an empty one as connections open and close.
/// Never open the database files themselves here (e.g. to read the header change counter):
/// on POSIX, closing any descriptor of a file drops every lock this process holds on it,
/// SQLite's included, so a parallel ingest process could checkpoint and reset the WAL under
/// the app's open connections, which then keep serving the old state (recipe page showed
/// the title from before an edit in CI). <c>PRAGMA data_version</c> was the alternative, but
/// it only compares within one connection that would have to stay open and does not notice
/// a file that was swapped by a rename.
/// </summary>
public readonly record struct RecipeDbFileStamp(long Length, DateTime Written, long WalLength, DateTime WalWritten)
{
    /// <summary>The later of the two write times.</summary>
    public DateTime Newest => Written > WalWritten ? Written : WalWritten;

    /// <summary>The stamp of the database at <paramref name="file"/>; null when there is no such file.</summary>
    public static RecipeDbFileStamp? Of(string? file)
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
        return wal.Exists && wal.Length > 0
            ? new RecipeDbFileStamp(db.Length, db.LastWriteTimeUtc, wal.Length, wal.LastWriteTimeUtc)
            : new RecipeDbFileStamp(db.Length, db.LastWriteTimeUtc, 0, default);
    }

    /// <summary>Unambiguous text (ticks): the default format would drop everything below a second.</summary>
    public override string ToString() => FormattableString.Invariant($"{Length}.{Written.Ticks}.{WalLength}.{WalWritten.Ticks}");
}
