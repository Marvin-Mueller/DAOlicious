namespace DAOlicious.Data;

/// <summary>Ingredient check over the stored flags and ingredient lines (read-only).</summary>
public sealed partial class SqliteRecipeQuery : IIngredientCatalog
{
    private (string Key, IReadOnlyList<IngredientInfo> Index)? _index;

    /// <inheritdoc />
    public IngredientInfo? FindIngredient(string? query, ContentLanguage? language = null, IReadOnlySet<string>? excludeIds = null) =>
        (query ?? "").Trim().Length < IngredientCatalog.MinQueryLength
            ? null
            : IngredientCatalog.Find(IngredientCatalog.Build(ReadIngredients(excludeIds)), query, language);

    /// <inheritdoc />
    public IReadOnlyList<IngredientInfo> Ingredients(IReadOnlySet<string>? excludeIds = null)
    {
        // Same cache rule as the names, plus which recipes count. A single question (FindIngredient)
        // reads fresh: import times have whole seconds, and it decides about allergens.
        string key;
        using (var conn = OpenConnection())
        {
            var visible = household is null ? null : RecipeHouseholds.Visibility(conn, household);
            key = $"{Stamp(conn)}\n{string.Join('\n', RecipeIds(conn).Where(id => excludeIds?.Contains(id) != true && visible?.Invoke(id) != false))}";
        }

        lock (_namesLock)
        {
            if (_index is { } cached && cached.Key == key)
            {
                return cached.Index;
            }
        }

        var index = IngredientCatalog.Build(ReadIngredients(excludeIds));
        lock (_namesLock)
        {
            _index = (key, index);
        }

        return index;
    }

    private static List<string> RecipeIds(Microsoft.Data.Sqlite.SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id FROM recipes ORDER BY id";
        using var reader = cmd.ExecuteReader();
        var ids = new List<string>();
        while (reader.Read())
        {
            ids.Add(reader.GetString(0));
        }

        return ids;
    }

    private List<(IReadOnlyList<FlaggedIngredientDto> Flags, IReadOnlyList<RecipeIngredientDto> Ingredients, bool Legacy)> ReadIngredients(IReadOnlySet<string>? excludeIds)
    {
        using var conn = OpenConnection();
        // Only the household's own recipes count: another household's recipe must not show up
        // in "in N recipes" nor make its unusual ingredient findable (ADR 0036).
        var visible = household is null ? null : RecipeHouseholds.Visibility(conn, household);
        using var cmd = conn.CreateCommand();
        // FlagsVersionExpression returns a fixed column name or literal: no user input.
#pragma warning disable CA2100
        cmd.CommandText = $"SELECT id, flags_json, ingredients_json, {FlagsVersionExpression(conn)} FROM recipes";
#pragma warning restore CA2100
        var recipes = new List<(IReadOnlyList<FlaggedIngredientDto>, IReadOnlyList<RecipeIngredientDto>, bool)>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var id = reader.GetString(0);
            if (excludeIds?.Contains(id) == true || visible?.Invoke(id) == false)
            {
                continue;
            }

            recipes.Add((
                DeserializeFlags(reader.IsDBNull(1) ? "[]" : reader.GetString(1)),
                reader.IsDBNull(2) ? [] : DeserializeIngredients(reader.GetString(2)),
                IsLegacy(reader, 3)));
        }

        return recipes;
    }
}
