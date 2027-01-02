using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles.Words;

namespace DAOlicious.Web.Profiles;

/// <summary>Registers the people of a household and whom "Today for" rates for.</summary>
public static class ProfileSetup
{
    /// <summary>
    /// Adds the household stores (people with their intolerance settings, groups and the rest,
    /// ADR 0036) and the audience resolver; verdicts are evaluated per person at runtime.
    /// </summary>
    /// <param name="services">The app's services.</param>
    /// <param name="data">Where the recipe DB and household one's files live.</param>
    /// <param name="zone">The household's time zone: today's choice resets at night in it.</param>
    public static IServiceCollection AddPeople(this IServiceCollection services, DataLocations data, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(data);
        _ = services.AddSingleton(TimeProvider.System);
        // Drafts from photos, PDFs, text and posts (ADR 0011): household one's in folders next to the
        // DB, read by the Python ingest; further households keep theirs in their folder.
        _ = services.AddHouseholds(
            data.Home,
            Path.GetFileName(data.ProfilesPath),
            Path.Combine(data.DataDir, HouseholdStores.DraftsFolderName),
            zone);
        _ = services.AddTransient(sp => new AudienceResolver(
            sp.GetRequiredService<ProfileStore>(),
            sp.GetRequiredService<GroupStore>(),
            sp.GetRequiredService<TimeProvider>(),
            zone)
        {
            Waiting = (day, meal) => Planning.Evening.Waiting(
                sp.GetRequiredService<Planning.OccasionStore>().Find(day, meal), sp.GetRequiredService<Guests.GuestInviteStore>().For(day, meal)),
        });
        return services;
    }

    /// <summary>Maps the "Today for" choice, people and groups, and the first setup (plain form posts).</summary>
    public static IEndpointRouteBuilder MapPeopleArea(this IEndpointRouteBuilder app)
    {
        _ = app.MapProfileEndpoints();
        _ = app.MapPersonPhotoEndpoints();
        _ = app.MapPersonWordsEndpoints();
        _ = app.MapFirstSetupEndpoints();
        return app;
    }
}
