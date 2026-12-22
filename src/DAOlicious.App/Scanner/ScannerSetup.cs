using DAOlicious.App.Core;

namespace DAOlicious.App.Scanner;

/// <summary>Registers the product scanner.</summary>
public static class ScannerSetup
{
    /// <summary>Adds the camera and the lookup; needs the sign-in.</summary>
    /// <param name="services">The app's services.</param>
    public static IServiceCollection AddScanner(this IServiceCollection services) => services
        .AddSingleton<IProductCamera, ProductCamera>()
        .AddSingleton<ProductLookup>();
}
