using DAOlicious.Data;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Security;

namespace DAOlicious.Web.Household;

/// <summary>One household: its setup and the provider that holds its stores (ADR 0036).</summary>
public sealed class HouseholdHandle(HouseholdSetup setup, ServiceProvider services) : IDisposable
{
    /// <summary>Id of the household.</summary>
    public string Id => setup.Id;

    /// <summary>Where its data lives.</summary>
    public HouseholdSetup Setup => setup;

    /// <summary>One of the household's services (a type of <see cref="HouseholdServices.Types"/>).</summary>
    public T Get<T>()
        where T : notnull => services.GetRequiredService<T>();

    /// <summary>The same, by type.</summary>
    public object Get(Type type) => services.GetRequiredService(type);

    /// <inheritdoc/>
    public void Dispose() => services.Dispose();
}

/// <summary>
/// All households of the instance (ADR 0036): <c>home</c> (the existing data) and, when set
/// up, the agent's demo household (ADR 0038 stage 2). Stores live once per household, so
/// their caches and the household gate survive between requests.
/// </summary>
public sealed class HouseholdRegistry : IDisposable
{
    /// <summary>Id of the existing household.</summary>
    public const string HomeId = "home";

    /// <summary>Id of the agent's demo household.</summary>
    public const string DemoId = "agent-demo";

    private readonly IServiceProvider _root;
    private HouseholdHandle? _demo;

    /// <summary>Creates the registry with household one.</summary>
    public HouseholdRegistry(HouseholdSetup home, IServiceProvider root)
    {
        ArgumentNullException.ThrowIfNull(home);
        _root = root;
        Home = new HouseholdHandle(home, HouseholdServices.Build(home, root));
    }

    /// <summary>The existing household (everyone with a passkey).</summary>
    public HouseholdHandle Home { get; }

    /// <summary>The agent's demo household once it is ready, else null.</summary>
    public HouseholdHandle? Demo => Volatile.Read(ref _demo);

    /// <summary>Takes a prepared demo household into use (replaces an earlier one).</summary>
    public void UseDemo(HouseholdSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);
        var old = Interlocked.Exchange(ref _demo, new HouseholdHandle(setup, HouseholdServices.Build(setup, _root)));
        old?.Dispose();
    }

    /// <summary>
    /// The household of a request: the demo household for the agent (ADR 0038), otherwise
    /// <c>home</c>. The agent never falls back to <c>home</c>.
    /// </summary>
    public HouseholdHandle For(HttpContext? context)
    {
        return context is null || !AgentAccessMiddleware.IsAgent(context)
            ? Home
            : Demo ?? throw new InvalidOperationException("The agent has no demo household.");
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Home.Dispose();
        _demo?.Dispose();
    }
}

/// <summary>The household of the current request (scoped).</summary>
public sealed class CurrentHousehold(IHttpContextAccessor accessor, HouseholdRegistry registry)
{
    /// <summary>The household this request works on.</summary>
    public HouseholdHandle Value { get; } = registry.For(accessor.HttpContext);
}

/// <summary>Registers the households and forwards their stores to the request's household.</summary>
public static class HouseholdRegistration
{
    /// <summary>Adds the registry, <see cref="CurrentHousehold"/> and a scoped forward per household type.</summary>
    public static IServiceCollection AddHouseholds(this IServiceCollection services, HouseholdSetup home, TimeZoneInfo zone)
    {
        _ = services.AddHttpContextAccessor();
        _ = services.AddSingleton(sp => new HouseholdRegistry(home, sp));
        _ = services.AddScoped<CurrentHousehold>();
        foreach (var type in HouseholdServices.Types)
        {
            _ = services.AddScoped(type, sp => sp.GetRequiredService<CurrentHousehold>().Value.Get(type));
        }

        // Built from the request's stores, so they never mix two households.
        _ = services.AddScoped<IIngredientCatalog>(sp =>
            sp.GetRequiredService<IRecipeQuery>() as IIngredientCatalog ?? NoIngredientCatalog.Instance);
        _ = services.AddScoped(sp => new AudienceResolver(
            sp.GetRequiredService<ProfileStore>(), sp.GetRequiredService<GroupStore>(), sp.GetRequiredService<TimeProvider>(), zone));
        _ = services.AddScoped<RecipeTrash>();

        return services;
    }
}
