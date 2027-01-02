using System.Text.Encodings.Web;
using System.Text.Json.Serialization;
using System.Text.Unicode;
using DAOlicious.Web.Appearance;
using DAOlicious.Web.Household;
using DAOlicious.Web.Kitchens;
using DAOlicious.Web.Localization;
using DAOlicious.Web.News;
using DAOlicious.Web.Pwa;
using Microsoft.Extensions.FileProviders;

namespace DAOlicious.Web.Components;

/// <summary>The pages (static SSR Razor components), their texts and the app shell's endpoints.</summary>
public static class WebUiSetup
{
    /// <summary>Adds Razor components, the UI texts and the JSON options of the minimal API.</summary>
    public static IServiceCollection AddWebUi(this IServiceCollection services)
    {
        _ = services.AddRazorComponents();
        // UI texts in the reader's language (cookie or browser), see docs/adr/0008-multilingual-ui.md.
        _ = services.AddUiTexts();
        // One stylesheet and one script for every page, joined and compressed once (ADR 0023).
        _ = services.AddSingleton(sp => new StyleBundle(WebRoot(sp), PageAssets.Styles(WebRoot(sp))));
        _ = services.AddSingleton(sp => new ScriptBundle(WebRoot(sp), PageAssets.Scripts(WebRoot(sp))));
        _ = services.AddSingleton<Pwa.InstantReplays>();
        // Write ä, ñ, ß … as they are instead of &#xFC; entities (smaller, readable HTML in every language).
        _ = services.AddWebEncoders(o => o.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));
        // Enums as their names in the minimal API's JSON.
        _ = services.ConfigureHttpJsonOptions(opts =>
            opts.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        return services;
    }

    /// <summary>Maps the pages and the shell around them: the style and script bundles, theme, language, manifest, news, feature areas and the live stream.</summary>
    public static WebApplication MapAppShell(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        _ = app.MapRazorComponents<App>();
        app.Services.GetRequiredService<StyleBundle>().Map(app);
        app.Services.GetRequiredService<ScriptBundle>().Map(app);
        _ = app.MapThemeEndpoints();
        _ = app.MapLanguageEndpoints();
        _ = app.MapAppManifest();
        _ = app.MapNewsEndpoints();
        _ = app.MapFeatureAreaEndpoints();
        _ = app.MapKitchenEndpoints();
        _ = app.MapLiveEndpoints();
        return app;
    }

    private static IFileProvider WebRoot(IServiceProvider services) =>
        services.GetRequiredService<IWebHostEnvironment>().WebRootFileProvider;
}
