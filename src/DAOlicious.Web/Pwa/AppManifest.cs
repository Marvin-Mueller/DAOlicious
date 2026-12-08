using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Pwa;

/// <summary>
/// The web app manifest, built per UI language so the shortcuts on the app icon (long press
/// on Android, right click on desktop) speak the reader's language. Plain text assembly from
/// the locale files, cached per language; no data, so it stays open like the icons
/// (<see cref="Security.SitePasswordMiddleware"/>).
/// </summary>
public static class AppManifest
{
    /// <summary>Path the browser fetches (linked in <c>App.razor</c>).</summary>
    public const string Path = "/manifest.webmanifest";

    /// <summary>Shortcuts on the app icon: target and the key of its page title.</summary>
    public static readonly IReadOnlyList<(string Url, string TitleKey)> Shortcuts =
    [
        ("/einkauf", "Shopping.Title"),
        ("/woche", "Plan.Title"),
        ("/import", "Import.Title"),
        ("/tagebuch", "Diary.Title"),
        // Straight into the product check in the shop (wish 13c); launchers show the first four or five.
        (DAOlicious.Web.Shopping.ProductEndpoints.StartAddress, "Scan.Title"),
        ("/auswaerts", "EatingOut.Title"),
    ];

    private static readonly ConcurrentDictionary<string, string> Cache = new(StringComparer.Ordinal);

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    /// <summary>Manifest JSON for one language (cached).</summary>
    public static string For(UiLanguage language)
    {
        ArgumentNullException.ThrowIfNull(language);
        return Cache.GetOrAdd(language.Code, _ => Build(Texts.For(language)).ToJsonString(Indented));
    }

    /// <summary>Maps <c>GET /manifest.webmanifest</c>.</summary>
    public static IEndpointRouteBuilder MapAppManifest(this IEndpointRouteBuilder app)
    {
        _ = app.MapGet(Path, (HttpContext ctx) =>
        {
            // Varies with the language cookie and Accept-Language: let browsers revalidate.
            ctx.Response.Headers.CacheControl = "no-cache";
            ctx.Response.Headers.Vary = "Cookie, Accept-Language";
            return Results.Text(For(LanguagePreference.Resolve(ctx)), "application/manifest+json");
        }).AllowAnonymous();

        return app;
    }

    private static JsonObject Build(Texts t) => new()
    {
        ["id"] = "/",
        ["name"] = "DAOlicious",
        ["short_name"] = "DAOlicious",
        ["description"] = t["App.Description"],
        ["lang"] = t.Language.HtmlLang,
        ["start_url"] = "/",
        ["scope"] = "/",
        ["display"] = "standalone",
        ["background_color"] = "#FAF7F2",
        ["theme_color"] = "#FAF7F2",
        ["icons"] = new JsonArray(
            Icon("/icons/icon-192.png", "192x192", "any"),
            Icon("/icons/icon-512.png", "512x512", "any"),
            Icon("/icons/icon-maskable-512.png", "512x512", "maskable")),
        ["shortcuts"] = new JsonArray([.. Shortcuts.Select(s => (JsonNode)new JsonObject
        {
            ["name"] = t[s.TitleKey],
            ["url"] = s.Url,
            ["icons"] = new JsonArray(Icon("/icons/icon-192.png", "192x192", "any")),
        })]),
        ["share_target"] = new JsonObject
        {
            ["action"] = "/teilen",
            ["method"] = "POST",
            ["enctype"] = "multipart/form-data",
            ["params"] = new JsonObject
            {
                ["title"] = "title",
                ["text"] = "text",
                ["url"] = "url",
                ["files"] = new JsonArray(new JsonObject
                {
                    ["name"] = "files",
                    ["accept"] = new JsonArray(
                        "image/*", "application/pdf", ".pdf", ".jpg", ".jpeg", ".png", ".heic", ".webp"),
                }),
            },
        },
    };

    private static JsonObject Icon(string src, string sizes, string purpose) => new()
    {
        ["src"] = src,
        ["sizes"] = sizes,
        ["type"] = "image/png",
        ["purpose"] = purpose,
    };
}
