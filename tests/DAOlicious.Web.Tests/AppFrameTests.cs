using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Navigation;

namespace DAOlicious.Web.Tests;

/// <summary>The native app's frame (ADR 0088) as far as it needs no device: route table, tab icons, colours.</summary>
public sealed partial class AppFrameTests
{
    /// <summary>Pages the server shows by itself; no link leads there.</summary>
    private static readonly string[] ServerOnly = ["/not-found", "/offline", "/Error"];

    [Fact]
    public void EveryWebPage_HasARow()
    {
        var known = AppRoutes.All.Select(r => Shape(r.Template)).ToHashSet(StringComparer.Ordinal);
        var missing = WebPages().Except(ServerOnly).Where(page => !known.Contains(Shape(page))).ToList();

        Assert.True(missing.Count == 0, "Decide in AppRoutes how the app opens: " + string.Join(", ", missing));
    }

    [Fact]
    public void EveryRowExceptSheets_IsAWebPage()
    {
        var pages = WebPages().Select(Shape).ToHashSet(StringComparer.Ordinal);

        Assert.All(AppRoutes.All, route => Assert.Equal(route.Kind != AppRouteKind.Sheet, pages.Contains(Shape(route.Template))));
    }

    [Fact]
    public void SheetAddresses_LeadToTheirRows()
    {
        Assert.Equal("/recipe/{Id}/why/{Number}", AppRoutes.Find(AppRoutes.Why("42", 1))?.Template);
        Assert.Equal("/recipe/{Id}/swap/{Number}", AppRoutes.Find(AppRoutes.Swap("42", 2))?.Template);
    }

    [Theory]
    [InlineData("/", "/recipe/42", FrameAction.Push)]
    [InlineData("/recipe/42", "/recipe/43?portions=2", FrameAction.Push)]
    [InlineData("/recipe/42", "/recipe/42/why/1", FrameAction.Present)]
    [InlineData("/recipe/42/why/1", "/recipe/42/swap/1", FrameAction.Present)]
    [InlineData("/recipe/42/why/1", "/recipe/42", FrameAction.Push)]
    [InlineData("/recipe/42", "/", FrameAction.SwitchTab)]
    [InlineData("/recipe/42", "/shopping?market=x", FrameAction.SwitchTab)]
    [InlineData("/", "/WEEK/", FrameAction.SwitchTab)]
    [InlineData("/", "/?q=reis", FrameAction.Stay)]
    [InlineData("/recipe/42", "/recipe/42#steps", FrameAction.Stay)]
    [InlineData("/recipe/42?portions=2", "/recipe/42", FrameAction.Stay)]
    [InlineData("/", "/help#rating", FrameAction.OpenBrowser)]
    [InlineData("/", "/knowledge/course/fodmap", FrameAction.OpenBrowser)]
    [InlineData("/", "/not/in/the/table", FrameAction.OpenBrowser)]
    public void Decide_FollowsTheTable(string from, string to, FrameAction expected) =>
        Assert.Equal(expected, AppRoutes.Decide(from, to));

    [Fact]
    public void Tabs_HaveATextAndTheirIconAsAnAppImage()
    {
        var texts = Texts.For(UiLanguage.German);
        Assert.All(AppRoutes.Tabs, tab =>
        {
            Assert.NotEqual(tab.TextKey, texts[tab.TextKey]);
            var image = File.ReadAllText(Path.Combine(Root, "src", "DAOlicious.App", "Resources", "Images", $"tab_{tab.Icon}.svg"));
            Assert.Contains($"d=\"{IconPaths.Phosphor[tab.Icon].Line}\"", image, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void FrameColors_ComeFromTheTokens()
    {
        var css = File.ReadAllText(Path.Combine(Root, "src", "DAOlicious.Web", "wwwroot", "css", "tokens.css"));

        var colors = FrameColors.FromTokens(css);

        Assert.All([colors.Accent, colors.Text, colors.TextQuiet, colors.Background], c => Assert.NotEqual(c.Light, c.Dark));
        Assert.Contains($"--color-bg:          light-dark({colors.Background.Light}, {colors.Background.Dark})", css, StringComparison.Ordinal);
    }

    [Fact]
    public void FrameColors_FollowAReferenceAndIgnoreLaterOverrides()
    {
        const string css = """
            :root { --a: light-dark(#111111, #222222); --color-accent: var(--a); --color-text: light-dark(#333333, #444444);
                --color-text-2: light-dark(#555555, #666666); --color-bg: light-dark(#777777, #888888); }
            :root[data-accent] { --color-accent: light-dark(#000000, #000000); }
            """;

        var colors = FrameColors.FromTokens(css);

        Assert.Equal(new FrameColor("#111111", "#222222"), colors.Accent);
        Assert.Equal(new FrameColor("#777777", "#888888"), colors.Background);
    }

    [Fact]
    public void FrameColors_NameTheMissingToken() =>
        Assert.Contains("--color-accent", Assert.Throws<FormatException>(() => FrameColors.FromTokens(":root { }")).Message, StringComparison.Ordinal);

    private static IEnumerable<string> WebPages() =>
        typeof(Program).Assembly.GetTypes()
            .SelectMany(type => type.GetCustomAttributes<RouteAttribute>())
            .Select(route => route.Template);

    /// <summary>The template with its parameters' names and constraints left out.</summary>
    private static string Shape(string template) => Parameter().Replace(template, "{}");

    private static string Root
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "DAOlicious.slnx")))
            {
                dir = dir.Parent;
            }

            return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
        }
    }

    [GeneratedRegex(@"\{[^}]*\}")]
    private static partial Regex Parameter();
}
