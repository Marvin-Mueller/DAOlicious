using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Journey;
using DAOlicious.Web.Operations;
using Microsoft.Extensions.FileProviders;

namespace DAOlicious.Web.Recipes;

/// <summary>Registers the recipe data every page reads and serves the downloaded recipe images.</summary>
public static class RecipeSetup
{
    /// <summary>Adds the recipe query, products, commands, photos, trash and the season month.</summary>
    /// <param name="services">The app's services.</param>
    /// <param name="dbPath">Absolute path of the shared recipe DB.</param>
    /// <param name="zone">The household's time zone, for the current season month.</param>
    /// <param name="configuration">The app's configuration (season month override).</param>
    public static IServiceCollection AddRecipes(
        this IServiceCollection services, string dbPath, TimeZoneInfo zone, IConfiguration configuration)
    {
        // The shared recipe DB of every household (ADR 0036 decision 5), with commands and own photos.
        // Products checked in the shop (ADR 0032) live in the same database, written only by the ingest.
        // A household with a DB of its own (the agent's demo household, ADR 0038) reads that one, so
        // each of these resolves per request like the household's stores.
        _ = services.AddSingleton(new SharedRecipes(
            dbPath, Path.Combine(Path.GetDirectoryName(dbPath)!, RecipePhotoStore.FolderName)));
        _ = services.AddTransient<RecipePhotoFiles>();
        // With the household's substitute experience and its picks per recipe: every reader picks the same substitute;
        // with its own version of a recipe as the text every reader shows. A dish of the culinary journey opens before it is taken.
        _ = services.AddTransient<IRecipeQuery>(sp => new RankedRecipeQuery(
            new OwnVersionRecipeQuery(new JourneyRecipeQuery(sp.CurrentRecipes().Query, sp.CurrentJourney()?.Query)), sp.CurrentHousehold().SubstituteExperience, sp.CurrentHousehold().SubstitutePicks));
        _ = services.AddTransient(sp => sp.CurrentRecipes().Products);
        _ = services.AddTransient(sp => sp.CurrentRecipes().StorageRules);
        _ = services.AddTransient(sp => sp.CurrentRecipes().Discoveries);
        _ = services.AddTransient<HouseholdTaste>();
        _ = services.AddTransient<NewFinds>();
        _ = services.AddTransient(sp => sp.CurrentRecipes().WebRecipes);
        _ = services.AddTransient<WebRecipeSearch>();
        _ = services.AddTransient<WishReader>();
        _ = services.AddTransient(sp => sp.CurrentRecipes().Commands);
        _ = services.AddTransient(sp => sp.CurrentRecipes().Photos);
        // The same instance answers "check ingredient"; a replaced recipe query (tests) brings none.
        _ = services.AddTransient<IIngredientCatalog>(sp =>
            sp.GetRequiredService<IRecipeQuery>() as IIngredientCatalog ?? NoIngredientCatalog.Instance);
        // What the household adds to recipes (favourites, notes, tags) is its RecipeExtrasStore,
        // outside recipes.db, so re-rating keeps it (ADR 0012).
        _ = services.AddTransient<RecipeTrash>();
        _ = services.AddScoped<History.HistoryUndo>();
        _ = services.AddScoped(sp => new HomemadeView(sp.GetRequiredService<IRecipeQuery>(), sp.GetRequiredService<RecipeExtrasStore>(),
            sp.GetRequiredService<Import.IImportJobScheduler>(), sp.CurrentHousehold().Id));
        _ = services.AddSingleton(sp => new SeasonMonth(sp.GetRequiredService<TimeProvider>(), zone, configuration));
        _ = services.AddSingleton<ISeasonMonth>(sp => sp.GetRequiredService<SeasonMonth>());
        return services;
    }

    /// <summary>
    /// Serves the images the ingest downloads into <c>recipe-images</c> next to the DB under the
    /// same request path; the runtime only reads them.
    /// </summary>
    public static IApplicationBuilder UseRecipeImages(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var imagesPath = app.ApplicationServices.GetRequiredService<OpsPaths>().ImagesPath;
        _ = Directory.CreateDirectory(imagesPath);
        return app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(imagesPath),
            RequestPath = "/recipe-images",
        });
    }

    /// <summary>Maps the recipe page's form posts: recipe commands, variants, filter counts and substitutes.</summary>
    public static IEndpointRouteBuilder MapRecipeArea(this IEndpointRouteBuilder app)
    {
        _ = app.MapRecipeEndpoints();
        _ = app.MapRecipeVariantEndpoints();
        _ = app.MapRecipeFilterCounts();
        _ = app.MapSubstituteWorked();
        _ = app.MapSubstitutePick();
        _ = app.MapNewFinds();
        _ = app.MapCookTogether();
        _ = app.MapCookNow();
        _ = app.MapCookFinish();
        return app;
    }
}
