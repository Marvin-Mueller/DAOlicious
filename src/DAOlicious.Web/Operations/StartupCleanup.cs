using DAOlicious.Web.Guests;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Operations;

/// <summary>Removes what has expired before the app serves its first request.</summary>
public static class StartupCleanup
{
    /// <summary>
    /// Recipes deleted more than a week ago go for good (ADR 0013; also after every delete), and
    /// guests of every household whose meal is over with votes older than the plan (docs/features/guests.md; also whenever the
    /// week plan is shown) and host links whose day is over, with the lists their hosts checked (docs/features/host-guide.md).
    /// </summary>
    public static WebApplication CleanUpExpired(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        try
        {
            _ = app.Services.GetRequiredService<RecipeTrash>().Purge();
        }
        catch (Microsoft.Data.Sqlite.SqliteException)
        {
            // No DB yet or locked by an import: the next delete purges.
        }

        var today = app.Services.GetRequiredService<AudienceResolver>().Today();
        foreach (var household in app.Services.GetRequiredService<HouseholdRegistry>().Kept)
        {
            GuestHost.Sweep(household.GuestInvites, household.People, household.Votes, today);
            household.HostGuides.Sweep(today);
            household.Drafts.SweepHostLists();
        }

        return app;
    }
}
