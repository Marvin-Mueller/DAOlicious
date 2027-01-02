using System.Globalization;
using System.Text.Encodings.Web;
using System.Web;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Recipes;

/// <summary>Order of the recipe list.</summary>
public enum RecipeSort
{
    /// <summary>
    /// Best fit first: search relevance, then <see cref="RecipeListItem.PickOrder"/>, then what the party
    /// probably likes (docs/features/learned-taste.md), then title.
    /// </summary>
    Fit = 0,

    /// <summary>Alphabetical by title.</summary>
    Title = 1,

    /// <summary>Quickest first; recipes without a time last.</summary>
    Time = 2,

    /// <summary>Most recently added first.</summary>
    Newest = 3,

    /// <summary>
    /// "Most stars" (docs/features/rating.md): what everyone of the party gave 4 or 5 stars first, then by the
    /// party's lowest and mean stars, unrated recipes last in the default order.
    /// </summary>
    Stars = 4,

    /// <summary>In season first (stored masks, ADR 0039), then as by fit; offered only when a recipe has a season.</summary>
    Season = 5,
}

/// <summary>
/// What the recipe list shows, read from and written to the URL, so every state can be
/// bookmarked, shared and restored with "back" (search, filters, order).
/// </summary>
/// <param name="Query">Search text as typed; null when empty.</param>
/// <param name="ShowRed">Also show recipes that do not fit (the "Alle" segment).</param>
/// <param name="MaxMinutes">Only recipes ready within this many minutes.</param>
/// <param name="OnlyFavorites">Only recipes marked with the heart.</param>
/// <param name="Sort">Order of the list.</param>
/// <param name="Category">Only recipes in this category (fixed key or own word).</param>
/// <param name="Diet">Only recipes that fit this diet as written (no meat for vegetarian, …).</param>
/// <param name="OnlyTriedByAll">Only recipes everyone of the party answered "Tolerated it?" with yes.</param>
/// <param name="OnlyLiked">Only recipes without anything a person of the party does not like (tastes, ADR 0006).</param>
/// <param name="OnlyInSeason">Only recipes whose main ingredients are fresh this month (stored masks, ADR 0039).</param>
/// <param name="FromPantry">"Cook with what I have": only recipes the pantry covers in part, fewest missing first (docs/features/pantry.md).</param>
/// <param name="Have">Words typed under "Ich habe noch" (docs/features/leftovers.md); null or empty = off. See <c>RecipeListView.Have.cs</c>.</param>
public sealed partial record RecipeListView(
    string? Query = null,
    bool ShowRed = false,
    int? MaxMinutes = null,
    bool OnlyFavorites = false,
    RecipeSort Sort = RecipeSort.Fit,
    string? Category = null,
    Diet? Diet = null,
    bool OnlyLiked = false,
    bool OnlyTriedByAll = false,
    bool OnlyInSeason = false,
    bool FromPantry = false,
    IReadOnlyList<string>? Have = null)
{
    /// <summary>Diets offered in the filter sheet with their URL value and text key.</summary>
    public static readonly IReadOnlyList<(Diet Diet, string Value, TextRef Label)> DietOptions =
    [
        (Domain.Diet.Pescetarian, "pescetarisch", new TextRef("Diet.Pescetarian")),
        (Domain.Diet.Vegetarian, "vegetarisch", new TextRef("Diet.Vegetarian")),
        (Domain.Diet.Vegan, "vegan", new TextRef("Diet.Vegan")),
    ];

    /// <summary>Text key of the chosen diet; null without a diet filter.</summary>
    public TextRef? DietLabel => DietOptions.Where(o => o.Diet == Diet).Select(o => o.Label).FirstOrDefault();

    /// <summary>Longest search text that is used; the rest is ignored.</summary>
    public const int MaxQueryLength = 80;

    /// <summary>Query parameter of <see cref="FromPantry"/>.</summary>
    public const string PantryParam = "pantry";

    /// <summary>Time limits offered in the filter sheet.</summary>
    public static readonly IReadOnlyList<int> TimeOptions = [30, 60];

    /// <summary>Number of active filters besides the search and the verdict segment (for the filter button).</summary>
    public int FilterCount =>
        (MaxMinutes is null ? 0 : 1) + (OnlyFavorites ? 1 : 0) + (Category is null ? 0 : 1) + (Diet is null ? 0 : 1) + (OnlyLiked ? 1 : 0) + (OnlyTriedByAll ? 1 : 0)
        + (OnlyInSeason ? 1 : 0) + (FromPantry ? 1 : 0) + HaveWords.Count;

    /// <summary>The same view without filters and with the default order (search and segment stay).</summary>
    public RecipeListView WithoutFilters() =>
        this with { MaxMinutes = null, OnlyFavorites = false, Category = null, Diet = null, OnlyLiked = false, OnlyTriedByAll = false, OnlyInSeason = false, FromPantry = false, Have = null, Sort = RecipeSort.Fit };

    /// <summary>true when a search text is set.</summary>
    public bool HasQuery => !string.IsNullOrWhiteSpace(Query);

    /// <summary>Reads the view from query parameters; unknown or invalid values fall back to the default.</summary>
    /// <param name="valuesOf">The values of a parameter, empty or null when the address has none.</param>
    public static RecipeListView From(Func<string, IEnumerable<string?>?> valuesOf)
    {
        ArgumentNullException.ThrowIfNull(valuesOf);
        string One(string name)
        {
            return string.Join(',', valuesOf(name) ?? []);
        }

        var text = One("q").Trim();
        if (text.Length > MaxQueryLength)
        {
            text = text[..MaxQueryLength];
        }

        int? minutes = int.TryParse(One("time"), NumberStyles.None, CultureInfo.InvariantCulture, out var m) && m is > 0 and <= 600
            ? m
            : null;
        var sort = One("sort") switch
        {
            "az" => RecipeSort.Title,
            "zeit" => RecipeSort.Time,
            "neu" => RecipeSort.Newest,
            "sterne" => RecipeSort.Stars,
            "saison" => RecipeSort.Season,
            _ => RecipeSort.Fit,
        };
        var category = One("category").Trim();
        var diet = One("diet");

        return new RecipeListView(
            text.Length == 0 ? null : text,
            One("showRed") == "true",
            minutes,
            One("favorites") == "1",
            sort,
            category.Length is 0 or > RecipeTags.MaxLength ? null : category,
            DietOptions.Where(o => o.Value == diet).Select(o => (Diet?)o.Diet).FirstOrDefault(),
            One("liked") == "1",
            One("tolerated") == "1",
            One("season") == "1",
            One(PantryParam) == "1",
            ReadHave(valuesOf(HaveParam) ?? []));
    }

    /// <summary>Reads the view from an address like the one <see cref="Url"/> writes.</summary>
    /// <param name="address">Path with an optional query.</param>
    public static RecipeListView FromAddress(string address)
    {
        ArgumentNullException.ThrowIfNull(address);
        var start = address.IndexOf('?', StringComparison.Ordinal);
        var query = HttpUtility.ParseQueryString(start < 0 ? "" : address[(start + 1)..].Split('#')[0]);
        return From(query.GetValues);
    }

    /// <summary>Where the recipe list lives; "/" is the start page "Today".</summary>
    public const string Page = "/recipes";

    /// <summary>URL of this view (only non-default values appear).</summary>
    /// <param name="path">The page: the recipe list, or one of the app's sheets about it.</param>
#pragma warning disable CA1055 // relative URL for href attributes and redirects
    public string Url(string path = Page)
    {
        var parameters = new Dictionary<string, string?>(StringComparer.Ordinal);
        if (HasQuery)
        {
            parameters["q"] = Query;
        }

        if (ShowRed)
        {
            parameters["showRed"] = "true";
        }

        if (MaxMinutes is { } minutes)
        {
            parameters["time"] = minutes.ToString(CultureInfo.InvariantCulture);
        }

        if (OnlyFavorites)
        {
            parameters["favorites"] = "1";
        }

        if (OnlyLiked)
        {
            parameters["liked"] = "1";
        }

        if (OnlyTriedByAll)
        {
            parameters["tolerated"] = "1";
        }

        if (OnlyInSeason)
        {
            parameters["season"] = "1";
        }

        if (FromPantry)
        {
            parameters[PantryParam] = "1";
        }

        if (Category is not null)
        {
            parameters["category"] = Category;
        }

        if (DietValue is { } diet)
        {
            parameters["diet"] = diet;
        }

        if (SortValue is { } sort)
        {
            parameters["sort"] = sort;
        }

        IEnumerable<(string Name, string? Value)> all =
            [.. parameters.Select(p => (p.Key, p.Value)), .. HaveWords.Select(word => (HaveParam, (string?)word))];
        var query = string.Join('&', all.Select(p => $"{p.Name}={UrlEncoder.Default.Encode(p.Value ?? "")}"));
        return query.Length == 0 ? path : $"{path}?{query}";
    }
#pragma warning restore CA1055

    /// <summary>The <c>ernaehrung</c> parameter value; null without a diet filter.</summary>
    public string? DietValue => DietOptions.Where(o => o.Diet == Diet).Select(o => o.Value).FirstOrDefault();

    /// <summary>
    /// True when the recipe fits the diet as written. Older rows without traits do not
    /// count as fitting: better one recipe too few than meat in a vegetarian list.
    /// </summary>
    public static bool Fits(RecipeListItem recipe, Diet? diet) =>
        diet is not { } d || (recipe?.Traits is { } traits && (traits & DietRules.Excludes(d)) == FoodTraits.None);

    /// <summary>
    /// What the people of the party do not like in the recipe, one note per person and dislike.
    /// Only compares their words with the canonical names stored at import and the ingredient
    /// items translated at import (ADR 0006): no lookup, never part of the verdict.
    /// </summary>
    public static IReadOnlyList<TasteNote> Tastes(RecipeListItem recipe, IReadOnlyList<PersonProfile>? people) =>
        people is null || recipe?.CanonicalNames is not { Count: > 0 } names || !people.Any(p => p.Dislikes is { Count: > 0 })
            ? []
            : TasteRule.Find(people, names, recipe.TranslatedNames);

    /// <summary>
    /// The taste notes a list row shows: the dislikes (<see cref="Tastes"/>), then one hot note per
    /// person of the party who likes it mild when the ingest stamped a line of the recipe hot
    /// (docs/features/kids.md point 4). Only reads the stamp; never part of the verdict or the
    /// "liked by everyone" filter, since a mild portion can be set aside before seasoning.
    /// </summary>
    public static IReadOnlyList<TasteNote> Notes(RecipeListItem recipe, IReadOnlyList<PersonProfile>? people) =>
        recipe is not { Hot: true } || people is null
            ? Tastes(recipe, people)
            : [.. Tastes(recipe, people), .. people.Where(p => p.LikesMild()).Select(p => new TasteNote(p.Name, "", "", Hot: true))];

    /// <summary>The <c>sort</c> parameter value; null for the default order.</summary>
    public string? SortValue => Sort switch
    {
        RecipeSort.Title => "az",
        RecipeSort.Time => "zeit",
        RecipeSort.Newest => "neu",
        RecipeSort.Stars => "sterne",
        RecipeSort.Season => "saison",
        RecipeSort.Fit or _ => null,
    };

    /// <summary>Ingredients and translations, plus the household's own note and categories.</summary>
    private static IEnumerable<string> SearchTerms(RecipeListItem recipe, IReadOnlyDictionary<string, RecipeExtras> extras)
    {
        var own = extras.GetValueOrDefault(recipe.Id);
        return [.. recipe.Ingredients ?? [], .. own?.Tags ?? [], .. own?.Note is { } note ? [note] : Array.Empty<string>()];
    }

    /// <summary>
    /// Applies search, filters and order to the evaluated list. Cheap and deterministic:
    /// a comparison per recipe over stored fields (ADR 0001, ADR 0012).
    /// </summary>
    /// <param name="recipes">The evaluated list.</param>
    /// <param name="extras">The household's own favourites, notes, categories and answers.</param>
    /// <param name="people">The party, for <see cref="OnlyLiked"/> and <see cref="OnlyTriedByAll"/>; null ignores tastes and keeps nothing under "tolerated by everyone".</param>
    /// <param name="month">Month (1 to 12) for <see cref="OnlyInSeason"/>; null keeps nothing under "in season".</param>
    /// <param name="pantry">The household's pantry for <see cref="FromPantry"/>; null or empty keeps nothing under it.</param>
    /// <param name="taste">
    /// What the party likes, for the orders that follow it (<see cref="FollowsTaste"/>): among recipes that
    /// match the search and suit equally well, liked ones first and disliked ones last. Never across verdicts.
    /// </param>
    public IReadOnlyList<RecipeListItem> Apply(
        IEnumerable<RecipeListItem> recipes,
        IReadOnlyDictionary<string, RecipeExtras> extras,
        IReadOnlyList<PersonProfile>? people = null,
        int? month = null,
        IReadOnlyList<PantryItem>? pantry = null,
        LearnedTaste? taste = null)
    {
        var hits = Hits(recipes, extras, people, month, pantry);
        var titles = StringComparer.Create(CultureInfo.InvariantCulture, CompareOptions.IgnoreCase);
        var ordered = Sort switch
        {
            RecipeSort.Title => hits.OrderBy(x => x.Recipe.Title, titles),
            RecipeSort.Time => hits
                .OrderBy(x => x.Recipe.TotalTimeMinutes is null)
                .ThenBy(x => x.Recipe.TotalTimeMinutes)
                .ThenBy(x => x.Recipe.PickOrder),
            RecipeSort.Newest => hits.OrderByDescending(x => x.Recipe.AddedAt, StringComparer.Ordinal),
            // The stars as given, not what was learned from them; then as by fit.
            RecipeSort.Stars => hits.OrderBy(x => Stars(x.Recipe).Group).ThenByDescending(x => Stars(x.Recipe).Lowest)
                .ThenByDescending(x => Stars(x.Recipe).Mean).ThenByDescending(x => x.Score).ThenBy(x => x.Recipe.PickOrder),
            // In season first, then as by fit; without a month nothing counts as in season.
            RecipeSort.Season => hits.OrderByDescending(x => month is { } m && x.Recipe.Season?.InSeason(m) == true)
                .ThenByDescending(x => x.Score).ThenBy(x => x.Recipe.PickOrder).ThenBy(x => Liking(x.Recipe)),
            // Typed words: the recipes that use most of them first, then fewest missing, then the
            // traffic light (docs/features/leftovers.md point 2); Red is already filtered out for the party.
            RecipeSort.Fit or _ when HasHave => hits.OrderByDescending(x => x.Score).ThenByDescending(x => x.Home.Covered.Count)
                .ThenBy(x => x.Home.Missing.Count).ThenBy(x => x.Recipe.PickOrder).ThenBy(x => Liking(x.Recipe)),
            // The traffic light first as everywhere, then what is missing least (docs/features/pantry.md point 6).
            RecipeSort.Fit or _ when FromPantry => hits.OrderByDescending(x => x.Score).ThenBy(x => x.Recipe.PickOrder)
                .ThenBy(x => x.Home.Missing.Count).ThenByDescending(x => x.Home.Covered.Count).ThenBy(x => Liking(x.Recipe)),
            RecipeSort.Fit or _ => hits.OrderByDescending(x => x.Score).ThenBy(x => x.Recipe.PickOrder).ThenBy(x => Liking(x.Recipe)),
        };

        return [.. ordered.ThenBy(x => x.Recipe.Title, titles).Select(x => x.Recipe)];

        RatingSummary Stars(RecipeListItem recipe)
        {
            return RatingSummary.For(extras.GetValueOrDefault(recipe.Id)?.Ratings, people);
        }

        TasteStep Liking(RecipeListItem recipe)
        {
            return taste?.For(TasteDish.Of(recipe, extras.GetValueOrDefault(recipe.Id))) ?? TasteStep.Open;
        }
    }

    /// <summary>Whether this view's order follows the learned taste, so the caller only learns it then.</summary>
    public bool FollowsTaste => Sort is RecipeSort.Fit or RecipeSort.Season;

    /// <summary>
    /// How many recipes <see cref="Apply"/> would show, without ordering them (the filter sheet's
    /// counts, docs/features/filter-counts.md). Same rule, same arguments.
    /// </summary>
    public int Count(
        IEnumerable<RecipeListItem> recipes,
        IReadOnlyDictionary<string, RecipeExtras> extras,
        IReadOnlyList<PersonProfile>? people = null,
        int? month = null,
        IReadOnlyList<PantryItem>? pantry = null) =>
        Hits(recipes, extras, people, month, pantry).Count();

    /// <summary>The recipes that pass search and filters, with their search score and what of them is at home.</summary>
    private IEnumerable<(RecipeListItem Recipe, int Score, PantryMatch Home)> Hits(
        IEnumerable<RecipeListItem> recipes,
        IReadOnlyDictionary<string, RecipeExtras> extras,
        IReadOnlyList<PersonProfile>? people,
        int? month,
        IReadOnlyList<PantryItem>? pantry)
    {
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(extras);
        var search = RecipeSearch.Parse(Query);

        return recipes
            .Where(r => (!OnlyFavorites || (extras.TryGetValue(r.Id, out var e) && e.Favorite))
                && (MaxMinutes is null || r.TotalTimeMinutes <= MaxMinutes)
                && Fits(r, Diet)
                && (!OnlyTriedByAll || RecipeTriedList.ByEveryone(extras.GetValueOrDefault(r.Id), people))
                && (!OnlyLiked || Tastes(r, people).Count == 0)
                && (!OnlyInSeason || (month is { } m && r.Season?.InSeason(m) == true))
                && (Category is null || RecipeTags.Has(RecipeTags.Effective(r.Tags, extras.GetValueOrDefault(r.Id)), Category)))
            .Select(r => (Recipe: r, Score: search.Score(r.Title, SearchTerms(r, extras)), Home: AtHome(r, pantry)))
            .Where(x => x.Score > 0 && (!(FromPantry || HasHave) || x.Home.Counts));
    }

}
