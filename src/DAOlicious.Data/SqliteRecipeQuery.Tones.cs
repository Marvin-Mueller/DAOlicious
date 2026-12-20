namespace DAOlicious.Data;

/// <summary>Photo colours for lists: one cheap read of the stored values.</summary>
public sealed partial class SqliteRecipeQuery
{
    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> ImageTones()
    {
        using var conn = OpenConnection();
        return RecipeImageTones.ReadAll(conn);
    }
}
