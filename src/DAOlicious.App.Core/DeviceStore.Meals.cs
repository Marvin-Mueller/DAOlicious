using DAOlicious.Web.Api;
using Microsoft.Data.Sqlite;

namespace DAOlicious.App.Core;

/// <summary>Planned meals: their ids here and on the server, and taking one off the plan.</summary>
internal sealed partial class DeviceStore
{
    /// <summary>The server's id of a meal planned here; the id itself while there is none.</summary>
    public string ServerMealId(string mealId)
    {
        using var db = Open();
        return MealIds(db).GetValueOrDefault(mealId, mealId);
    }

    /// <summary>Takes a planned meal off the plan (<see cref="MealUndo"/>).</summary>
    public void RemoveMeal(string mealId)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        var id = MealIds(db).GetValueOrDefault(mealId, mealId);
        var undo = MealUndo.Of(id, Read<AppWeekPlanResponse>(db, Plan)?.Meals ?? [], Waiting(db, OutboxLane.Plan));
        foreach (var entry in undo.Dropped)
        {
            Delete(db, entry.Seq);
        }

        if (undo.Removal is { } removal)
        {
            Add(db, removal);
        }

        transaction.Commit();
    }

    /// <summary>The server's ids of the meals planned on this device.</summary>
    private static Dictionary<string, string> MealIds(SqliteConnection db) =>
        Rows(db, "SELECT local, id FROM meal_id", r => (Local: r.GetString(0), Id: r.GetString(1))).ToDictionary(m => m.Local, m => m.Id, StringComparer.Ordinal);
}
