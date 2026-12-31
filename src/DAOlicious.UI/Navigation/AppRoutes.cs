using System.Globalization;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Navigation;

/// <summary>How the native app shows a route (ADR 0088, point 4).</summary>
public enum AppRouteKind
{
    /// <summary>The root of a tab: the frame switches to that tab.</summary>
    Tab = 0,

    /// <summary>A page the app renders itself, pushed onto the current tab's stack.</summary>
    Page = 1,

    /// <summary>A page of the web app, opened in the in-app browser.</summary>
    Browser = 2,

    /// <summary>A sheet over the page it was opened from. The web shows the same content in a popover, without a route.</summary>
    Sheet = 3,
}

/// <summary>What the frame does with a tapped link.</summary>
public enum FrameAction
{
    /// <summary>The content handles it: a jump or a filter on the page already shown.</summary>
    Stay = 0,

    /// <summary>Switch to the target's tab.</summary>
    SwitchTab = 1,

    /// <summary>Push a native page with its own web view.</summary>
    Push = 2,

    /// <summary>Open the web app's page in the in-app browser.</summary>
    OpenBrowser = 3,

    /// <summary>Show a native sheet with its own web view over the current page.</summary>
    Present = 4,
}

/// <summary>One route of the app; <paramref name="Template"/> is written like a Razor <c>@page</c>.</summary>
public sealed record AppRoute(string Template, AppRouteKind Kind);

/// <summary>A tab of the app: the same place, name and icon as in the web app's tab bar.</summary>
public sealed record AppTab(string Path, string TextKey, string Icon);

/// <summary>
/// The app's route table (ADR 0088, point 4). Pure, so it is tested without a device; the web
/// app does not read it. A page that moves into <c>DAOlicious.UI</c> changes its row from
/// <see cref="AppRouteKind.Browser"/> to <see cref="AppRouteKind.Page"/> in the same change.
/// </summary>
public static class AppRoutes
{
    /// <summary>The sheet "Today for".</summary>
    public const string Party = "/for";

    /// <summary>The recipe list's filters; the query is the list's own.</summary>
    public const string Filter = "/filter";

    /// <summary>The recipe list's order; the query is the list's own.</summary>
    public const string Sort = "/sort";

    /// <summary>The sheet that checks a scanned product; the web opens the same steps on its shopping page.</summary>
    public const string Scan = "/shopping/scan";

    /// <summary>The sheet that logs a meal; the web opens a popover on its diary.</summary>
    public const string DiaryMeal = "/diary/meal";

    /// <summary>The sheet that logs complaints; the web opens a popover on its diary.</summary>
    public const string DiaryComplaint = "/diary/complaint";

    /// <summary>The tabs in their order.</summary>
    public static readonly IReadOnlyList<AppTab> Tabs =
    [
        new(RecipeListView.Page, "Nav.Recipes", "recipes"),
        new("/week", "Nav.Plan", "calendar"),
        new("/shopping", "Nav.Shopping", "bag"),
        new("/diary", "Nav.Diary", "notebook"),
    ];

    /// <summary>Every route a link can lead to.</summary>
    public static readonly IReadOnlyList<AppRoute> All =
    [
        .. Tabs.Select(tab => new AppRoute(tab.Path, AppRouteKind.Tab)),

        new("/recipe/{Id}", AppRouteKind.Page),
        new("/recipe/{Id}/cook", AppRouteKind.Page),
        new("/sign-in", AppRouteKind.Page),

        // Only the app has these addresses: number of the reason, blocking ones first.
        new(Party, AppRouteKind.Sheet),
        new(Filter, AppRouteKind.Sheet),
        new(Sort, AppRouteKind.Sheet),
        new("/recipe/{Id}/why/{Number}", AppRouteKind.Sheet),
        new("/recipe/{Id}/swap/{Number}", AppRouteKind.Sheet),
        new("/recipe/{Id}/note", AppRouteKind.Sheet),
        new("/recipe/{Id}/portions", AppRouteKind.Sheet),
        new("/recipe/{Id}/plan", AppRouteKind.Sheet),

        new("/week/choose", AppRouteKind.Sheet),
        new("/week/meal/{MealId}", AppRouteKind.Sheet),

        new(Scan, AppRouteKind.Sheet),
        new(DiaryMeal, AppRouteKind.Sheet),
        new(DiaryComplaint, AppRouteKind.Sheet),

        // Not in the shared components yet.
        new("/", AppRouteKind.Browser),
        new("/recipe/{Id}/edit", AppRouteKind.Browser),
        new("/week/menu", AppRouteKind.Browser),
        new("/journey", AppRouteKind.Browser),
        new("/cookbook", AppRouteKind.Browser),
        new("/cookbook/order", AppRouteKind.Browser),
        new("/import", AppRouteKind.Browser),
        new("/import/status/{JobId}", AppRouteKind.Browser),
        new("/import/draft/{DraftId}", AppRouteKind.Browser),
        new("/import/tell", AppRouteKind.Browser),
        new("/scan", AppRouteKind.Browser),
        new("/scan/{ScanId}", AppRouteKind.Browser),
        new("/shopping/markets", AppRouteKind.Browser),
        new("/shopping/pantry", AppRouteKind.Browser),
        new("/shopping/receipt", AppRouteKind.Browser),
        new("/shopping/add/{DraftId}", AppRouteKind.Browser),
        new("/diary/report", AppRouteKind.Browser),
        new("/diary/plate/{PlateId}", AppRouteKind.Browser),
        new("/eating-out", AppRouteKind.Browser),
        new("/eating-out/menu", AppRouteKind.Browser),
        new("/eating-out/menu/draft/{DraftId}", AppRouteKind.Browser),
        new("/eating-out/restaurants", AppRouteKind.Browser),
        new("/eating-out/restaurants/{Id}", AppRouteKind.Browser),
        new("/profile", AppRouteKind.Browser),
        new("/profile/person/{Id}", AppRouteKind.Browser),
        new("/profile/person/{Id}/foods", AppRouteKind.Browser),
        new("/profile/words/{WordsId}", AppRouteKind.Browser),
        new("/profile/group/{Id}", AppRouteKind.Browser),
        new("/profile/groups", AppRouteKind.Browser),
        new("/profile/households", AppRouteKind.Browser),
        new("/profile/areas", AppRouteKind.Browser),
        new("/profile/reminders", AppRouteKind.Browser),
        new("/profile/language", AppRouteKind.Browser),
        new("/history", AppRouteKind.Browser),

        // Rarely read text pages and pages for guests stay on the web (ADR 0037, point 2).
        new("/help", AppRouteKind.Browser),
        new("/news", AppRouteKind.Browser),
        new("/roadmap", AppRouteKind.Browser),
        new("/privacy", AppRouteKind.Browser),
        new("/design", AppRouteKind.Browser),
        new("/knowledge/{Id}", AppRouteKind.Browser),
        new("/knowledge/course/{Id}", AppRouteKind.Browser),
        new("/guide/timer", AppRouteKind.Browser),
        new("/guide/share", AppRouteKind.Browser),
        new("/invite/{Token}", AppRouteKind.Browser),
        new("/guest/{Token}", AppRouteKind.Browser),
        new("/host/{Token}", AppRouteKind.Browser),
    ];

