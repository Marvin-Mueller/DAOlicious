using System.Text.Json;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.News;

/// <summary>
/// One step of a tour: the element marked <c>data-tour="<see cref="Target"/>"</c> gets a
/// spotlight and a short text. <see cref="Path"/> is the page the step belongs to (null:
/// whatever page the tour is on). A step whose element is missing is skipped.
/// </summary>
public sealed record TourStep(string Target, TextRef Title, TextRef Text, string? Path = null);

/// <summary>A short guided tour. Started by a link to <see cref="StartPath"/> with <c>?tour=id</c>.</summary>
public sealed record Tour(string Id, string StartPath, TextRef Name, IReadOnlyList<TourStep> Steps)
{
    /// <summary>Link that starts the tour (js/tour.js picks up the query and removes it).</summary>
    public string Href => $"{StartPath}?tour={Id}";
}

/// <summary>
/// Every tour of the app. Feature tours are linked from changelog entries with
/// <c>&lt;!-- tour:id --&gt;</c> (read from Locales/changelog/de.md) and shown on "News";
/// "start" shows the app as a whole.
/// Keep tours short (2 to 5 steps), one idea per step. Adding a tour: steps here, texts
/// in every Locales file, <c>data-tour</c> on the target elements (docs/design/README.md).
/// </summary>
public static class Tours
{
    /// <summary>How the app works in five steps, offered in the help.</summary>
    public static readonly Tour Start = new("start", "/", new TextRef("Tour.Start.Name"),
    [
        new("audience", new TextRef("Tour.Audience.Title"), new TextRef("Tour.Audience.Text"), "/"),
        new("filter-sheet", new TextRef("Tour.Filter.Title"), new TextRef("Tour.Filter.Text"), "/recipes"),
        new("verdict", new TextRef("Tour.Verdict.Title"), new TextRef("Tour.Verdict.Text"), "/recipes"),
        new("scan-any", new TextRef("Tour.Import.Title"), new TextRef("Tour.Import.Text"), "/recipes"),
        new("nav-settings", new TextRef("Tour.Settings.Title"), new TextRef("Tour.Settings.Text"), "/"),
    ]);

    /// <summary>"Today for", guests and groups.</summary>
    public static readonly Tour Audience = new("heute-fuer", "/", new TextRef("Tour.Audience.Name"),
    [
        new("audience", new TextRef("Tour.Audience.Title"), new TextRef("Tour.Audience.Text"), "/"),
        new("guest", new TextRef("Tour.Guest.Title"), new TextRef("Tour.Guest.Text"), "/"),
        new("nav-settings", new TextRef("Tour.Groups.Title"), new TextRef("Tour.Groups.Text"), "/"),
    ]);

    /// <summary>Shopping list: from the recipe to the supermarket.</summary>
    public static readonly Tour Shopping = new("einkauf", "/shopping", new TextRef("Tour.Shopping.Name"),
    [
        new("nav-shopping", new TextRef("Tour.Shopping.Title"), new TextRef("Tour.Shopping.Text"), "/shopping"),
        new("shop-add", new TextRef("Tour.ShopAdd.Title"), new TextRef("Tour.ShopAdd.Text"), "/shopping"),
        new("shop-share", new TextRef("Tour.ShopShare.Title"), new TextRef("Tour.ShopShare.Text"), "/shopping"),
    ]);

    /// <summary>Week plan: plan meals for their party, then shop the week in one tap.</summary>
    public static readonly Tour Plan = new("woche", "/week", new TextRef("Tour.Plan.Name"),
    [
        new("nav-plan", new TextRef("Tour.Plan.Title"), new TextRef("Tour.Plan.Text"), "/week"),
        new("plan-dinner", new TextRef("Tour.PlanAdd.Title"), new TextRef("Tour.PlanAdd.Text"), "/week"),
        new("plan-shop", new TextRef("Tour.PlanShop.Title"), new TextRef("Tour.PlanShop.Text"), "/week"),
    ]);

    /// <summary>Diary: logging in two taps, the report for the doctor.</summary>
    public static readonly Tour Diary = new("tagebuch", "/diary", new TextRef("Tour.Diary.Name"),
    [
        new("diary-title", new TextRef("Tour.Diary.Title"), new TextRef("Tour.Diary.Text"), "/diary"),
        new("diary-add", new TextRef("Tour.DiaryAdd.Title"), new TextRef("Tour.DiaryAdd.Text"), "/diary"),
        new("diary-meal", new TextRef("Tour.DiaryMeal.Title"), new TextRef("Tour.DiaryMeal.Text"), "/diary"),
        new("diary-report", new TextRef("Tour.DiaryReport.Title"), new TextRef("Tour.DiaryReport.Text"), "/diary"),
    ]);

    /// <summary>Eating out: the restaurant's language, then the kitchen card itself.</summary>
    public static readonly Tour EatingOut = new("auswaerts", "/eating-out", new TextRef("Tour.EatingOut.Name"),
    [
        new("eat-title", new TextRef("Tour.EatingOutTab.Title"), new TextRef("Tour.EatingOutTab.Text"), "/eating-out"),
        new("kitchen-card-language", new TextRef("Tour.KitchenCardLanguage.Title"), new TextRef("Tour.KitchenCardLanguage.Text"), "/eating-out"),
        new("kitchen-card", new TextRef("Tour.KitchenCard.Title"), new TextRef("Tour.KitchenCard.Text"), "/eating-out"),
    ]);

