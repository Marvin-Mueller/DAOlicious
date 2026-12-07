namespace DAOlicious.Data;

/// <summary>Ingredient check over the stored flags and ingredient lines (read-only).</summary>
public sealed partial class SqliteRecipeQuery : IIngredientCatalog
{
    /// <inheritdoc />
    public IngredientInfo? FindIngredient(string? query, ContentLanguage? language = null)
    {
        if ((query ?? "").Trim().Length < IngredientCatalog.MinQueryLength)
        {
            return null;
        }

        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT flags_json, ingredients_json FROM recipes";
        var recipes = new List<(IReadOnlyList<FlaggedIngredientDto>, IReadOnlyList<RecipeIngredientDto>)>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            recipes.Add((
                DeserializeFlags(reader.IsDBNull(0) ? "[]" : reader.GetString(0)),
                reader.IsDBNull(1) ? [] : DeserializeIngredients(reader.GetString(1))));
        }

        return IngredientCatalog.Find(IngredientCatalog.Build(recipes), query, language);
    }
}
