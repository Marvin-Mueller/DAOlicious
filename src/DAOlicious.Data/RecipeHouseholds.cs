using Microsoft.Data.Sqlite;

namespace DAOlicious.Data;

/// <summary>
/// Which household has which recipe (<c>recipe_households</c>, ADR 0036 decision 5, wish 17b).
/// The recipe row is stored once; a household sees the rows it is a member of. A row without
/// any membership is household one's (<see cref="Home"/>), and so is every row of a file that
/// has no membership table yet (written before schema 6), so one household keeps working
/// exactly as before. Read side only: the ingest writes memberships, the runtime removes one
/// when a household purges a recipe (<see cref="SqliteRecipeCommands"/>).
/// </summary>
public static class RecipeHouseholds
{
    /// <summary>Household one, the existing data folder (<c>HOME_HOUSEHOLD</c> in <c>write_db.py</c>).</summary>
    public const string Home = "home";

    /// <summary>The membership table, null-safe for files from before schema 6.</summary>
    internal const string Table = "recipe_households";

    /// <summary>Whether the file has the membership table.</summary>
    internal static bool HasTable(SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'recipe_households'";
        return Convert.ToInt64(cmd.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture) > 0;
    }

    /// <summary>
    /// The test "may <paramref name="household"/> see this recipe id?", read once for a whole list.
    /// </summary>
    internal static Func<string, bool> Visibility(SqliteConnection conn, string household)
    {
        var isHome = household == Home;
        if (!HasTable(conn))
        {
            return _ => isHome;
        }

        HashSet<string> members = [with(StringComparer.Ordinal)];
        HashSet<string> claimed = [with(StringComparer.Ordinal)];
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT recipe_id, household_id FROM recipe_households";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var id = reader.GetString(0);
            _ = claimed.Add(id);
            if (reader.GetString(1) == household)
            {
                _ = members.Add(id);
            }
        }

        return id => members.Contains(id) || (isHome && !claimed.Contains(id));
    }

    /// <summary>Whether <paramref name="household"/> may see the one recipe <paramref name="recipeId"/>.</summary>
    internal static bool Sees(SqliteConnection conn, string household, string recipeId)
    {
        if (!HasTable(conn))
        {
            return household == Home;
        }

        var owners = Owners(conn, recipeId);
        return owners.Contains(household) || (household == Home && owners.Count == 0);
    }

    /// <summary>The households with a membership for <paramref name="recipeId"/>.</summary>
    internal static HashSet<string> Owners(SqliteConnection conn, string recipeId, SqliteTransaction? tx = null)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT household_id FROM recipe_households WHERE recipe_id = $id";
        _ = cmd.Parameters.AddWithValue("$id", recipeId);
        using var reader = cmd.ExecuteReader();
        HashSet<string> owners = [with(StringComparer.Ordinal)];
        while (reader.Read())
        {
            _ = owners.Add(reader.GetString(0));
        }

        return owners;
    }
}
