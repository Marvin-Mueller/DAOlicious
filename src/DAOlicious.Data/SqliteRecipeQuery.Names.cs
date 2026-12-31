using DAOlicious.Domain;

namespace DAOlicious.Data;

public sealed partial class SqliteRecipeQuery
{
    private readonly Lock _namesLock = new();
    private (string Key, int Max, IReadOnlyList<string> Names)? _names;
    private (string Key, Dictionary<string, string> Map)? _departments;
    private (string Key, Dictionary<string, string> Map)? _icons;
    private Snapshot<IReadOnlyDictionary<string, IReadOnlyList<string>>>? _translated;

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

    /// <inheritdoc />
    public IReadOnlyList<string> TranslatedIngredientNames(ContentLanguage language)
    {
        ArgumentNullException.ThrowIfNull(language);
        // Not cached: a translation can arrive without a new import, and only a diary sentence asks.
        using var conn = OpenConnection();
        return [.. RecipeTranslations.ReadSearchTerms(conn, language).Values.SelectMany(t => t.Items).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, string> IngredientDepartments()
    {
        // Same cache rule as the names: read again only after an import or a delete.
        using var conn = OpenConnection();
        var key = Stamp(conn);
        lock (_namesLock)
        {
            if (_departments is { } cached && cached.Key == key)
            {
                return cached.Map;
            }
        }

        var map = ReadDepartments(conn);
        lock (_namesLock)
        {
            _departments = (key, map);
        }

        return map;
    }

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, string> IngredientIcons()
    {
        // Same cache rule as the names: read again only after an import or a delete.
        using var conn = OpenConnection();
        var key = Stamp(conn);
        lock (_namesLock)
        {
            if (_icons?.Key != key)
            {
                _icons = (key, ReadIcons(conn));
            }

            return _icons.Value.Map;
        }
    }

    private static Dictionary<string, string> ReadIcons(Microsoft.Data.Sqlite.SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT ingredients_json, flags_json FROM recipes WHERE ingredients_json IS NOT NULL";
        Dictionary<string, string> icons = [];
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var lines = DeserializeIngredients(reader.GetString(0))
                .SelectMany(l => new[] { (Name: ShoppingList.NameOf(l), l.Icon), (Name: l.CanonicalName, l.Icon) });
            var swaps = reader.IsDBNull(1) ? [] : DeserializeFlags(reader.GetString(1))
                .Select(f => f.SuggestedSubstitution).OfType<SubstitutionDto>().Select(s => (Name: s.ToDisplay, s.Icon));
            foreach (var (name, icon) in lines.Concat(swaps))
            {
                if (icon is { Length: > 0 })
                {
                    _ = icons.TryAdd(ShoppingList.KeyOf(name), icon);
                }
            }
        }

        return icons;
    }

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> TranslatedIngredients() =>
        // By the file, not by Stamp: a translation is stored later than its recipe.
        WhileUnchanged(ref _translated, ReadTranslatedIngredients);

    private Dictionary<string, IReadOnlyList<string>> ReadTranslatedIngredients()
    {
        using var conn = OpenConnection();
        var lines = RecipeTranslations.ReadLines(conn);
        return HouseholdRows()
            .SelectMany(r => r.Ingredients
                .SelectMany((line, i) => lines[r.Id].Where(l => l.Count == r.Ingredients.Length).Select(l => (line.CanonicalName, Name: l[i].Item))
                    .Prepend((line.CanonicalName, Name: "")))
                .Concat(r.Flags.SelectMany(f => (f.DisplayNames?.Values ?? []).Select(name => (CanonicalName: f.CanonicalName ?? "", Name: name)))))
            .Where(n => n.CanonicalName.Length > 0)
            .GroupBy(n => n.CanonicalName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)[.. g.Select(n => n.Name).Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)], StringComparer.OrdinalIgnoreCase);
    }

    private static Dictionary<string, string> ReadDepartments(Microsoft.Data.Sqlite.SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT ingredients_json FROM recipes WHERE ingredients_json IS NOT NULL";

        var counts = new Dictionary<string, Dictionary<string, int>>(StringComparer.OrdinalIgnoreCase);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            foreach (var line in DeserializeIngredients(reader.GetString(0)))
            {
                var name = line.CanonicalName.Trim();
                var department = ShoppingDepartments.Normalize(line.Department);
                if (name.Length > 0 && department != ShoppingDepartments.Other)
                {
                    var perName = counts.TryGetValue(name, out var found) ? found : counts[name] = [with(StringComparer.Ordinal)];
                    perName[department] = perName.GetValueOrDefault(department) + 1;
                }
            }
        }

        // The most frequent department per name; on a tie the earlier one in the walking order.
        return counts.ToDictionary(
            c => c.Key,
            c => c.Value.OrderByDescending(d => d.Value).ThenBy(d => ShoppingDepartments.Rank(d.Key)).First().Key,
            StringComparer.OrdinalIgnoreCase);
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
}
