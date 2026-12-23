namespace DAOlicious.Data;

/// <summary>Ingredient check over the stored flags and ingredient lines (read-only).</summary>
public sealed partial class SqliteRecipeQuery : IIngredientCatalog
{
    /// <inheritdoc />
    public IngredientInfo? FindIngredient(string? query, ContentLanguage? language = null, IReadOnlySet<string>? excludeIds = null) =>
        (query ?? "").Trim().Length < IngredientCatalog.MinQueryLength
            ? null
            : IngredientCatalog.Find(Ingredients(excludeIds), query, language);

    /// <inheritdoc />
    public IReadOnlyList<IngredientInfo> Ingredients(IReadOnlySet<string>? excludeIds = null)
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

        return IngredientCatalog.Build(recipes);
    }
}