    /// <summary>The row for a path (query and fragment are ignored), or null when the table has none.</summary>
    public static AppRoute? Find(string path)
    {
        var segments = Segments(PathOnly(path));
        return All.FirstOrDefault(route => Matches(Segments(route.Template), segments));
    }

    /// <summary>
    /// What a link from one path to another does. An address the table does not know opens in the
    /// browser: the web app has every page, so a link never ends on an empty screen.
    /// </summary>
    public static FrameAction Decide(string from, string to) =>
        string.Equals(PathOnly(from), PathOnly(to), StringComparison.OrdinalIgnoreCase)
            ? FrameAction.Stay
            : (Find(to)?.Kind ?? AppRouteKind.Browser) switch
            {
                AppRouteKind.Tab => FrameAction.SwitchTab,
                AppRouteKind.Page => FrameAction.Push,
                AppRouteKind.Sheet => FrameAction.Present,
                AppRouteKind.Browser => FrameAction.OpenBrowser,
                _ => FrameAction.OpenBrowser,
            };

    /// <summary>
    /// True when a link also says what to show on its page (a filter, a step). Then a page that is
    /// already open has to follow it, instead of only coming to the front.
    /// </summary>
    /// <param name="path">The link's path.</param>
    public static bool NamesAPlace(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return path.AsSpan().ContainsAny('?', '#');
    }

    /// <summary>Address of a page about one person.</summary>
    /// <param name="path">The page or sheet.</param>
    /// <param name="personId">The person.</param>
    public static string For(string path, string personId) => $"{path}?person={Uri.EscapeDataString(personId)}";

    /// <summary>Address of a recipe.</summary>
    /// <param name="recipeId">The recipe.</param>
    public static string Recipe(string recipeId) => "/recipe/" + Uri.EscapeDataString(recipeId);

    /// <summary>Address of the sheet that says why an ingredient is marked.</summary>
    /// <param name="recipeId">The recipe.</param>
    /// <param name="number">Position of the reason, from 1.</param>
    /// <param name="version">The text it is a reason in (<see cref="Recipes.RecipeVersion"/>).</param>
    public static string Why(string recipeId, int number, string? version = null) =>
        string.Create(CultureInfo.InvariantCulture, $"{Recipe(recipeId)}/why/{number}{RecipeAdaptSwitch.Query(untranslated: false, version)}");

    /// <summary>Address of the sheet about a reason's substitute.</summary>
    /// <param name="recipeId">The recipe.</param>
    /// <param name="number">Position of the reason, from 1.</param>
    /// <param name="version">The text it is a reason in (<see cref="Recipes.RecipeVersion"/>).</param>
    public static string Swap(string recipeId, int number, string? version = null) =>
        string.Create(CultureInfo.InvariantCulture, $"{Recipe(recipeId)}/swap/{number}{RecipeAdaptSwitch.Query(untranslated: false, version)}");

    /// <summary>Address of the sheet for the household's note.</summary>
    /// <param name="recipeId">The recipe.</param>
    public static string Note(string recipeId) => Recipe(recipeId) + "/note";

    /// <summary>Address of the sheet for the portions a recipe is written for.</summary>
    /// <param name="recipeId">The recipe.</param>
    public static string Portions(string recipeId) => Recipe(recipeId) + "/portions";

    /// <summary>Address of the sheet that plans a recipe for a day and meal.</summary>
    /// <param name="recipeId">The recipe.</param>
    public static string Plan(string recipeId) => Recipe(recipeId) + "/plan";

    /// <summary>The path without query, fragment and trailing slash, always with a leading one.</summary>
    public static string PathOnly(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return "/" + path.Split('?', '#')[0].Trim('/');
    }

    private static string[] Segments(string path) => path.Split('/', StringSplitOptions.RemoveEmptyEntries);

    private static bool Matches(string[] template, string[] path) =>
        template.Length == path.Length
        && template.Zip(path).All(pair => pair.First.StartsWith('{', StringComparison.Ordinal)
            || string.Equals(pair.First, pair.Second, StringComparison.OrdinalIgnoreCase));
}
