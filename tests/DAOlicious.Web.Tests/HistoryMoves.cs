using DAOlicious.Web.History;
using DAOlicious.Web.Household;

namespace DAOlicious.Web.Tests;

/// <summary>Taking an entry of the history back, or putting it back, without a request.</summary>
internal static class HistoryMoves
{
    /// <summary>The part of an undo that needs no request.</summary>
    public static HistoryPlan Move(this HouseholdStores household, string id, DateTimeOffset now, bool undo = true)
    {
        var all = household.History.Recent(now);
        var plan = new HistoryPlanner(household.HistoryRows, all).Plan(all.Single(e => e.Id == id), now);
        foreach (var store in household.HistoryRows)
        {
            store.Store(plan.Rows.Where(r => r.Store == store.Name).ToDictionary(r => r.Key, r => r.After));
        }

        household.History.SetMove(id, new HistoryMove(now, undo, plan.Rows), now);
        return plan;
    }
}
