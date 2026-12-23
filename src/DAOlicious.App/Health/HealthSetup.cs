using DAOlicious.App.Core;

namespace DAOlicious.App.Health;

/// <summary>Registers the phone's health app.</summary>
public static class HealthSetup
{
    /// <summary>Adds the health app; needs the household.</summary>
    /// <param name="services">The app's services.</param>
    public static IServiceCollection AddHealth(this IServiceCollection services) => services
        .AddSingleton<IHealthStore, HealthStore>()
        .AddSingleton<HealthLog>();
}
