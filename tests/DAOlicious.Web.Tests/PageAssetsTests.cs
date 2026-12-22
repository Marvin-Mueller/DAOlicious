using DAOlicious.Web.Appearance;

namespace DAOlicious.Web.Tests;

/// <summary>Stylesheets and scripts are found in wwwroot, not listed by hand (ADR 0023).</summary>
public sealed class PageAssetsTests
{
    [Fact]
    public void Order_TokensAndBaseFirst_PrintLast_AppScriptFirst()
    {
        var (styles, scripts) = PageAssets.Order(["roadmap.css", "print.css", "tokens.css", "cooking.css"], ["tour.js", "outbox.js", "app.js", "cooking.js"]);

        Assert.Equal(["css/tokens.css", "app.css", "css/cooking.css", "css/roadmap.css", "css/print.css"], styles);
        Assert.Equal(["js/app.js", "js/outbox.js", "js/cooking.js", "js/tour.js"], scripts);
    }

    [Fact]
    public void EveryFileInWwwroot_IsLoaded()
    {
        var root = Path.Combine(FindRoot(), "src", "DAOlicious.Web", "wwwroot");
        var css = Directory.EnumerateFiles(Path.Combine(root, "css"), "*.css").Select(Path.GetFileName).OfType<string>();
        var js = Directory.EnumerateFiles(Path.Combine(root, "js"), "*.js").Select(Path.GetFileName).OfType<string>();

        var (styles, scripts) = PageAssets.Order(css, js);

        Assert.Contains("css/print.css", styles);
        Assert.Equal(css.Count() + 1, styles.Count); // + app.css
        Assert.Equal(js.Count(), scripts.Count);
    }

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
