namespace DAOlicious.Data;

public sealed partial class SqliteRecipeQuery
{
    /// <inheritdoc />
    public IReadOnlyList<string> IngredientNames(int max = 800)
    {
        // Canonical names as stored at import: exactly what a dislike is compared with
        // (TasteRule), so every suggestion can match. One read of a column, no knowledge base.
        using var conn = OpenConnection();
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
}
