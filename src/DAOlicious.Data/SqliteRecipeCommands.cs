using Microsoft.Data.Sqlite;

namespace DAOlicious.Data;

/// <summary>
/// Deletes and shares recipes in SQLite (ADR 0013, wish 17e). The schema stays owned by the ingest (write_db.py).
/// With a <paramref name="household"/>, a purge removes that household's membership and the
/// row only when no other household still has the recipe (ADR 0036, decision 5).
/// </summary>
/// <param name="connectionString">The recipe DB.</param>
/// <param name="household">The household that purges, or null to delete rows outright (a household's own DB).</param>
public sealed class SqliteRecipeCommands(string connectionString, string? household = null) : IRecipeCommands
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
        if (household is null || !RecipeHouseholds.HasTable(conn))
        {
            return household is null or RecipeHouseholds.Home ? DeleteRow(conn, id, null) : null;
        }

        // One transaction: no import can add a membership between the check and the delete.
        using var tx = conn.BeginTransaction(System.Data.IsolationLevel.Serializable);
        var owners = RecipeHouseholds.Owners(conn, id, tx);
        var sees = owners.Contains(household) || (household == RecipeHouseholds.Home && owners.Count == 0);
        if (!sees)
        {
            return null;
        }

        _ = owners.Remove(household);
        var deletion = owners.Count == 0 ? DeleteRow(conn, id, tx) : KeepRow(conn, id, tx);
        using (var leave = conn.CreateCommand())
        {
            leave.Transaction = tx;
            leave.CommandText = "DELETE FROM recipe_households WHERE recipe_id = $id AND household_id = $household";
            _ = leave.Parameters.AddWithValue("$id", id);
            _ = leave.Parameters.AddWithValue("$household", household);
            _ = leave.ExecuteNonQuery();
        }

        _ = DropOwnVersion(conn, tx, id, household);
        tx.Commit();
        return deletion;
    }

    /// <summary>
    /// Every recipe of a household that is being deleted (wish 17f stage 2): its memberships
    /// go, and each row only when no other household still has it.
    /// </summary>
    /// <returns>One entry per recipe; only rows deleted for good carry their image path.</returns>
    /// <exception cref="InvalidOperationException">Without a household, or for household one.</exception>
    public IReadOnlyList<RecipeDeletion> DeleteAll()
    {
        if (household is null or RecipeHouseholds.Home)
        {
            throw new InvalidOperationException("Only a further household's recipes can be deleted all at once.");
        }

        // A membership that a send or an import commits while this runs is caught by the next
        // pass; a few passes end it, as the household's accounts are gone already.
        List<RecipeDeletion> deleted = [];
        for (var pass = 0; pass < MaxPurgePasses; pass++)
        {
            var ids = MembershipsOf(household);
            if (ids.Count == 0)
            {
                break;
            }

            deleted.AddRange(ids.Select(Delete).OfType<RecipeDeletion>());
        }

        DeleteLabelsOf(household);
        return deleted;
    }

    /// <summary>The household's own label photos of products (<c>product_labels</c>, schema 13) go with it.</summary>
    private void DeleteLabelsOf(string householdId)
    {
        using var conn = new SqliteConnection(connectionString);
        conn.Open();
        using var exists = conn.CreateCommand();
        exists.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'product_labels'";
        if (exists.ExecuteScalar() is null)
        {
            return;
        }

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM product_labels WHERE household_id = $household";
        _ = cmd.Parameters.AddWithValue("$household", householdId);
        _ = cmd.ExecuteNonQuery();
    }

    /// <inheritdoc />
    public bool DeleteOwnVersion(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        using var conn = new SqliteConnection(connectionString);
        conn.Open();
        using var tx = conn.BeginTransaction();
        var removed = DropOwnVersion(conn, tx, id, household ?? RecipeHouseholds.Home);
        tx.Commit();
        return removed > 0;
    }

    /// <summary>
    /// A household that lets go of a recipe takes its own version along (wish 43b,
    /// docs/features/our-version.md): the rows with <c>base = own:&lt;household&gt;</c>.
    /// </summary>
    private static int DropOwnVersion(SqliteConnection conn, SqliteTransaction tx, string id, string household)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'recipe_variants'";
        if (Convert.ToInt64(cmd.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture) == 0)
        {
            return 0;
        }

        cmd.CommandText = "DELETE FROM recipe_variants WHERE recipe_id = $id AND base = $base";
        _ = cmd.Parameters.AddWithValue("$id", id);
        _ = cmd.Parameters.AddWithValue("$base", StoredVariant.OwnBase(household));
        return cmd.ExecuteNonQuery();
    }

    /// <summary>How often <see cref="DeleteAll"/> looks again for memberships added meanwhile.</summary>
    private const int MaxPurgePasses = 5;

    private List<string> MembershipsOf(string householdId)
    {
        List<string> ids = [];
        using var conn = new SqliteConnection(connectionString);
        conn.Open();
        if (!RecipeHouseholds.HasTable(conn))
        {
            return ids;
        }

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT recipe_id FROM recipe_households WHERE household_id = $household";
        _ = cmd.Parameters.AddWithValue("$household", householdId);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            ids.Add(reader.GetString(0));
        }

        return ids;
    }

    /// <inheritdoc />
    /// <remarks>
    /// A row nobody claimed yet is household one's: it gets household one's membership first,
    /// so sharing never hides it from household one (same rule as <c>write_db.py</c>).
    /// </remarks>
    public bool Share(string id, string toHousehold, DateTimeOffset at)
    {
        if (household is null || string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(toHousehold) || toHousehold == household)
        {
            return false;
        }

        using var conn = new SqliteConnection(connectionString);
        conn.Open();
        if (!RecipeHouseholds.HasTable(conn))
        {
            return false;
        }

        using var tx = conn.BeginTransaction(System.Data.IsolationLevel.Serializable);
        var owners = RecipeHouseholds.Owners(conn, id, tx);
        var sees = owners.Contains(household) || (household == RecipeHouseholds.Home && owners.Count == 0);
        if (!sees || KeepRow(conn, id, tx) is null)
        {
            return false;
        }

        var stamp = at.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'+00:00'", System.Globalization.CultureInfo.InvariantCulture);
        if (owners.Count == 0)
        {
            Join(conn, tx, id, RecipeHouseholds.Home, stamp);
        }

        Join(conn, tx, id, toHousehold, stamp);
        tx.Commit();
        return true;
    }

    private static void Join(SqliteConnection conn, SqliteTransaction tx, string id, string householdId, string stamp)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT OR IGNORE INTO recipe_households (recipe_id, household_id, added_at) VALUES ($id, $household, $at)";
        _ = cmd.Parameters.AddWithValue("$id", id);
        _ = cmd.Parameters.AddWithValue("$household", householdId);
        _ = cmd.Parameters.AddWithValue("$at", stamp);
        _ = cmd.ExecuteNonQuery();
    }

    /// <summary>Deletes the row; returns what it was, or null if the id was not found.</summary>
    private static RecipeDeletion? DeleteRow(SqliteConnection conn, string id, SqliteTransaction? tx)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        // One statement: no window in which another writer could change the row in between.
        cmd.CommandText = "DELETE FROM recipes WHERE id = $id RETURNING id, title, image_path";
        _ = cmd.Parameters.AddWithValue("$id", id);

        using var reader = cmd.ExecuteReader();

        return reader.Read()
            ? new RecipeDeletion(reader.GetString(0), reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2))
            : null;
    }

    /// <summary>Another household still has the recipe: the row and its image stay.</summary>
    private static RecipeDeletion? KeepRow(SqliteConnection conn, string id, SqliteTransaction tx)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT id, title FROM recipes WHERE id = $id";
        _ = cmd.Parameters.AddWithValue("$id", id);
        using var reader = cmd.ExecuteReader();

        return reader.Read() ? new RecipeDeletion(reader.GetString(0), reader.GetString(1), ImagePath: null) : null;
    }
}
