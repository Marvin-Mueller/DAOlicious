using System.Text.RegularExpressions;
using DAOlicious.Web.Appearance;

namespace DAOlicious.Web.Tests;

/// <summary>Stylesheets and scripts are found in wwwroot, not listed by hand (ADR 0023).</summary>
public sealed partial class PageAssetsTests
{
    [Fact]
    public void Order_TokensAndBaseFirst_PrintLast_AppScriptFirst()
    {
        var (styles, scripts) = PageAssets.Order(["02-layout.css", "01-elements.css"], ["roadmap.css", "print.css", "tokens.css", "cooking.css"], ["tour.js", "outbox.js", "app.js", "cooking.js"]);

        Assert.Equal(["css/tokens.css", "css/base/01-elements.css", "css/base/02-layout.css", "css/cooking.css", "css/roadmap.css", "css/print.css"], styles);
        Assert.Equal(["js/app.js", "js/outbox.js", "js/cooking.js", "js/tour.js"], scripts);
    }

    [Fact]
    public void EveryFileInWwwroot_IsLoaded()
    {
        var root = Path.Combine(FindRoot(), "src", "DAOlicious.Web", "wwwroot");
        var baseCss = Names(Path.Combine(root, "css", "base"), "*.css");
        var css = Names(Path.Combine(root, "css"), "*.css");
        var js = Names(Path.Combine(root, "js"), "*.js");

        var (styles, scripts) = PageAssets.Order(baseCss, css, js);

        Assert.Contains("css/print.css", styles);
        Assert.NotEmpty(baseCss);
        Assert.Equal(baseCss.Count + css.Count, styles.Count);
        Assert.Equal(js.Count, scripts.Count);
    }

    /// <summary>The app names its stylesheets by hand (index.html), so a new base file could be forgotten there.</summary>
    [Fact]
    public void NativeApp_LoadsEveryBaseStyle_RightAfterTheTokens()
    {
        var src = Path.Combine(FindRoot(), "src");
        var baseCss = Names(Path.Combine(src, "DAOlicious.Web", "wwwroot", "css", "base"), "*.css");
        var expected = PageAssets.Order(baseCss, [], []).Styles.SkipLast(1);

        var linked = StylesheetLink().Matches(File.ReadAllText(Path.Combine(src, "DAOlicious.App", "wwwroot", "index.html")))
            .Select(m => m.Groups[1].Value);

        Assert.Equal(expected, linked.Take(baseCss.Count + 1));
    }

    private static List<string> Names(string folder, string pattern) =>
        [.. Directory.EnumerateFiles(folder, pattern).Select(Path.GetFileName).OfType<string>()];

    [GeneratedRegex("<link rel=\"stylesheet\" href=\"([^\"]+)\"")]
    private static partial Regex StylesheetLink();

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "DAOlicious.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found");
    }
}
