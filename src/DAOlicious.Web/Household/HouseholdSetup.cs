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
    /// <param name="zone">The household's time zone (its "today", e.g. when a guest's meal is over).</param>
    public static IServiceCollection AddHouseholds(this IServiceCollection services, HouseholdFolder home, string profilesFileName, TimeZoneInfo? zone = null)
    {
        _ = services.AddHttpContextAccessor();
        _ = services.AddSingleton(sp => new HouseholdRegistry(
            new HouseholdStores(HouseholdRegistry.HomeId, home, sp.GetRequiredService<TimeProvider>(), profilesFileName, zone: zone)));

        PerRequest(services, h => h.Folder);
        PerRequest(services, h => h.People);
        PerRequest(services, h => h.Groups);
        PerRequest(services, h => h.ShoppingList);
        PerRequest(services, h => h.Aisles);
        PerRequest(services, h => h.Products);
        PerRequest(services, h => h.Pantry);
        PerRequest(services, h => h.Diary);
        PerRequest(services, h => h.MealPlan);
        PerRequest(services, h => h.Markets);
        PerRequest(services, h => h.MarketNotes);
        PerRequest(services, h => h.Prices);
        PerRequest(services, h => h.ReceiptAliases);
        PerRequest(services, h => h.WalkOrders);
        PerRequest(services, h => h.Share);
        PerRequest(services, h => h.Extras);
        PerRequest(services, h => h.GuestInvites);
        PerRequest(services, h => h.Menus);
        return services;
    }

    /// <summary>The request's household (household one outside a request).</summary>
    public static HouseholdStores CurrentHousehold(this IServiceProvider services) =>
        services.GetRequiredService<HouseholdRegistry>().For(services.GetRequiredService<IHttpContextAccessor>().HttpContext);

    /// <summary>The accounts of the request's household (<see cref="Accounts.AccountStore.OfHousehold"/>).</summary>
    public static IReadOnlyList<Accounts.Account> CurrentAccounts(this IServiceProvider services) =>
        services.GetRequiredService<Accounts.AccountStore>().OfHousehold(services.CurrentHousehold().Id);

    /// <summary>The request's recipe DB: the household's own, else the shared one.</summary>
    public static HouseholdRecipes CurrentRecipes(this IServiceProvider services) =>
        services.CurrentHousehold().Recipes ?? services.GetRequiredService<SharedRecipes>().Value;

    private static void PerRequest<T>(IServiceCollection services, Func<HouseholdStores, T> pick)
        where T : class =>
        services.AddTransient(sp => pick(sp.CurrentHousehold()));
}

/// <summary>The app's shared recipe DB (<c>recipes.db</c>), read by every household without one of its own.</summary>
/// <param name="Value">Query, commands, products and photos of the shared DB.</param>
public sealed record SharedRecipes(HouseholdRecipes Value);
