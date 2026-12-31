using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Guests;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.EatingOut;

/// <summary>What the host does with one line of a recipe.</summary>
/// <param name="From">The recipe's word for it ("Rahm").</param>
/// <param name="To">What to take instead, with its amount ("200 ml Laktosefreier Rahm"); null when there is no other product.</param>
/// <param name="CheckLabel">The food stays, but the product must be checked. Without it and without <paramref name="To"/> the line is left out.</param>
/// <param name="Product">What to look for when buying; null = no hint.</param>
/// <param name="IsUnsure">The line was hard to read, so the change may not be all.</param>
public sealed record HostChange(string From, string? To, bool CheckLabel, string? Product, bool IsUnsure = false);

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

    /// <summary>A guest of a meal answered for this household alone, so no link passes that on.</summary>
    public static bool MayBeShown(PersonProfile person)
    {
        ArgumentNullException.ThrowIfNull(person);
        return person.Guest is null;
    }

    /// <summary>
    /// The people a link is for, or null when one of them was deleted: an answer without their part
    /// would call things fine that may not be.
    /// </summary>
    public static IReadOnlyList<PersonProfile>? PeopleOf(HostGuideLink link, ProfileStore people)
    {
        ArgumentNullException.ThrowIfNull(link);
        ArgumentNullException.ThrowIfNull(people);
        var found = people.GetAll().Where(p => link.People.Contains(p.Id) && MayBeShown(p)).ToList();
        return found.Count < link.People.Count ? null : found;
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
            || OwnOf([p]).MeanFish);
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
        var own = OwnOf(people);
        var homemade = recipes.HomemadeLinks();
        var candidates = recipes.Query(new RecipeFilter(HideRed: true, Audience: party, Language: EveryLanguage))
            .Select(r => (Recipe: r, Extras: extras.GetValueOrDefault(r.Id)))
            .Where(c => c.Extras is not { DeletedAt: not null } and not { Book: not null } && IsOffered(c.Recipe)
                && !own.AreIn([c.Recipe.Title, .. c.Recipe.CanonicalNames ?? [], .. c.Recipe.TranslatedNames ?? []]))
            .Select(c => (c.Recipe, Favourite: c.Extras?.Favorite == true, Tags: RecipeTags.Effective(c.Recipe.Tags, c.Extras)))
            .Where(c => !c.Tags.Any(tag => NoDish.Contains(tag, StringComparer.OrdinalIgnoreCase)) || IsCourse(c.Tags))
            .OrderByDescending(c => c.Favourite)
            .ThenBy(c => c.Recipe.PickOrder)
            .ThenBy(c => WeekFill.Shuffle(seed, c.Recipe.Id))
            .ThenBy(c => c.Recipe.Id, StringComparer.Ordinal)
            .ToLookup(c => GuestMenu.CourseOf(c.Tags), c => c.Recipe.Id);

        return [.. Courses
            .Select(c => new HostCourse(c.Course,
                [.. candidates[c.Course].Select(id => DishOf(recipes.GetOriginal(id, t.Language.Content), people, party, own, homemade, t)).OfType<HostDish>().Take(c.Count)]))
            .Where(c => c.Dishes.Count > 0)];
    }

    private static bool IsOffered(RecipeListItem recipe) =>
        recipe.Verdict != Verdict.Red && !recipe.Uncertain && !recipe.HasLegacyFlags && SourceOf(recipe.SourceUrl) is not null;

    private static bool IsCourse(IReadOnlyList<string> tags) =>
        RecipeTags.Has(tags, "hauptgericht") || RecipeTags.Has(tags, "vorspeise") || RecipeTags.Has(tags, "dessert");

    /// <summary>
    /// Whether the stored text is what the source prints, without a line the household makes itself:
    /// the host cooks from the source and would take the bought one.
    /// </summary>
    internal static bool IsAsPrinted(RecipeDetail stored, IReadOnlyList<StoredHomemadeLink> homemade) =>
        OwnVersions.KeepsOriginal(stored.Origin)
        && !stored.Flags.Any(f => f.Via is not null)
        && !stored.Ingredients.Any(i => StoredHomemadeLink.Of(homemade, i.CanonicalName) is not null);

    /// <summary>The dish as its source prints it, or null when that text does not suit everybody.</summary>
    private static HostDish? DishOf(
        RecipeDetail? stored, IReadOnlyList<PersonProfile> people, IReadOnlyList<IntoleranceSettings> party,
        OwnWords own, IReadOnlyList<StoredHomemadeLink> homemade, Texts t)
    {
        if (stored is null || SourceOf(stored.SourceUrl) is not { } source || !IsAsPrinted(stored, homemade)
            || own.AreIn([stored.Title, .. stored.Ingredients.SelectMany(i => new[] { i.CanonicalName, i.RawText, i.Item }),
                .. stored.Flags.SelectMany(f => f.DisplayNames?.Values ?? [])])
            || (people.Any(p => p.LikesMild()) && stored.Ingredients.Any(i => i.Hot)))
        {
            return null;
        }

        var recipe = stored.EvaluatedFor(party);
        if (recipe.Verdict == Verdict.Red || recipe.HasLegacyFlags || recipe.GapFlags is { Count: > 0 }
            || recipe.Flags.Any(f => f.SuggestedSubstitution is { } swap && IsOwn(own, swap)))
        {
            return null;
        }

        var changes = ChangesOf(recipe, t);
        return changes.Count > MaxChanges ? null : new HostDish(recipe.Title, recipe.TotalTimeMinutes, source, changes);
    }

    /// <summary>
    /// Whether the page would tell the host to buy what stands in its own list: the substitute, or a
    /// product named for it.
    /// </summary>
    internal static bool IsOwn(OwnWords own, SubstitutionDto swap) =>
        own.AreIn([swap.GermanName ?? swap.ToDisplay, .. swap.ToDisplayNames?.Values ?? [], swap.Product, .. swap.ProductNames?.Values ?? []]);

    /// <summary>Everybody's own words, not tolerated and disliked alike.</summary>
    internal static OwnWords OwnOf(IEnumerable<PersonProfile> people, IReadOnlyDictionary<string, IReadOnlyList<string>>? translated = null) =>
        new(Words(people.SelectMany(p => new[] { p.Settings.NotTolerated, p.Dislikes })), translated);

    /// <summary>Every marked line, then every problem no line shows, so nothing goes unseen.</summary>
    internal static List<HostChange> ChangesOf(RecipeDetail recipe, Texts t)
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

    /// <summary>The recipe's web page, or null when it has none.</summary>
    internal static Uri? SourceOf(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" ? uri : null;
}
