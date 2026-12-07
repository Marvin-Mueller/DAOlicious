namespace DAOlicious.Data;

/// <summary>Ingredient check over the stored flags and ingredient lines (read-only).</summary>
public sealed partial class SqliteRecipeQuery : IIngredientCatalog
{
    /// <inheritdoc />
    public IngredientInfo? FindIngredient(string? query, ContentLanguage? language = null, IReadOnlySet<string>? excludeIds = null)
    {
        if ((query ?? "").Trim().Length < IngredientCatalog.MinQueryLength)
        {
            return null;
        }

        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        // FlagsVersionExpression returns a fixed column name or literal: no user input.
#pragma warning disable CA2100
        cmd.CommandText = $"SELECT id, flags_json, ingredients_json, {FlagsVersionExpression(conn)} FROM recipes";
#pragma warning restore CA2100
        var recipes = new List<(IReadOnlyList<FlaggedIngredientDto>, IReadOnlyList<RecipeIngredientDto>, bool)>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            if (excludeIds?.Contains(reader.GetString(0)) == true)
            {
                continue;
            }

            recipes.Add((
                DeserializeFlags(reader.IsDBNull(1) ? "[]" : reader.GetString(1)),
                reader.IsDBNull(2) ? [] : DeserializeIngredients(reader.GetString(2)),
                IsLegacy(reader, 3)));
        }

        return IngredientCatalog.Find(IngredientCatalog.Build(recipes), query, language);
    }
}
