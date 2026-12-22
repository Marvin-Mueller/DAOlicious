using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>
/// The recipe list tells "no recipes yet" from "loading failed" by
/// <see cref="RecipeDbSchema.IsMissing"/>.
/// </summary>
public sealed class RecipeDbMissingTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("dao-missing-").FullName;

    /// <inheritdoc/>
    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void MissingFile_IsMissing() => Assert.True(RecipeDbSchema.IsMissing(ReadFailure("none.db")));

    [Fact]
    public void FileThatIsNoDatabase_IsMissing()
    {
        File.WriteAllText(Path.Combine(_dir, "text.db"), new string('x', 4096));

        Assert.True(RecipeDbSchema.IsMissing(ReadFailure("text.db")));
    }

    [Fact]
    public void LockedDatabase_IsNotMissing()
    {
        const int sqliteBusy = 5;

        Assert.False(RecipeDbSchema.IsMissing(new SqliteException("database is locked", sqliteBusy)));
    }

    private SqliteException ReadFailure(string file)
    {
        var query = new SqliteRecipeQuery($"Data Source={Path.Combine(_dir, file)};Mode=ReadOnly;Pooling=False");
        return Assert.Throws<SqliteException>(() => query.Query(new RecipeFilter(HideRed: false)));
    }
}
