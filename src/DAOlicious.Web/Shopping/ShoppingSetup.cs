using Microsoft.Extensions.FileProviders;

namespace DAOlicious.Web.Shopping;

/// <summary>Registers the shopping list's helpers and maps its endpoints (list, prices, pantry, markets).</summary>
public static class ShoppingSetup
{
    /// <summary>Adds the department guess for own entries, the prices with their currencies, the throttled market loader and the look for trips that are over.</summary>
    public static IServiceCollection AddShopping(this IServiceCollection services, IConfiguration configuration, string dataDir, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        _ = services.AddSingleton(_ => new MarketLogos(configuration[MarketLogos.PathKey]));
        _ = services.AddScoped<OwnEntryDepartment>();
        _ = services.AddScoped<ShoppingListIcons>();
        _ = services.AddScoped<Import.StockList>();
        _ = services.AddScoped<Abroad.BorderView>();
        _ = services.AddTransient<Abroad.Departure>(); // the reminders ask for one household after the other in one request
        _ = services.AddScoped<Abroad.StockUpView>();
        _ = services.AddScoped<KindPricesView>();
        _ = services.AddScoped<Currencies.PriceBook>();
        _ = services.AddSingleton(new Currencies.ExchangeRates(Path.Combine(dataDir, Currencies.ExchangeRates.FileName)));
        _ = services.AddHttpClient(Currencies.ExchangeRateJob.ClientName, c =>
        {
            c.Timeout = TimeSpan.FromSeconds(10);
            c.MaxResponseContentBufferSize = 256 * 1024;
        });
        _ = services.AddHostedService<Currencies.ExchangeRateJob>();
        _ = services.AddSingleton<PythonMarketLoader>();
        _ = services.AddSingleton<IMarketLoader>(sp => new ThrottledMarketLoader(
            sp.GetRequiredService<PythonMarketLoader>(), sp.GetRequiredService<TimeProvider>()));
        _ = services.AddHostedService(sp => ActivatorUtilities.CreateInstance<TripWatch>(sp, zone));
        return services;
    }

    /// <summary>Serves the chains' logos, when this installation has any (docs/features/market-logos.md).</summary>
    public static IApplicationBuilder UseMarketLogos(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app.ApplicationServices.GetRequiredService<MarketLogos>().Folder is not { } folder
            ? app
            : app.UseStaticFiles(new StaticFileOptions
            {
                FileProvider = new PhysicalFileProvider(folder),
                RequestPath = MarketLogos.WebPath,
                OnPrepareResponse = static file => file.Context.Response.Headers.CacheControl = "private, max-age=31536000, immutable",
            });
    }

    /// <summary>Maps the shopping list, its prices, sharing, the pantry, products and markets.</summary>
    public static IEndpointRouteBuilder MapShoppingArea(this IEndpointRouteBuilder app)
    {
        _ = app.MapShoppingEndpoints();
        _ = app.MapShoppingPriceEndpoints();
        _ = Currencies.CurrencyEndpoints.MapCurrencyEndpoints(app);
        _ = app.MapPantryEndpoints();
        _ = app.MapProductEndpoints();
        _ = app.MapShoppingShareEndpoints();
        _ = app.MapMarketEndpoints();
        _ = app.MapShoppingScan();
        return app;
    }
}
