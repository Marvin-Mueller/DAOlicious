using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Guests;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.EatingOut;

/// <summary>What the host does with one line of a recipe.</summary>
/// <param name="From">The recipe's word for it ("Rahm").</param>
/// <param name="To">What to take instead, with its amount ("200 ml Laktosefreier Rahm"); null when there is no other product.</param>
/// <param name="CheckLabel">The food stays, but the product must be checked. Without it and without <paramref name="To"/> the line is left out.</param>
/// <param name="Product">What to look for when buying; null = no hint.</param>
public sealed record HostChange(string From, string? To, bool CheckLabel, string? Product);

/// <summary>A dish the host can cook, by link to its source (never its text or photo).</summary>
public sealed record HostDish(string Title, int? Minutes, Uri Source, IReadOnlyList<HostChange> Changes)
{
    /// <summary>Name of the website the link leads to.</summary>
    public string Website => Source.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? Source.Host[4..] : Source.Host;
}

/// <summary>The dishes of one course.</summary>
public sealed record HostCourse(MenuCourse Course, IReadOnlyList<HostDish> Dishes);

/// <summary>
/// The dishes a host is offered (docs/features/host-guide.md). Runtime path: stored flags compared
/// with the settings of the people, no scoring and no network (ADR 0001).
/// </summary>
public static class HostGuide
{
    /// <summary>A dish with more changes than this is too much to ask of a host.</summary>
    public const int MaxChanges = 4;

    private static readonly (MenuCourse Course, int Count)[] Courses =
        [(MenuCourse.Main, 6), (MenuCourse.Starter, 3), (MenuCourse.Dessert, 3)];

    /// <summary>Tags of what is no dish of its own on an invitation.</summary>
    private static readonly string[] NoDish = ["fruehstueck", "beilage", "sauce", "backen", "snack", "getraenk"];

    /// <summary>
    /// The names translated at import in every language: an own word is found however the person typed
    /// it, whatever language the host reads in.
    /// </summary>
    private static readonly ContentLanguage EveryLanguage =
        new([.. UiLanguage.All.SelectMany(l => l.Content.Chain).Distinct(StringComparer.Ordinal)]);

    /// <summary>What a person may have typed for fish in general, in the languages of the app.</summary>
    private static readonly string[] Fish = ["fisch", "fish", "pescado"];

    /// <summary>What separates the foods of a list typed as one word.</summary>
    private static readonly string[] ListSeparators = [" und ", " and ", " y ", " oder ", " or ", " o ", ",", ";", "/", "&", "+"];

    private static readonly char[] NameSeparators = [' ', '-', '/', ',', '(', ')'];

    /// <summary>A guest of a meal answered for this household alone, so no link passes that on.</summary>
    public static bool MayBeShown(PersonProfile person)
    {
        ArgumentNullException.ThrowIfNull(person);
        return person.Guest is null;
    }

