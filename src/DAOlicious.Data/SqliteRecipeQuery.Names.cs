using DAOlicious.Domain;

namespace DAOlicious.Data;

public sealed partial class SqliteRecipeQuery
{
    private readonly Lock _namesLock = new();
    private (string Key, int Max, IReadOnlyList<string> Names)? _names;

    /// <inheritdoc />
    public IReadOnlyList<string> IngredientNames(int max = 800)
    {
        // Canonical names as stored at import: exactly what a dislike is compared with
        // (TasteRule), so every suggestion can match. One read of a column, no knowledge base.
        // Cached until a recipe is added, removed or imported again (count and newest import
        // time change), so a person page does not read every recipe on each visit.
        using var conn = OpenConnection();
        var key = Stamp(conn);
        lock (_namesLock)
        {
            if (_names is { } cached && cached.Key == key && cached.Max == max)
            {
                return cached.Names;
            }
        }

        var names = ReadIngredientNames(conn, max);
        lock (_namesLock)
        {
            _names = (key, max, names);
        }

        return names;
    }

    private static string Stamp(Microsoft.Data.Sqlite.SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) || '|' || IFNULL(MAX(ingested_at), '') FROM recipes";
        return Convert.ToString(cmd.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture) ?? "";
    }

    private static IReadOnlyList<string> ReadIngredientNames(Microsoft.Data.Sqlite.SqliteConnection conn, int max)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT ingredients_json FROM recipes WHERE ingredients_json IS NOT NULL";

        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            foreach (var name in DeserializeIngredients(reader.GetString(0))
                .Select(i => i.CanonicalName.Trim())
                .Where(n => !string.IsNullOrEmpty(n) && n.Length <= 40)
                .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                counts[name] = counts.GetValueOrDefault(name) + 1;
            }
        }

        // The most frequent ones when there are many, shown in alphabetical order.
        var german = StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("de"), ignoreCase: true);
        return [.. counts
            .OrderByDescending(c => c.Value).ThenBy(c => c.Key, german)
            .Take(max)
            .Select(c => c.Key)
            .Order(german)];
    }

    /// <summary>
    /// Canonical names of the lines the ingest rated as defining the dish (role "Defining"):
    /// what a recipe is "made of", for variety in the week plan. Empty when no role was stored.
    /// </summary>
    internal static string[] MainNames(IEnumerable<RecipeIngredientDto> ingredients) =>
        [.. ingredients
            .Where(i => string.Equals(i.Role, nameof(StructuralRole.Defining), StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(i.CanonicalName))
            .Select(i => i.CanonicalName)
            .Distinct(StringComparer.Ordinal)];
}