    /// <summary>All tours.</summary>
    public static IReadOnlyList<Tour> All { get; } = [Start, Audience, Shopping, Plan, Diary, EatingOut];

    /// <summary>The tour with this id, or null.</summary>
    public static Tour? Find(string? id) => All.FirstOrDefault(t => t.Id == id);

    /// <summary>At most this many changes go into one "What's new" tour; the rest is one tap away under "All news".</summary>
    public const int MaxNewsItems = 6;

    /// <summary>Tour id of a change's own one-step tour (its <see cref="ChangeSpot"/>).</summary>
    public static string SpotId(ChangeEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return $"n-{entry.Key}";
    }

    /// <summary>
    /// Link that walks through the changes the person has not seen yet (<c>?tour=a,b&amp;new=1</c>):
    /// a change with a tour adds that tour, one with a spot a single step with its own title
    /// and text. New features first, at most <see cref="MaxNewsItems"/>, grouped by page so
    /// the tour does not jump back and forth. Every step also links to all news. Null when
    /// no change has a tour or spot.
    /// </summary>
    public static string? NewsHref(IEnumerable<ChangeEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        List<(string Id, string Path)> items = [.. entries
            .OrderBy(e => e.Kind)
            .Select(NewsStop)
            .OfType<(string Id, string Path)>()
            .DistinctBy(x => x.Id)
            .Take(MaxNewsItems)
            .GroupBy(x => x.Path)
            .SelectMany(g => g)];
        if (items is not [var first, ..])
        {
            return null;
        }

        // "/recipe/*": start on the list, js/tour.js opens the first recipe from there.
        var start = first.Path.EndsWith("/*", StringComparison.Ordinal) ? Recipes.RecipeListView.Page : first.Path;
        return $"{start}?tour={string.Join(',', items.Select(x => x.Id))}&new=1";
    }

    /// <summary>Where a change starts in a "What's new" tour: its own tour, else its spot.</summary>
    private static (string Id, string Path)? NewsStop(ChangeEntry e)
    {
        if (Find(e.Tour) is { } tour)
        {
            return (tour.Id, tour.StartPath);
        }

        return e.Spot is { } spot ? (SpotId(e), spot.Path) : null;
    }

    /// <summary>
    /// Tours and button labels in the reader's language, as JSON for js/tour.js. Rendered
    /// into the layout (a few KB: the feature tours plus the one-step news tours the page's
    /// <c>?tour=</c> asks for), so a tour starts without another request.
    /// </summary>
    public static string Json(Texts t, string? requested = null)
    {
        ArgumentNullException.ThrowIfNull(t);
        var wanted = (requested ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.Ordinal);
        var payload = new
        {
            labels = new
            {
                next = t["Tour.Next"],
                done = t["Tour.Done"],
                skip = t["Tour.Skip"],
                step = t["Tour.Step"],
                news = t["News.All"],
            },
            tours = All
                .Select(tour => (tour.Id, Steps: tour.Steps.Select(s => new TourStepJson(s.Path, s.Target, t.Text(s.Title), t.Text(s.Text), Page: false)).ToList()))
                .Concat(SpotSteps(t, wanted))
                .ToDictionary(x => x.Id, x => x.Steps),
        };

        // Default encoder escapes <, > and & (safe inside a <script> element).
        return JsonSerializer.Serialize(payload);
    }

    /// <summary>
    /// One-step tours of the changes with a spot, in the reader's language: only those the
    /// page's <c>?tour=</c> asks for, so the JSON stays small. js/tour.js keeps the steps of
    /// a running tour in sessionStorage, so later pages without the query still have them.
    /// "page": when the target is missing (e.g. empty list) the step points at the page
    /// title instead.
    /// </summary>
    private static IEnumerable<(string Id, List<TourStepJson> Steps)> SpotSteps(Texts t, HashSet<string> wanted) =>
        wanted.Count == 0 ? [] : NewsCatalog.Shared.Versions(t.Language)
            .SelectMany(v => v.Entries)
            .Where(e => e is { Spot: not null, Tour: null } && e.Key.Length > 0 && wanted.Contains(SpotId(e)))
            .DistinctBy(SpotId)
            .Select(e => (SpotId(e), new List<TourStepJson> { new(e.Spot!.Path, e.Spot.Target, e.Title ?? "", e.Text, Page: true) }));

    private sealed record TourStepJson(
        [property: System.Text.Json.Serialization.JsonPropertyName("path")] string? Path,
        [property: System.Text.Json.Serialization.JsonPropertyName("target")] string? Target,
        [property: System.Text.Json.Serialization.JsonPropertyName("title")] string Title,
        [property: System.Text.Json.Serialization.JsonPropertyName("text")] string Text,
        [property: System.Text.Json.Serialization.JsonPropertyName("page")] bool Page);
}
