using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>Tests for deleting recipes (ADR 0013).</summary>
public sealed class SqliteRecipeCommandsTests : IDisposable
{
    private const string ConnectionString = "Data Source=test_recipe_commands;Mode=Memory;Cache=Shared";

    private readonly SqliteConnection _connection = new(ConnectionString);
    private readonly SqliteRecipeCommands _commands = new(ConnectionString);

    public SqliteRecipeCommandsTests()
    {
        _connection.Open();
        _connection.Execute("""
            CREATE TABLE recipes (
                id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL,
                verdict INTEGER NOT NULL, has_unfixable_core INTEGER NOT NULL,
                ingredients_json TEXT NOT NULL, flags_json TEXT NOT NULL,
                image_path TEXT, ingested_at TEXT NOT NULL)
        """);
        _connection.Execute("""
            INSERT INTO recipes VALUES
              ('a', 'Gratin', 'manual', 1, 0, '[]', '[]', '/recipe-images/a.jpg', '2026-12-07'),
              ('b', 'Suppe', 'manual', 0, 0, '[]', '[]', NULL, '2026-12-07')
        """);
    }

    /// <inheritdoc/>
    public void Dispose() => _connection.Dispose();

    private long Count()
    {
        using var cmd = new SqliteCommand("SELECT COUNT(*) FROM recipes", _connection);
        return (long)cmd.ExecuteScalar()!;
    }

    [Fact]
    public void Delete_RemovesOnlyThatRecipe_AndReturnsItsImage()
    {
        var deleted = _commands.Delete("a");

        Assert.Equal(new RecipeDeletion("a", "Gratin", "/recipe-images/a.jpg"), deleted);
        Assert.Equal(1, Count());
    }

    [Fact]
    public void Delete_WithoutImage_ReturnsNullImage()
    {
        Assert.Null(_commands.Delete("b")!.ImagePath);
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("")]
    [InlineData("' OR 1=1 --")]
    public void Delete_UnknownId_ChangesNothing(string id)
    {
        Assert.Null(_commands.Delete(id));
        Assert.Equal(2, Count());
    }
}
