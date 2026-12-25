namespace DAOlicious.Web.Shopping;

/// <summary>Registers the shopping list's helpers and maps its endpoints (list, prices, pantry, markets).</summary>
public static class ShoppingSetup
{
    /// <summary>Adds the department guess for own entries, the throttled market loader and the look for trips that are over.</summary>
    public static IServiceCollection AddShopping(this IServiceCollection services, TimeZoneInfo zone)
    {
        _ = services.AddScoped<OwnEntryDepartment>();
        _ = services.AddSingleton<PythonMarketLoader>();
        _ = services.AddSingleton<IMarketLoader>(sp => new ThrottledMarketLoader(
            sp.GetRequiredService<PythonMarketLoader>(), sp.GetRequiredService<TimeProvider>()));
        _ = services.AddHostedService(sp => ActivatorUtilities.CreateInstance<TripWatch>(sp, zone));
        return services;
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
