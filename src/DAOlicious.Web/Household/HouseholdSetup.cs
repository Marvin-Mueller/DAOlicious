namespace DAOlicious.Web.Household;

/// <summary>
/// Registers the household registry and makes every household store resolve per request
/// (ADR 0036, decision 3). Pages, components and endpoints keep injecting the store types;
/// each resolution asks the registry for the request's household, so no store is a root
/// singleton any more. Transient, not scoped: the registry caches the instances, and code
/// without a request (start-up, background jobs, tests) gets household one.
/// </summary>
public static class HouseholdSetup
{
    /// <summary>Adds the registry for household one in <paramref name="home"/> and the per-request stores.</summary>
    /// <param name="services">The app's services.</param>
    /// <param name="home">Folder of household one (the existing data directory).</param>
    /// <param name="profilesFileName">File name of the people in that folder.</param>
    /// <param name="homeDrafts">Folder of household one's import drafts (next to the recipe DB); null = in its folder.</param>
    /// <param name="zone">The household's time zone (its "today", e.g. when a guest's meal is over).</param>
    public static IServiceCollection AddHouseholds(
        this IServiceCollection services, HouseholdFolder home, string profilesFileName, string? homeDrafts = null, TimeZoneInfo? zone = null)
    {
        _ = services.AddHttpContextAccessor();
        _ = services.AddSingleton(sp => SignUpLimits.From(sp.GetRequiredService<IConfiguration>()));
        _ = services.AddSingleton(sp => new HouseholdIndex(home.Directory, sp.GetRequiredService<TimeProvider>()));
        _ = services.AddSingleton<HouseholdDeletion>();
        _ = services.AddSingleton(sp =>
        {
            var clock = sp.GetRequiredService<TimeProvider>();
            var logger = sp.GetRequiredService<ILogger<HouseholdStores>>();
            // Further households use the same file names in households/<id>/.
            return new HouseholdRegistry(
                HouseholdSettling.Begin(new HouseholdStores(HouseholdRegistry.HomeId, home, clock, profilesFileName, draftsRoot: homeDrafts, zone: zone, logger: logger)),
                sp.GetRequiredService<HouseholdIndex>(),
                (entry, dir) => HouseholdSettling.Begin(new HouseholdStores(entry.Id, new HouseholdFolder(dir), clock, profilesFileName, zone: zone, logger: logger)));
        });

        // Sending a recipe to another household works across two households' stores.
        _ = services.AddSingleton<RecipeSharing>();
        PerRequest(services, h => h.Folder);
        PerRequest(services, h => h.People);
        PerRequest(services, h => h.PersonPhotos);
        PerRequest(services, h => h.Voices);
        PerRequest(services, h => h.Groups);
        PerRequest(services, h => h.ShoppingList);
        PerRequest(services, h => h.Aisles);
        PerRequest(services, h => h.Products);
        PerRequest(services, h => h.Bought);
        PerRequest(services, h => h.Learning);
        PerRequest(services, h => h.Checked);
        PerRequest(services, h => h.Pantry);
        PerRequest(services, h => h.Staples);
        PerRequest(services, h => h.Habits);
        PerRequest(services, h => h.Diary);
        PerRequest(services, h => h.MealPlan);
        PerRequest(services, h => h.Votes);
        PerRequest(services, h => h.PlanSettings);
        PerRequest(services, h => h.BorderTrip);
        PerRequest(services, h => h.ExportSlips);
        PerRequest(services, h => h.Areas);
        _ = services.AddTransient<UnusedAreas>();
        PerRequest(services, h => h.Occasions);
        PerRequest(services, h => h.SavedMenus);
        PerRequest(services, h => h.MenuDesigns);
        PerRequest(services, h => h.Cookbook);
        PerRequest(services, h => h.Markets);
        PerRequest(services, h => h.MarketNotes);
        PerRequest(services, h => h.Prices);
        PerRequest(services, h => h.ReceiptAliases);
        PerRequest(services, h => h.WalkOrders);
        PerRequest(services, h => h.Share);
        PerRequest(services, h => h.Extras);
        PerRequest(services, h => h.Drafts);
        PerRequest(services, h => h.GuestInvites);
        PerRequest(services, h => h.Menus);
        PerRequest(services, h => h.Restaurants);
        PerRequest(services, h => h.HostGuides);
        PerRequest(services, h => h.SubstituteExperience);
        PerRequest(services, h => h.SubstitutePicks);
        PerRequest(services, h => h.CookNow);
        PerRequest(services, h => h.Kitchen);
        PerRequest(services, h => h.Reminders);
        PerRequest(services, h => h.CookTogether);
        PerRequest(services, h => h.History);
        PerRequest(services, h => h.Cooked);
        return services;
    }

    /// <summary>The request's household (household one outside a request).</summary>
    public static HouseholdStores CurrentHousehold(this IServiceProvider services) =>
        services.GetRequiredService<HouseholdRegistry>().For(services.GetRequiredService<IHttpContextAccessor>().HttpContext);

    /// <summary>The accounts of the request's household (<see cref="Accounts.AccountStore.OfHousehold"/>).</summary>
    public static IReadOnlyList<Accounts.Account> CurrentAccounts(this IServiceProvider services) =>
        services.GetRequiredService<Accounts.AccountStore>().OfHousehold(services.CurrentHousehold().Id);

    /// <summary>People of the request's household whose diary is kept for them (<see cref="Accounts.AccountStore.KeptPeople"/>).</summary>
    public static IReadOnlySet<string> CurrentKeptPeople(this IServiceProvider services) =>
        services.GetRequiredService<Accounts.AccountStore>().KeptPeople(services.CurrentHousehold().Id);

    /// <summary>The request's recipe DB: the household's own, else the shared one.</summary>
    public static HouseholdRecipes CurrentRecipes(this IServiceProvider services) =>
        services.CurrentHousehold() is var household && household.Recipes is { } own
            ? own
            : services.GetRequiredService<SharedRecipes>().For(household.Id);

    private static void PerRequest<T>(IServiceCollection services, Func<HouseholdStores, T> pick)
        where T : class =>
        services.AddTransient(sp => pick(sp.CurrentHousehold()));
}

/// <summary>
/// The app's shared recipe DB (<c>recipes.db</c>), read by every household without one of its
/// own. Each household sees the recipes it is a member of (ADR 0036 decision 5); the readers
/// are built once per household and kept, so their row caches live as long as the app.
/// </summary>
/// <param name="dbPath">The shared recipe DB.</param>
/// <param name="photosPath">The folder of own recipe photos next to it.</param>
public sealed class SharedRecipes(string dbPath, string photosPath)
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, HouseholdRecipes> _byHousehold = new(StringComparer.Ordinal);

    /// <summary>Household one's view of the shared DB.</summary>
    public HouseholdRecipes Value => For(HouseholdRegistry.HomeId);

    /// <summary>The view of the shared DB for <paramref name="householdId"/>.</summary>
    public HouseholdRecipes For(string householdId) =>
        _byHousehold.GetOrAdd(householdId, id => HouseholdRecipes.At(dbPath, photosPath, id));

    /// <summary>
    /// Takes a deleted household out of the shared DB: its memberships go,
    /// rows only when no other household has them. Its reader is forgotten.
    /// </summary>
    /// <returns>One entry per recipe; rows deleted for good carry their image path.</returns>
    public IReadOnlyList<DAOlicious.Data.RecipeDeletion> DeleteHousehold(string householdId)
    {
        _ = _byHousehold.TryRemove(householdId, out _);
        return new DAOlicious.Data.SqliteRecipeCommands($"Data Source={dbPath}", householdId).DeleteAll();
    }
}
