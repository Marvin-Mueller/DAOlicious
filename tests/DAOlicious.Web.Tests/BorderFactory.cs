using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Shopping;
using DAOlicious.Web.Shopping.Abroad;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>The app on a household of its own, with markets on both sides of a border.</summary>
internal sealed class BorderFactory(string dir, ShoppingListStore list, MarketStore markets, BorderTripStore trips, TimeProvider? clock = null) : WebApplicationFactory<Program>
{
    /// <summary>A day that does not depend on when the tests run.</summary>
    internal sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _ = builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["Daolicious:DbPath"] = Path.Combine(dir, "recipes.db") }));
        _ = builder.UseSetting("Daolicious:ProfilesPath", Path.Combine(dir, "profiles.json"));
        // The tests count days in UTC; the household must not be a day ahead of them late in the evening.
        _ = builder.UseSetting("Daolicious:TimeZone", "UTC");
        _ = builder.ConfigureServices(services =>
        {
            _ = services.RemoveAll<IRecipeQuery>().AddSingleton<IRecipeQuery>(new FakeRecipeQuery());
            _ = services.RemoveAll<ProfileStore>().AddSingleton(new ProfileStore(Path.Combine(dir, "profiles.json")));
            _ = services.RemoveAll<ShoppingListStore>().AddSingleton(list);
            _ = services.RemoveAll<ShoppingShareStore>().AddSingleton(new ShoppingShareStore(Path.Combine(dir, "shopping-share.json"), TimeProvider.System));
            _ = services.RemoveAll<MarketStore>().AddSingleton(markets);
            _ = services.RemoveAll<ShoppingPriceStore>().AddSingleton(new ShoppingPriceStore(Path.Combine(dir, "shopping-prices.json")));
            _ = services.RemoveAll<PlanSettingsStore>().AddSingleton(new PlanSettingsStore(new HouseholdFolder(dir)));
            _ = services.RemoveAll<BorderTripStore>().AddSingleton(trips);
            if (clock is not null)
            {
                _ = services.RemoveAll<TimeProvider>().AddSingleton(clock);
            }
        });
    }
}
