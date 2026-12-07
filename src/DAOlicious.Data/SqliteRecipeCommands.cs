using Microsoft.Data.Sqlite;

namespace DAOlicious.Data;

/// <summary>Deletes recipes from SQLite (ADR 0013). The schema stays owned by the ingest (write_db.py).</summary>
public sealed class SqliteRecipeCommands(string connectionString) : IRecipeCommands
{
    /// <inheritdoc />
    public RecipeDeletion? Delete(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        using var conn = new SqliteConnection(connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        // One statement: no window in which another writer could change the row in between.
        cmd.CommandText = "DELETE FROM recipes WHERE id = $id RETURNING id, title, image_path";
        _ = cmd.Parameters.AddWithValue("$id", id);

        using var reader = cmd.ExecuteReader();
        return reader.Read()
            ? new RecipeDeletion(reader.GetString(0), reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2))
            : null;
    }
}
