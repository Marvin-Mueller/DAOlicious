using DAOlicious.App.Core;

namespace DAOlicious.App.Household;

/// <summary>Registers the household on the device and what the pages read from it.</summary>
public static class HouseholdSetup
{
    /// <summary>Adds the household; needs the sign-in.</summary>
    /// <param name="services">The app's services.</param>
    public static IServiceCollection AddHousehold(this IServiceCollection services) => services
        .AddSingleton(sp => new DeviceData(
            Path.Combine(FileSystem.Current.AppDataDirectory, "household.db"), sp.GetRequiredService<AppApiClient>()))
        .AddSingleton<HouseholdKeeper>()
        .AddSingleton<AppRecipes>();
}
