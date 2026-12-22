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
    /// <summary>The tabs in their order.</summary>
    public static readonly IReadOnlyList<AppTab> Tabs =
    [
        new("/", "Nav.Recipes", "book"),
        new("/week", "Nav.Plan", "calendar"),
        new("/shopping", "Nav.Shopping", "bag"),
        new("/diary", "Nav.Diary", "notebook"),
    ];

    /// <summary>Every route a link can lead to.</summary>
    public static readonly IReadOnlyList<AppRoute> All =
    [
        .. Tabs.Select(tab => new AppRoute(tab.Path, AppRouteKind.Tab)),

        new("/recipe/{Id}", AppRouteKind.Page),

        // Not in the shared components yet.
        new("/recipe/{Id}/cook", AppRouteKind.Browser),
        new("/recipe/{Id}/edit", AppRouteKind.Browser),
        new("/week/menu", AppRouteKind.Browser),
        new("/import", AppRouteKind.Browser),
        new("/import/status/{JobId}", AppRouteKind.Browser),
        new("/import/draft/{DraftId}", AppRouteKind.Browser),
        new("/shopping/markets", AppRouteKind.Browser),
        new("/shopping/pantry", AppRouteKind.Browser),
        new("/shopping/receipt", AppRouteKind.Browser),
        new("/diary/report", AppRouteKind.Browser),
        new("/eating-out", AppRouteKind.Browser),
        new("/eating-out/menu", AppRouteKind.Browser),
        new("/eating-out/menu/draft/{DraftId}", AppRouteKind.Browser),
        new("/eating-out/restaurants", AppRouteKind.Browser),
        new("/eating-out/restaurants/{Id}", AppRouteKind.Browser),
        new("/profile", AppRouteKind.Browser),
        new("/profile/person/{Id}", AppRouteKind.Browser),
        new("/profile/group/{Id}", AppRouteKind.Browser),
        new("/profile/groups", AppRouteKind.Browser),
        new("/profile/households", AppRouteKind.Browser),
        new("/profile/areas", AppRouteKind.Browser),
        new("/profile/reminders", AppRouteKind.Browser),
        new("/profile/language", AppRouteKind.Browser),
        new("/sign-in", AppRouteKind.Browser),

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
                AppRouteKind.Browser => FrameAction.OpenBrowser,
                _ => FrameAction.OpenBrowser,
            };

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
