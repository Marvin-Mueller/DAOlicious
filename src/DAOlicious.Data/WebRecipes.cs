using Microsoft.Data.Sqlite;

namespace DAOlicious.Data;

/// <summary>A recipe a portal has, by name and address only (ADR 0094): nobody has read or rated it.</summary>
/// <param name="Id">The id the recipe gets when it is imported.</param>
/// <param name="SourceUrl">The portal's page.</param>
/// <param name="Portal">The portal's name ("Fooby").</param>
/// <param name="Title">The dish, read back from the address by the ingest.</param>
public sealed record WebRecipe(string Id, string SourceUrl, string Portal, string Title);

/// <summary>Read side of the <c>web_recipes</c> table (written only by the ingest, <c>web_recipes.py</c>).</summary>
public interface IWebRecipes
{
    /// <summary>Every name; empty for a file without the table (older DB) or before the first search at night.</summary>
    IReadOnlyList<WebRecipe> All();

    /// <summary>
    /// The names that hold every one of <paramref name="words"/> somewhere, also across a gap
    /// ("kurbislasagne" in "Kürbis Lasagne"). The words are folded as <see cref="RecipeSearch"/> does.
    /// </summary>
    IReadOnlyList<WebRecipe> Holding(IReadOnlyList<string> words);

    /// <summary>The recipe with <paramref name="id"/>, or null.</summary>
    WebRecipe? Find(string id);
}

/// <summary>SQLite implementation of <see cref="IWebRecipes"/> over <c>recipes.db</c>.</summary>
public sealed class SqliteWebRecipes(string connectionString) : IWebRecipes
{
    /// <inheritdoc />
    public IReadOnlyList<WebRecipe> All() => Read("id IS NOT NULL", "");

    /// <inheritdoc />
    public IReadOnlyList<WebRecipe> Holding(IReadOnlyList<string> words)
    {
        // One word selects in SQL, the longest: what is left is a handful, checked here.
        ArgumentNullException.ThrowIfNull(words);
        return words.MaxBy(static w => w.Length) is { } longest
            ? [.. Read("instr(replace(words, ' ', ''), $value) > 0", longest)
                .Where(r => RecipeSearch.Normalize(r.Title).Replace(" ", "", StringComparison.Ordinal) is var joined
                    && words.All(w => joined.Contains(w, StringComparison.Ordinal)))]
            : [];
    }

    /// <inheritdoc />
    public WebRecipe? Find(string id) => Read("id = $value", id) is [var found, ..] ? found : null;

    private List<WebRecipe> Read(string condition, string value)
    {
        using var conn = new SqliteConnection(connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'web_recipes'";
        if (cmd.ExecuteScalar() is null)
        {
            return [];
        }

#pragma warning disable CA2100 // the condition is one of the three constants above, the value a parameter
        cmd.CommandText = $"SELECT id, source_url, portal, title FROM web_recipes WHERE {condition}";
#pragma warning restore CA2100
        _ = cmd.Parameters.AddWithValue("$value", value);
        using var reader = cmd.ExecuteReader();
        List<WebRecipe> all = [];
        while (reader.Read())
        {
            all.Add(new WebRecipe(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3)));
        }

        return all;
    }
}
