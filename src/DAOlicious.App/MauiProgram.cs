using System.Globalization;
using DAOlicious.App.Accounts;
using DAOlicious.App.Core;
using DAOlicious.App.Frame;
using DAOlicious.App.Health;
using DAOlicious.App.Household;
using DAOlicious.App.Scanner;
using DAOlicious.App.Timers;
using DAOlicious.App.Watch;
#if ANDROID || IOS
using DAOlicious.App.Widgets;
#endif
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
#elif ANDROID
        AndroidBars.TintToolbarIcons();
#endif
#if IOS
        _ = builder.OpenTappedLinks().FollowWithHomeWidgets();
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
        _ = builder.Services.AddSingleton(TimeProvider.System);
        _ = builder.Services.AddSignIn().AddHousehold().AddScanner().AddHealth();
        _ = builder.Services.AddSingleton<TimerAlarms>();
        _ = builder.Services.AddSingleton<WatchLink>();
#if ANDROID || IOS
        _ = builder.Services.AddSingleton<HomeWidgets>();
#endif
        var app = builder.Build();
#if IOS || MACCATALYST
        app.Services.GetRequiredService<TimerAlarms>().Listen();
#endif
        // Not only with the diary page: what was deleted elsewhere leaves the health app after any sync.
        _ = app.Services.GetRequiredService<HealthLog>();

#if IOS
        app.Services.GetRequiredService<WatchLink>().Listen();
#endif
        return app;
    }

    private static FrameColors ReadFrameColors()
    {
        using var css = typeof(MauiProgram).Assembly.GetManifestResourceStream("tokens.css")
            ?? throw new InvalidOperationException("tokens.css is not embedded.");
        using var reader = new StreamReader(css);
        return FrameColors.FromTokens(reader.ReadToEnd());
    }
}