    /// <summary>
    /// Everybody's own words as one list. Never shortened: a word that is missing reads as fine.
    /// </summary>
    public static IReadOnlyList<string> Words(IEnumerable<IReadOnlyList<string>?> perPerson)
    {
        ArgumentNullException.ThrowIfNull(perPerson);
        return [.. perPerson.SelectMany(words => words ?? []).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>
    /// What the card asks a restaurant, as keys of the advice for the host. A question about a food is
    /// harmless, advice on how to buy it is not: without fish on the table there is no tip for fish.
    /// </summary>
    public static IReadOnlyList<string> Tips(IReadOnlyList<PersonProfile> people)
    {
        ArgumentNullException.ThrowIfNull(people);
        var noFish = people.Any(p => p.Settings.EffectiveAvoid.HasFlag(FoodTraits.Fish)
            || Words([p.Settings.NotTolerated, p.Dislikes]).Any(NamesFish));
        return [.. AllergyCard.Compose(people.Select(p => p.Settings))
            .Where(i => i.Kind == CardItemKind.Ask && !(noFish && i.Key == AllergyCard.AskFishFresh))
            .Select(i => i.Key)];
    }

    /// <summary>
    /// Main dishes, starters and desserts everybody can eat: favourites first, then Green before
    /// Yellow. Stricter than the household's own lists, because a stranger to its rules cooks from
    /// the source: nothing with a line no list knows, nothing disliked or too hot for someone, and
    /// nothing that only suits because the household makes an ingredient itself or changed the text.
    /// </summary>
    /// <param name="recipes">The household's recipes.</param>
    /// <param name="extras">Favourites, own categories, deleted and cookbook recipes.</param>
    /// <param name="people">The people the host cooks for.</param>
    /// <param name="t">Texts in the host's language.</param>
    /// <param name="seed">Keeps the choice the same for every view of one link.</param>
    public static IReadOnlyList<HostCourse> Dishes(
        IRecipeQuery recipes, IReadOnlyDictionary<string, RecipeExtras> extras, IReadOnlyList<PersonProfile> people, Texts t, string seed)
    {
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(extras);
        ArgumentNullException.ThrowIfNull(people);
        ArgumentNullException.ThrowIfNull(t);
        IReadOnlyList<IntoleranceSettings> party = [.. people.Select(p => p.Settings)];
        // The verdict and the taste notes find a word in another language only as a whole name.
        var own = Words(people.SelectMany(p => new[] { p.Settings.NotTolerated, p.Dislikes }));
        var homemade = recipes.HomemadeLinks();
        var candidates = recipes.Query(new RecipeFilter(HideRed: true, Audience: party, Language: EveryLanguage))
            .Select(r => (Recipe: r, Extras: extras.GetValueOrDefault(r.Id)))
            .Where(c => c.Extras is not { DeletedAt: not null } and not { Book: not null } && IsOffered(c.Recipe)
                && RecipeListView.Notes(c.Recipe, people).Count == 0 && !NamesAny(c.Recipe, own))
            .Select(c => (c.Recipe, Favourite: c.Extras?.Favorite == true, Tags: RecipeTags.Effective(c.Recipe.Tags, c.Extras)))
            .Where(c => !c.Tags.Any(tag => NoDish.Contains(tag, StringComparer.OrdinalIgnoreCase)) || IsCourse(c.Tags))
            .OrderByDescending(c => c.Favourite)
            .ThenBy(c => c.Recipe.PickOrder)
            .ThenBy(c => WeekFill.Shuffle(seed, c.Recipe.Id))
            .ThenBy(c => c.Recipe.Id, StringComparer.Ordinal)
            .ToLookup(c => GuestMenu.CourseOf(c.Tags), c => c.Recipe.Id);

        return [.. Courses
            .Select(c => new HostCourse(c.Course,
                [.. candidates[c.Course].Select(id => DishOf(recipes.GetOriginal(id, t.Language.Content), people, party, homemade, t)).OfType<HostDish>().Take(c.Count)]))
            .Where(c => c.Dishes.Count > 0)];
    }

    /// <summary>
    /// Whether an own word means fish as such: "Fische", or a list with it ("Fisch und Meeresfrüchte").
    /// "Geräucherter Fisch" or "fish sauce" do not: that person still eats fresh fish.
    /// </summary>
    private static bool NamesFish(string words) =>
        words.Split(ListSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(part => Fish.Any(fish => TasteRule.MatchesTranslated(part, fish)));

    /// <summary>
    /// Whether one of the words stands in a translated name, alone or as a part of it ("rice" in
    /// "basmati rice"). Wider than <see cref="TasteRule.MatchesTranslated"/>, which the household's own
    /// lists use: here a dish too few does no harm, and a dish with a food from the host's list does.
    /// </summary>
    private static bool NamesAny(RecipeListItem recipe, IReadOnlyList<string> words) =>
        words.Count > 0 && (recipe.TranslatedNames ?? []).Select(Parts).Any(name => words.Any(word => HasRun(name, Parts(word))));

    private static string[] Parts(string name) => name.Split(NameSeparators, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Whether the parts of a word stand in the name side by side, each in singular or plural.</summary>
    private static bool HasRun(string[] name, string[] word) =>
        word.Length > 0 && Enumerable.Range(0, Math.Max(0, name.Length - word.Length + 1))
            .Any(start => word.Index().All(part =>
                TasteRule.SameWord(part.Item, name[start + part.Index]) || TasteRule.MatchesTranslated(part.Item, name[start + part.Index])));

    private static bool IsOffered(RecipeListItem recipe) =>
        recipe.Verdict != Verdict.Red && !recipe.Uncertain && !recipe.HasLegacyFlags && SourceOf(recipe.SourceUrl) is not null;

    private static bool IsCourse(IReadOnlyList<string> tags) =>
        RecipeTags.Has(tags, "hauptgericht") || RecipeTags.Has(tags, "vorspeise") || RecipeTags.Has(tags, "dessert");

    /// <summary>The dish as its source prints it, or null when that text does not suit everybody.</summary>
    private static HostDish? DishOf(
        RecipeDetail? stored, IReadOnlyList<PersonProfile> people, IReadOnlyList<IntoleranceSettings> party,
        IReadOnlyList<StoredHomemadeLink> homemade, Texts t)
    {
        if (stored is null || SourceOf(stored.SourceUrl) is not { } source || !OwnVersions.KeepsOriginal(stored.Origin)
            || stored.Flags.Any(f => f.Via is not null)
            || stored.Ingredients.Any(i => StoredHomemadeLink.Of(homemade, i.CanonicalName) is not null)
            || TasteRule.Find(people, stored.Ingredients.Select(i => i.CanonicalName)).Count > 0
            || (people.Any(p => p.LikesMild()) && stored.Ingredients.Any(i => i.Hot)))
        {
            return null;
        }

        var recipe = stored.EvaluatedFor(party);
        if (recipe.Verdict == Verdict.Red || recipe.HasLegacyFlags || recipe.GapFlags is { Count: > 0 })
        {
            return null;
        }

        var changes = ChangesOf(recipe, t);
        return changes.Count > MaxChanges ? null : new HostDish(recipe.Title, recipe.TotalTimeMinutes, source, changes);
    }

    /// <summary>Every marked line, then every problem no line shows, so nothing goes unseen.</summary>
    private static List<HostChange> ChangesOf(RecipeDetail recipe, Texts t)
    {
        var marks = IngredientMarks.Match(recipe.Ingredients, recipe.Flags);
        var adapted = AdaptedRecipe.For(recipe);
        return [.. marks.Index()
            .Where(m => m.Item is not null)
            .Select(m => Change(ShoppingList.NameOf(recipe.Ingredients[m.Index]), m.Item!, adapted?.LineAt(m.Index), t))
            .Concat(IngredientMarks.Unmarked(marks, recipe.Flags).Select(f => Change(f.DisplayName, f, line: null, t)))
            .Distinct()];
    }

    private static HostChange Change(string from, FlaggedIngredientDto flag, AdaptedLine? line, Texts t) => flag.SuggestedSubstitution switch
    {
        null => new HostChange(from, null, CheckLabel: false, null),
        { LabelCheck: true } check => new HostChange(from, null, CheckLabel: true, check.Product),
        var swap => new HostChange(from,
            (line is null ? swap.ToDisplay : string.Concat(line.Segments.Select(s => s.Substitute ?? s.Text)))
                + (t.SwapDetail(swap) is { } detail ? $" ({detail})" : ""),
            CheckLabel: false, swap.Product),
    };

    private static Uri? SourceOf(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" ? uri : null;
}
