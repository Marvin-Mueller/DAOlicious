using DAOlicious.Data;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Appearance;

/// <summary>
/// Measures of this device, metric or US (cookie, no server state; ADR 0080,
/// docs/features/recipe-language-and-units.md). Recipes stay stored in metric; the choice only
/// changes how amounts and oven temperatures are shown (<see cref="Measures"/>).
/// </summary>
public static class MeasurePreference
{
    /// <summary>Cookie holding "us"; absent means <see cref="MeasureSystem.Metric"/>.</summary>
    public const string CookieName = "dao-masse";

    /// <summary>All systems in the order the settings show them.</summary>
    public static IReadOnlyList<MeasureSystem> All { get; } = [MeasureSystem.Metric, MeasureSystem.Us];

    /// <summary>Parses the query/cookie value; anything unknown is metric.</summary>
    public static MeasureSystem Parse(string? value) =>
        value?.Trim().ToUpperInvariant() is "US" ? MeasureSystem.Us : MeasureSystem.Metric;

    /// <summary>Current choice of the request.</summary>
    public static MeasureSystem Resolve(HttpContext? ctx) => Parse(ctx?.Request.Cookies[CookieName]);

    /// <summary>Value used in links and the cookie.</summary>
    public static string Key(MeasureSystem system) => system == MeasureSystem.Us ? "us" : "metrisch";

    /// <summary>The US unit words in the language shown.</summary>
    public static UsUnitNames UsNames(Texts t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return new(t["Measures.Unit.Cup"], t["Measures.Unit.Cups"], t["Measures.Unit.Tbsp"], t["Measures.Unit.Tsp"],
            t["Measures.Unit.Oz"], t["Measures.Unit.Lb"]);
    }
}
