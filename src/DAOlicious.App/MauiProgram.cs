using System.Globalization;
using DAOlicious.App.Accounts;
using DAOlicious.App.Core;
using DAOlicious.App.Demo;
using DAOlicious.App.Frame;
using DAOlicious.Data;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Navigation;
using DAOlicious.Web.Recipes;

namespace DAOlicious.App;

/// <summary>
/// Builds the app: the native frame (ADR 0088) around the shared components of DAOlicious.UI
/// (ADR 0084) with the services they inject.
/// </summary>
public static class MauiProgram
{
    /// <summary>Creates the MAUI app.</summary>
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        _ = builder.UseMauiApp<App>();
#if IOS || MACCATALYST
        _ = builder.ConfigureMauiHandlers(handlers => handlers.AddHandler<AppShell, AppleShellRenderer>());
#endif
        _ = builder.Services.AddMauiBlazorWebView();
#if DEBUG
        _ = builder.Services.AddBlazorWebViewDeveloperTools();
#endif

        // Texts in the device's language, falling back like the web app's Accept-Language.
        var texts = Texts.For(UiLanguage.FromAcceptLanguage(CultureInfo.CurrentUICulture.Name));
        _ = builder.Services.AddSingleton(texts);
        // Metric like the web's default; the choice comes with the settings.
        _ = builder.Services.AddSingleton(DeviceMeasures.For(texts, MeasureSystem.Metric));
        _ = builder.Services.AddSingleton(ReadFrameColors());
        _ = builder.Services.AddSingleton<DeviceBridge>();
        _ = builder.Services.AddSingleton<ISeasonMonth, DeviceSeasonMonth>();
        _ = builder.Services.AddSignIn();
        _ = builder.Services.AddSingleton(sp => new DeviceData(HouseholdFile.Path(), sp.GetRequiredService<AppApiClient>()));
        _ = builder.Services.AddSingleton(sp => new DeviceRecipes(
            sp.GetRequiredService<AppSession>(), sp.GetRequiredService<DeviceData>(), DemoRecipes.Samples));
        return builder.Build();
    }

    private static FrameColors ReadFrameColors()
    {
        using var css = typeof(MauiProgram).Assembly.GetManifestResourceStream("tokens.css")
            ?? throw new InvalidOperationException("tokens.css is not embedded.");
        using var reader = new StreamReader(css);
        return FrameColors.FromTokens(reader.ReadToEnd());
    }
}
