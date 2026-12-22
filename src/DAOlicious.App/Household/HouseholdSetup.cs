using DAOlicious.App.Core;
using DAOlicious.App.Demo;

namespace DAOlicious.App.Household;

/// <summary>Registers the household on the device and what the pages read from it.</summary>
public static class HouseholdSetup
{
    /// <summary>Adds the household; needs the sign-in.</summary>
    /// <param name="services">The app's services.</param>
    public static IServiceCollection AddHousehold(this IServiceCollection services) => services
        .AddSingleton(sp => new DeviceData(HouseholdFile.Path(), sp.GetRequiredService<AppApiClient>()))
        .AddSingleton(sp => sp.GetRequiredService<DeviceData>().Photos)
        .AddSingleton<HouseholdSync>()
        .AddSingleton(DemoRecipes.Samples)
        .AddSingleton<AppRecipes>();
}
