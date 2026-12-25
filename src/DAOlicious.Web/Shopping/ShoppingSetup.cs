using DAOlicious.Web.Household;
using Microsoft.Extensions.FileProviders;

namespace DAOlicious.Web.Shopping;

/// <summary>Registers the shopping list's helpers and maps its endpoints (list, prices, pantry, markets).</summary>
public static class ShoppingSetup
{
    /// <summary>Adds the department guess for own entries and the throttled market loader.</summary>
    public static IServiceCollection AddShopping(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        _ = services.AddSingleton(sp => new MarketLogos(configuration[MarketLogos.PathKey], sp.GetRequiredService<HouseholdRegistry>()));
        _ = services.AddScoped<OwnEntryDepartment>();
        _ = services.AddSingleton<PythonMarketLoader>();
        _ = services.AddSingleton<IMarketLoader>(sp => new ThrottledMarketLoader(
            sp.GetRequiredService<PythonMarketLoader>(), sp.GetRequiredService<TimeProvider>()));
        return services;
    }

    /// <summary>Serves the chains' logos, when this installation has any (docs/features/market-logos.md).</summary>
    public static IApplicationBuilder UseMarketLogos(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var logos = app.ApplicationServices.GetRequiredService<MarketLogos>();
        if (logos.Folder is not { } folder)
        {
            return app;
        }

        var files = new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(folder),
            RequestPath = MarketLogos.WebPath,
            OnPrepareResponse = static file => file.Context.Response.Headers.CacheControl = "private, max-age=31536000, immutable",
        };
        return app.UseWhen(
            context => context.Request.Path.StartsWithSegments(MarketLogos.WebPath, StringComparison.Ordinal) && logos.MayShow,
            branch => branch.UseStaticFiles(files));
    }

    /// <summary>Maps the shopping list, its prices, sharing, the pantry, products and markets.</summary>
    public static IEndpointRouteBuilder MapShoppingArea(this IEndpointRouteBuilder app)
    {
        _ = app.MapShoppingEndpoints();
        _ = app.MapShoppingPriceEndpoints();
        _ = app.MapPantryEndpoints();
        _ = app.MapProductEndpoints();
        _ = app.MapShoppingShareEndpoints();
        _ = app.MapMarketEndpoints();
        return app;
    }
}
