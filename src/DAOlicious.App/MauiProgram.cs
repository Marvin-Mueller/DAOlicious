using System.Globalization;
using DAOlicious.App.Demo;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Recipes;
using Microsoft.Extensions.Logging;

namespace DAOlicious.App;

/// <summary>
/// Builds the app: a BlazorWebView that renders the shared components of DAOlicious.UI
/// (ADR 0084) with the services they inject.
/// </summary>
public static class MauiProgram
{
    /// <summary>Creates the MAUI app.</summary>
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        _ = builder.UseMauiApp<App>();
        _ = builder.Services.AddMauiBlazorWebView();
#if DEBUG
        _ = builder.Services.AddBlazorWebViewDeveloperTools();
        _ = builder.Logging.AddDebug();
#endif

        // Texts in the device's language, falling back like the web app's Accept-Language.
        _ = builder.Services.AddSingleton(Texts.For(UiLanguage.FromAcceptLanguage(CultureInfo.CurrentUICulture.Name)));
        _ = builder.Services.AddSingleton<ISeasonMonth, DeviceSeasonMonth>();
        _ = builder.Services.AddSingleton<DemoRecipes>();
        return builder.Build();
    }
}
