using System.Net;
using DAOlicious.App.Core;

namespace DAOlicious.App.Accounts;

/// <summary>Registers the sign-in: the app API client, the device's safe and the system's passkey dialog.</summary>
public static class SignInSetup
{
    /// <summary>The web app: its passkeys sign in here, and pages the app does not render open there (ADR 0037, point 2).</summary>
    public static readonly Uri Server = new("https://daolicious.fly.dev/");

    /// <summary>Adds the sign-in.</summary>
    /// <param name="services">The app's services.</param>
    public static IServiceCollection AddSignIn(this IServiceCollection services) => services
        .AddSingleton(_ => new AppApiClient(new HttpClient(Handler()) { BaseAddress = Server }))
        .AddSingleton<ISecretStore, DeviceSafe>()
        .AddSingleton<IPasskeyDialog, PasskeyDialog>()
        .AddSingleton(sp => new AppSession(
            sp.GetRequiredService<AppApiClient>(),
            sp.GetRequiredService<IPasskeyDialog>(),
            sp.GetRequiredService<ISecretStore>(),
            DeviceInfo.Current.Name));

    private static HttpClientHandler Handler() => new()
    {
        // The passkey challenge is tied to a cookie of the options answer.
        CookieContainer = new CookieContainer(),
#if ANDROID
        // Apple's own handler always unpacks; all recipes in one answer are large.
        AutomaticDecompression = DecompressionMethods.All,
#endif
    };
}
