using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Navigation;
using DAOlicious.Web.Recipes;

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
    [InlineData("/recipes", "/recipe/42", FrameAction.Push)]
    [InlineData("/recipe/42", "/recipe/43?portions=2", FrameAction.Push)]
    [InlineData("/recipes", "/sign-in", FrameAction.Push)]
    [InlineData("/shopping", AppRoutes.Scan, FrameAction.Present)]
    [InlineData("/recipe/42", "/recipe/42/why/1", FrameAction.Present)]
    [InlineData("/recipe/42/why/1", "/recipe/42/swap/1", FrameAction.Present)]
    [InlineData("/recipe/42/why/1", "/recipe/42", FrameAction.Push)]
    [InlineData("/recipe/42", "/recipe/42/cook", FrameAction.Push)]
    [InlineData("/recipe/42/cook", "/recipe/42/cook#schritt-2", FrameAction.Stay)]
    [InlineData("/recipe/42/cook", "/recipe/42/swap/1", FrameAction.Present)]
    [InlineData("/recipes", "/for", FrameAction.Present)]
    [InlineData("/recipes", "/filter?time=30&sort=zeit", FrameAction.Present)]
    [InlineData("/recipes", "/sort", FrameAction.Present)]
    [InlineData("/filter?time=30", "/recipes?time=60", FrameAction.SwitchTab)]
    [InlineData("/recipe/42", "/recipes", FrameAction.SwitchTab)]
    [InlineData("/recipe/42", "/shopping?market=x", FrameAction.SwitchTab)]
    [InlineData("/recipes", "/WEEK/", FrameAction.SwitchTab)]
    [InlineData("/week", "/week/choose?day=2026-12-23&meal=Dinner", FrameAction.Present)]
    [InlineData("/week/choose?day=2026-12-23&meal=Dinner", "/recipe/42/plan?day=2026-12-23&meal=Dinner", FrameAction.Present)]
    [InlineData("/recipe/42/plan", "/week?from=2026-12-21#day-739972", FrameAction.SwitchTab)]
    [InlineData("/week", "/week/meal/m1", FrameAction.Present)]
    [InlineData("/week", "/week/menu?from=2026-12-21", FrameAction.OpenBrowser)]
    [InlineData("/recipes", "/recipes?q=reis", FrameAction.Stay)]
    [InlineData("/recipe/42", "/recipe/42#steps", FrameAction.Stay)]
    [InlineData("/recipe/42?portions=2", "/recipe/42", FrameAction.Stay)]
    [InlineData("/recipes", "/help#rating", FrameAction.OpenBrowser)]
    [InlineData("/recipes", "/knowledge/course/fodmap", FrameAction.OpenBrowser)]
    [InlineData("/recipes", "/", FrameAction.OpenBrowser)]
    [InlineData("/recipes", "/not/in/the/table", FrameAction.OpenBrowser)]
    public void Decide_FollowsTheTable(string from, string to, FrameAction expected) =>
        Assert.Equal(expected, AppRoutes.Decide(from, to));

    /// <summary>A tapped timer notification opens its step also when cooking mode is already on screen or below it.</summary>
    [Theory]
    [InlineData("/recipe/42/cook#schritt-2", true)]
    [InlineData("/shopping?market=x", true)]
    [InlineData("/recipe/42", false)]
    [InlineData("/", false)]
    public void AnOpenPage_FollowsALinkThatNamesAPlace(string path, bool follows) =>
        Assert.Equal(follows, AppRoutes.NamesAPlace(path));

    /// <summary>
    /// Nobody would notice a missing one: MAUI throws without vibration and the bridge script hides that,
    /// and Android leaves a running timer out of the status bar without a word.
    /// </summary>
    [Theory]
    [InlineData("VIBRATE")]
    [InlineData("POST_PROMOTED_NOTIFICATIONS")]
    public void AndroidManifest_AllowsWhatFailsSilently(string permission)
    {
        var manifest = File.ReadAllText(Path.Combine(Root, "src", "DAOlicious.App", "Platforms", "Android", "AndroidManifest.xml"));
        Assert.Contains($"<uses-permission android:name=\"android.permission.{permission}\" />", manifest, StringComparison.Ordinal);
    }

    [Fact]
    public void Tabs_HaveATextAndTheirIconAsAnAppImage()
    {
        var texts = Texts.For(UiLanguage.German);
        Assert.All(AppRoutes.Tabs, tab =>
        {
            Assert.NotEqual(tab.TextKey, texts[tab.TextKey]);
            AssertAppImage("tab", tab.Icon);
        });
    }

    [Fact]
    public void Chrome_InTheApp_KeepsOnlyWhatItCanCarryOut_WithAnImageEach()
    {
        var texts = Texts.For(UiLanguage.German);
        var recipe = RecipeChrome.For(texts, EveryStep).ForApp();

        Assert.Equal(["favorite"], recipe.Actions.Select(item => item.Id));
        Assert.Equal(["note", "portions", "tried", "source", "edit"], recipe.Menu.Select(item => item.Id));
        Assert.Equal(["cook", "plan"], recipe.Dock.Select(item => item.Id));
        Assert.All([.. AppRoutes.Tabs.SelectMany(tab => AppChrome.ForTab(texts, tab).Actions), .. AppChrome.ForShopping(texts).Actions, .. Week(texts).Menu, .. recipe.Actions, .. recipe.Menu, .. recipe.Dock, .. CookChrome.For(texts, "").Actions],
            item => AssertAppImage("bar", item.Icon));
    }

    [Fact]
    public void Chrome_OfAFavourite_ShowsTheFilledHeartAndSaysWhatATapDoes()
    {
        var texts = Texts.For(UiLanguage.German);

        var on = Assert.Single(RecipeChrome.For(texts, EveryStep with { Favorite = true }).ForApp().Actions);

        Assert.True(on.Pressed);
        Assert.Equal("Aus den Favoriten entfernen", on.Spoken);
        AssertAppImage("bar", on.Icon, on: true);
        Assert.Null(Assert.Single(RecipeChrome.For(texts, EveryStep).Actions).Spoken);
    }

    [Fact]
    public void Chrome_SheetsOfTheApp_AreInTheRouteTable()
    {
        var chrome = RecipeChrome.For(Texts.For(UiLanguage.German), EveryStep);
        var sheets = chrome.Menu.Concat(chrome.Dock).Select(item => item.Action).OfType<ChromeSheet>().Select(s => s.AppPath).OfType<string>().ToList();

        Assert.Equal(["/recipe/1/note", "/recipe/1/portions", "/recipe/1/plan"], sheets);
        Assert.All(sheets, sheet => Assert.Equal(FrameAction.Present, AppRoutes.Decide("/recipe/1?version=original", sheet)));
        Assert.All(sheets, sheet => Assert.Equal(FrameAction.Push, AppRoutes.Decide(sheet, "/recipe/1")));
    }

    [Fact]
    public void Chrome_OfASample_OffersNothingAHouseholdKeeps()
    {
        var chrome = RecipeChrome.For(Texts.For(UiLanguage.German), EveryStep with { Sample = true });

        Assert.Empty(chrome.Actions);
        Assert.DoesNotContain(chrome.Menu, item => item.Id is "note" or "portions");
    }

    [Fact]
    public void Chrome_OfATab_LeadsToHelpForItAndToTheSettings()
    {
        var chrome = AppChrome.ForTab(Texts.For(UiLanguage.German), AppRoutes.Tabs[1]);

        Assert.Equal("Woche", chrome.Title);
        Assert.Equal([new ChromeOpen("/help?from=%2Fweek"), new ChromeOpen("/profile")], chrome.Actions.Select(item => item.Action));
    }

    [Fact]
    public void Chrome_OfTheAppsShoppingList_StartsWithTheProductCheck()
    {
        var actions = AppChrome.ForShopping(Texts.For(UiLanguage.German)).ForApp().Actions;

        Assert.Equal(["scan", "help", "settings"], actions.Select(item => item.Id));
        Assert.Equal(new ChromeOpen(AppRoutes.Scan), actions[0].Action);
    }

    [Fact]
    public void Chrome_OfTheAppsWeek_OpensOnTheWebWhatOnlyTheWebCanDo()
    {
        var chrome = Week(Texts.For(UiLanguage.German)).ForApp();

        Assert.Equal(["help", "settings"], chrome.Actions.Select(item => item.Id));
        Assert.Equal([new ChromeOpen("/week/menu?from=2026-12-21"), new ChromeSource("https://example.org/week?from=2026-12-21")], chrome.Menu.Select(item => item.Action));
    }

    private static PageChrome Week(Texts texts) => AppChrome.ForWeek(texts, new DateOnly(2026, 12, 21), new Uri("https://example.org/"));

    [Fact]
    public void Chrome_OfTheAppsDiary_OpensHintsAndReportOnTheWeb()
    {
        var chrome = AppChrome.ForDiary(Texts.For(UiLanguage.German), "p 1").ForApp();

        Assert.Equal([new ChromeWeb("/diary?person=p%201"), new ChromeOpen("/diary/report?person=p%201")], chrome.Menu.Select(item => item.Action));
        Assert.Equal(FrameAction.OpenBrowser, AppRoutes.Decide("/diary", "/diary/report?person=p%201"));
        Assert.All(chrome.Menu, item => AssertAppImage("bar", item.Icon));
        Assert.Empty(AppChrome.ForDiary(Texts.For(UiLanguage.German), personId: null).Menu);
    }

    [Fact]
    public void DiarySheets_LieOverTheDiary_AndLeadBackToIt()
    {
        foreach (var sheet in (string[])[AppRoutes.DiaryMeal, AppRoutes.DiaryComplaint])
        {
            Assert.Equal(FrameAction.Present, AppRoutes.Decide("/diary", AppRoutes.For(sheet, "p1")));
            Assert.Equal(FrameAction.SwitchTab, AppRoutes.Decide(sheet, AppRoutes.For("/diary", "p1")));
        }
    }

    /// <summary>iOS ends an app that asks for the camera without saying why.</summary>
    [Fact]
    public void InfoPlist_SaysWhatTheCameraIsFor() =>
        Assert.Contains("<key>NSCameraUsageDescription</key>",
            File.ReadAllText(Path.Combine(Root, "src", "DAOlicious.App", "Platforms", "iOS", "Info.plist")), StringComparison.Ordinal);

    [Fact]
    public void Chrome_OfARecipeInTheTrash_OffersNeitherEditNorDelete()
    {
        var chrome = RecipeChrome.For(Texts.For(UiLanguage.German), EveryStep with { Deleted = true });

        Assert.DoesNotContain(chrome.Menu, item => item.Id is "homemade" or "edit" || item.Destructive);
    }

    [Fact]
    public void Chrome_PutsWhatTakesAwayLast_AndAsksOnlyWhereThereIsNoUndo()
    {
        var chrome = RecipeChrome.For(Texts.For(UiLanguage.German), EveryStep);

        Assert.Equal(["delete-own", "delete"], chrome.Menu.SkipWhile(item => !item.Destructive).Select(item => item.Id));
        Assert.NotNull(Assert.IsType<ChromeChange>(chrome.Menu[^2].Action).Confirm);
        Assert.Null(Assert.IsType<ChromeChange>(chrome.Menu[^1].Action).Confirm);
    }

    [Fact]
    public void Chrome_WithoutAnyNextStep_HasNoDock() =>
        Assert.Empty(RecipeChrome.For(Texts.For(UiLanguage.German), new("1", "Suppe")).Dock);

    private static readonly RecipeChromeState EveryStep = new("1", "Suppe")
    {
        HasOwn = true,
        CanAddPhoto = true,
        CanAddVideo = true,
        SourceUrl = "https://example.org/suppe",
        TriedPath = "/recipe/1#vertragen",
        CookPath = "/recipe/1/cook",
        CanPlan = true,
        ShopForm = "shop-cta",
    };

    private static void AssertAppImage(string kind, string icon, bool on = false)
    {
        var image = File.ReadAllText(Path.Combine(Root, "src", "DAOlicious.App", "Resources", "Images", $"{kind}_{icon}{(on ? "_on" : "")}.svg"));
        Assert.Contains($"d=\"{(on ? IconPaths.Phosphor[icon].Solid : IconPaths.Phosphor[icon].Line)}\"", image, StringComparison.Ordinal);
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

    [Fact]
    public void AppPage_LoadsTheScriptsAndStylesItsContentNeeds_AndTheProjectShipsThem()
    {
        var app = Path.Combine(Root, "src", "DAOlicious.App");
        var page = File.ReadAllText(Path.Combine(app, "wwwroot", "index.html"));
        var project = File.ReadAllText(Path.Combine(app, "DAOlicious.App.csproj"));
        var scripts = Scripts().Matches(page).Select(m => m.Groups[1].Value).ToList();

        Assert.Equal(["recipe-checks.js", "cooking.js", "timer-hero.js", "hash-fold.js", "more-menu.js"], scripts);
        Assert.All(scripts, script => Assert.Contains($"js\\{script}", project, StringComparison.Ordinal));
        Assert.Contains("src=\"timer-alarms.js\"", page, StringComparison.Ordinal);
        // The project links every stylesheet of the web app, so only the page can miss one.
        Assert.All(
            ["checks-reset.css", "shop-move.css", "cooking.css", "timer-hero.css", "cook-swap.css", "plan.css", "plan-hints.css", "plan-move.css", "recipe-more.css", "more-menu.css"],
            style => Assert.Contains($"href=\"css/{style}\"", page, StringComparison.Ordinal));
        Assert.True(page.IndexOf("js/cooking.js", StringComparison.Ordinal) < page.IndexOf("blazor.webview.js", StringComparison.Ordinal));
    }

    private static IEnumerable<string> WebPages() =>
        typeof(Program).Assembly.GetTypes()
            .SelectMany(type => type.GetCustomAttributes<RouteAttribute>())
            .Select(route => route.Template);

    /// <summary>The template with its parameters' names and constraints left out.</summary>
    private static string Shape(string template) => Parameter().Replace(template, "{}");

    /// <summary>The repository's folder, for tests over the app's files.</summary>
    internal static string Root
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

    [GeneratedRegex("src=\"js/([^\"]+)\"")]
    private static partial Regex Scripts();
}
