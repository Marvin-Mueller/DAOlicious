using System.Text.Encodings.Web;
using System.Text.Json.Serialization;
using System.Text.Unicode;
using DAOlicious.Web.Appearance;
using DAOlicious.Web.Household;
using DAOlicious.Web.Localization;
using DAOlicious.Web.News;
using DAOlicious.Web.Pwa;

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
        // Write ä, ñ, ß … as they are instead of &#xFC; entities (smaller, readable HTML in every language).
        _ = services.AddWebEncoders(o => o.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));
        // Enums as their names in the minimal API's JSON.
        _ = services.ConfigureHttpJsonOptions(opts =>
            opts.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        return services;
    }

    /// <summary>Maps the pages and the shell around them: theme, language, manifest, news and feature areas.</summary>
    public static WebApplication MapAppShell(this WebApplication app)
    {
        _ = app.MapRazorComponents<App>();
        _ = app.MapThemeEndpoints();
        _ = app.MapLanguageEndpoints();
        _ = app.MapAppManifest();
        _ = app.MapNewsEndpoints();
        _ = app.MapFeatureAreaEndpoints();
        return app;
    }
}
