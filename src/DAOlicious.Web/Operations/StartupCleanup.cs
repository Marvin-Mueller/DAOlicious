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
    /// guests whose meal is over (docs/features/guests.md; also whenever the week plan is shown).
    /// Host links whose day is over go too (docs/features/host-guide.md).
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

        var households = app.Services.GetRequiredService<HouseholdRegistry>();
        var today = app.Services.GetRequiredService<AudienceResolver>().Today();
        GuestHost.Sweep(households.Home.GuestInvites, households.Home.People, today);
        foreach (var household in households.Kept)
        {
            household.HostGuides.Sweep(today);
        }

        return app;
    }
}
