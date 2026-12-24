using Microsoft.Extensions.FileProviders;

namespace DAOlicious.Web.Appearance;

/// <summary>
/// Stylesheets and scripts every page loads, found in wwwroot instead of listed by hand in
/// App.razor, so a feature adds its own <c>css/x.css</c> or <c>js/x.js</c> without editing a
/// shared file (ADR 0023). Subfolders (<c>css/pages/</c>, <c>js/pages/</c>) are left out: their
/// files load only on the pages that ask for them. Fixed frame: tokens and the base styles
/// (<c>css/base/</c>, numbered) first, print last;
/// <c>js/app.js</c> (defines <c>window.dao</c>) and <c>js/outbox.js</c> (used by the instant
/// actions and the shopping list) before the feature scripts. The rest in name order.
/// Read once at startup.
/// </summary>
public static class PageAssets
{
    private const string FirstStyle = "css/tokens.css";
    private const string LastStyle = "css/print.css";
    private static readonly string[] FirstScripts = ["js/app.js", "js/outbox.js"];

    private static readonly Lock Gate = new();
    private static (IReadOnlyList<string> Styles, IReadOnlyList<string> Scripts)? _cached;

    /// <summary>Stylesheets in load order (paths relative to wwwroot).</summary>
    public static IReadOnlyList<string> Styles(IFileProvider webRoot) => Load(webRoot).Styles;

    /// <summary>Scripts in load order, after blazor.web.js (paths relative to wwwroot).</summary>
    public static IReadOnlyList<string> Scripts(IFileProvider webRoot) => Load(webRoot).Scripts;

    /// <summary>Orders the files of css/base/, css/ and js/ (pure, for tests).</summary>
    public static (IReadOnlyList<string> Styles, IReadOnlyList<string> Scripts) Order(IEnumerable<string> baseCss, IEnumerable<string> css, IEnumerable<string> js)
    {
        var baseStyles = baseCss.Select(n => "css/base/" + n).Order(StringComparer.Ordinal);
        var styles = css.Select(n => "css/" + n).Where(p => p is not (FirstStyle or LastStyle)).Order(StringComparer.Ordinal);
        var scripts = js.Select(n => "js/" + n).Where(p => !FirstScripts.Contains(p)).Order(StringComparer.Ordinal);
        return ([FirstStyle, .. baseStyles, .. styles, LastStyle], [.. FirstScripts, .. scripts]);
    }

    private static (IReadOnlyList<string> Styles, IReadOnlyList<string> Scripts) Load(IFileProvider webRoot)
    {
        ArgumentNullException.ThrowIfNull(webRoot);
        lock (Gate)
        {
            return _cached ??= Order(Names(webRoot, "css/base", ".css"), Names(webRoot, "css", ".css"), Names(webRoot, "js", ".js"));
        }
    }

    private static List<string> Names(IFileProvider webRoot, string folder, string extension) =>
        [.. webRoot.GetDirectoryContents(folder)
            .Where(f => !f.IsDirectory && f.Name.EndsWith(extension, StringComparison.Ordinal))
            .Select(f => f.Name)];
}
