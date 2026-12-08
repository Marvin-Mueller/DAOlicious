using DAOlicious.Data;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Import;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Shopping;
using Microsoft.Extensions.Options;

namespace DAOlicious.Web.Household;

/// <summary>Where one household's data lives (ADR 0036): its folder, recipe DB and own photos.</summary>
/// <param name="Id">Household id (<c>home</c> for the existing data, ADR 0036 decision 2).</param>
/// <param name="Folder">The household folder with its gate (ADR 0027).</param>
/// <param name="ProfilesPath">Path of <c>profiles.json</c> (configurable for <c>home</c>).</param>
/// <param name="DbPath">The recipe DB this household reads.</param>
/// <param name="PhotosPath">Folder of the household's own recipe photos.</param>
public sealed record HouseholdSetup(string Id, HouseholdFolder Folder, string ProfilesPath, string DbPath, string PhotosPath);

/// <summary>
/// The stores of one household, built in a service provider of its own (ADR 0036 decision 3).
/// The root container forwards each type in <see cref="Types"/> as a scoped service to the
/// request's household (<see cref="CurrentHousehold"/>), so pages and endpoints keep injecting
/// <c>ProfileStore</c> and friends and get the right household's instance.
/// </summary>
public static class HouseholdServices
{
    /// <summary>
    /// Every store that belongs to a household and must never be a root singleton. Services
    /// built only from these (verdict audience, trash, ingredient check) are scoped in the root
    /// container instead (<see cref="HouseholdRegistration"/>), so they always see the same
    /// stores as the request.
    /// </summary>
    public static readonly IReadOnlyList<Type> Types =
    [
        typeof(HouseholdFolder),
        typeof(Accounts.AccountStore),
        typeof(IRecipeQuery),
        typeof(IRecipeCommands),
        typeof(ProfileStore),
        typeof(GroupStore),
        typeof(ShoppingListStore),
        typeof(ShoppingAisleMemory),
        typeof(ShoppingProductStore),
        typeof(DiaryStore),
        typeof(MealPlanStore),
        typeof(MarketStore),
        typeof(MarketNoteStore),
        typeof(ShoppingPriceStore),
        typeof(MarketWalkOrderStore),
        typeof(Shopping.Receipts.ReceiptAliasStore),
        typeof(PythonMarketLoader),
        typeof(IMarketLoader),
        typeof(ShoppingShareStore),
        typeof(RecipePhotoStore),
        typeof(RecipeExtrasStore),
    ];

    /// <summary>Builds the household's own provider; shared services come from <paramref name="root"/>.</summary>
    public static ServiceProvider Build(HouseholdSetup setup, IServiceProvider root)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(root);
        var household = setup.Folder;
        var services = new ServiceCollection();

        // Shared, household-free services of the app.
        _ = services.AddSingleton(_ => root.GetRequiredService<TimeProvider>());
        _ = services.AddSingleton(_ => root.GetRequiredService<ILoggerFactory>());
        _ = services.AddSingleton(typeof(ILogger<>), typeof(Logger<>));
        _ = services.AddSingleton(_ => root.GetRequiredService<IOptions<RecipeImportOptions>>());

        _ = services.AddSingleton(household);
        // Accounts of this household; the agent key and sign-in live in home's (ADR 0038).
        _ = services.AddSingleton(sp => new Accounts.AccountStore(
            household.PathOf(Accounts.AccountStore.FileName), sp.GetRequiredService<TimeProvider>(), household.Gate));
        _ = services.AddSingleton<IRecipeQuery>(_ => new SqliteRecipeQuery($"Data Source={setup.DbPath}"));
        _ = services.AddSingleton<IRecipeCommands>(_ => new SqliteRecipeCommands($"Data Source={setup.DbPath}"));

        _ = services.AddSingleton(_ => new ProfileStore(setup.ProfilesPath, household.Gate));
        _ = services.AddSingleton(_ => new GroupStore(household.PathOf("groups.json"), household.Gate));

        _ = services.AddSingleton(_ => new ShoppingListStore(household.PathOf(ShoppingListStore.FileName), household.Gate));
        _ = services.AddSingleton<ShoppingAisleMemory>();
        _ = services.AddSingleton<ShoppingProductStore>();
        _ = services.AddSingleton(_ => new DiaryStore(household.PathOf(DiaryStore.FileName), household.Gate));
        _ = services.AddSingleton<MealPlanStore>();
        _ = services.AddSingleton(_ => new MarketStore(
            household.PathOf(MarketStore.FileName), household.PathOf(MarketStore.FavouritesFileName), household.Gate));
        _ = services.AddSingleton(_ => new MarketNoteStore(household.PathOf(MarketNoteStore.FileName), household.Gate));
        _ = services.AddSingleton(_ => new ShoppingPriceStore(household.PathOf(ShoppingPriceStore.FileName), household.Gate));
        _ = services.AddSingleton(_ => new Shopping.Receipts.ReceiptAliasStore(
            household.PathOf(Shopping.Receipts.ReceiptAliasStore.FileName), household.Gate));
        _ = services.AddSingleton(_ => new MarketWalkOrderStore(household.PathOf(MarketWalkOrderStore.FileName), household.Gate));
        _ = services.AddSingleton<PythonMarketLoader>();
        _ = services.AddSingleton<IMarketLoader>(sp => new ThrottledMarketLoader(
            sp.GetRequiredService<PythonMarketLoader>(), sp.GetRequiredService<TimeProvider>()));
        _ = services.AddSingleton(sp => new ShoppingShareStore(
            household.PathOf(ShoppingShareStore.FileName), sp.GetRequiredService<TimeProvider>(), household.Gate));

        _ = services.AddSingleton(_ => new RecipePhotoStore(setup.PhotosPath));
        _ = services.AddSingleton(_ => new RecipeExtrasStore(household.PathOf(RecipeExtrasStore.FileName), household.Gate));

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }
}
