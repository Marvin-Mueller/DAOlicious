using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>Reading the names of a portal's recipes (ADR 0094).</summary>
public sealed class WebRecipesTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("dao-web-").FullName;
    private string ConnectionString => $"Data Source={Path.Combine(_dir, "recipes.db")};Pooling=False";
    private SqliteWebRecipes Recipes => new(ConnectionString);

    /// <inheritdoc/>
    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void AFile_FromBeforeTheTable_HasNone()
    {
        Assert.Empty(Recipes.All());
        Assert.Empty(Recipes.Holding(["lasagne"]));
        Assert.Null(Recipes.Find("a"));
    }

    [Fact]
    public void Names_AreFoundByEveryWord_AlsoAcrossAGap()
    {
        Insert(("a", "Kürbis Lasagne mit Feta", "kurbis lasagne mit feta"), ("b", "Sommer Lasagne", "sommer lasagne"), ("c", "Rösti", "rosti"));

        Assert.Equal(3, Recipes.All().Count);
        Assert.Equal(["a", "b"], Ids("lasagne"));
        Assert.Equal(["a"], Ids("lasagne", "feta"));
        Assert.Equal(["a"], Ids("kurbislasagne"));
        Assert.Empty(Ids("gulasch"));
        Assert.Empty(Ids());
    }

    [Fact]
    public void ARecipe_IsFoundByItsId()
    {
        Insert(("a", "Rösti", "rosti"));

        Assert.Equal(new WebRecipe("a", "https://example.org/a", "Fooby", "Rösti"), Recipes.Find("a"));
        Assert.Null(Recipes.Find("b"));
    }

    private IEnumerable<string> Ids(params string[] words) => Recipes.Holding(words).Select(r => r.Id).Order(StringComparer.Ordinal);

    private void Insert(params (string Id, string Title, string Words)[] rows)
    {
        using var conn = new SqliteConnection(ConnectionString);
        conn.Open();
        conn.Execute("CREATE TABLE web_recipes (id TEXT PRIMARY KEY, source_url TEXT, portal TEXT, title TEXT, words TEXT)");
        foreach (var (id, title, words) in rows)
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "INSERT INTO web_recipes VALUES ($id, 'https://example.org/' || $id, 'Fooby', $title, $words)";
            _ = cmd.Parameters.AddWithValue("$id", id);
            _ = cmd.Parameters.AddWithValue("$title", title);
            _ = cmd.Parameters.AddWithValue("$words", words);
            _ = cmd.ExecuteNonQuery();
        }
    }
}
