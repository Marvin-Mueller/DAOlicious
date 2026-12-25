using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.EatingOut;

/// <summary>What the page answers about a food, a dish or a list the host has in mind.</summary>
/// <param name="Title">The food or dish it is about; null when its lines say it already.</param>
/// <param name="Verdict">Green = as it is, Yellow = with the changes or open points, Red = not this one.</param>
/// <param name="Changes">What to do about single lines; on Red the ones without a way out come without <see cref="HostChange.To"/>.</param>
/// <param name="Fresh">Foods that are only fine very fresh.</param>
/// <param name="Open">Lines nobody checked.</param>
/// <param name="Source">The dish's web page, or null.</param>
public sealed record HostAnswer(
    string? Title, Verdict Verdict, IReadOnlyList<HostChange> Changes, IReadOnlyList<string> Fresh, IReadOnlyList<string> Open, Uri? Source = null)
{
    /// <summary>Nothing to change, only lines nobody checked.</summary>
    public bool Unchecked => Verdict == Verdict.Yellow && Changes.Count == 0 && Open.Count > 0;
}

/// <summary>
/// "Does this suit?" on the host's page (docs/features/host-guide.md). A name is answered at once from
/// what the household's recipes store; a list is rated by the ingest first (<c>host_list</c>).
/// </summary>
public static class HostCheck
{
    /// <summary>Longest text that is accepted: a long recipe's list.</summary>
    public const int MaxText = 4000;

    /// <summary>Most lines that are accepted; the ingest refuses more (<c>host_list.MAX_LINES</c>).</summary>
    private const int MaxLines = 60;

    /// <summary>Longest text that can be the name of a food or a dish.</summary>
    public const int MaxName = 60;

    /// <summary>Dishes shown for one name.</summary>
    private const int MaxDishes = 3;

    /// <summary>Shorter text is in the title of nearly every dish.</summary>
    private const int MinTitleQuery = 4;

    /// <summary>
    /// Whether the text names one food or dish. Several lines, a comma or an amount make it a list:
    /// that one is parsed and rated line by line.
    /// </summary>
    public static bool IsName(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Length <= MaxName && !text.Any(c => c is '\n' or '\r' or ',' or ';' || char.IsDigit(c));
    }

    /// <summary>Whether the text is more than a recipe's ingredients. Such a text is refused, never cut.</summary>
    public static bool IsTooLong(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Length > MaxText || text.Split('\n').Count(line => !string.IsNullOrWhiteSpace(line)) > MaxLines;
    }

    /// <summary>
    /// The answer to a name: the food if the recipes know it, else dishes with that title. Empty when
    /// neither is known; a name alone never counts as fine, because nobody can see what is in it.
    /// </summary>
    public static IReadOnlyList<HostAnswer> ForName(
        string name, IIngredientCatalog catalog, IRecipeQuery recipes, IReadOnlyDictionary<string, RecipeExtras> extras,
        IReadOnlyList<PersonProfile> people, Texts t)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(extras);
        ArgumentNullException.ThrowIfNull(people);
        ArgumentNullException.ThrowIfNull(t);
        var deleted = extras.Where(e => e.Value.DeletedAt is not null).Select(e => e.Key).ToHashSet(StringComparer.Ordinal);
        var typed = name.Trim();
        // "Ei" is too short to search for, but exact.
        var food = typed.Length < IngredientCatalog.MinQueryLength
            ? IngredientCatalog.Named(catalog.Ingredients(deleted), typed, t.Language.Content)
            : catalog.FindIngredient(typed, t.Language.Content, deleted);
        return food is { } found && !IngredientCatalog.IsCollective(found) && found.Flag?.Gap is null
            ? [ForFood(found, people, t)]
            : DishesNamed(typed, recipes, extras, people, t);
    }

    /// <summary>The answer to a name from the stores of the request's household.</summary>
    public static IReadOnlyList<HostAnswer> ForName(string name, IServiceProvider services, IReadOnlyList<PersonProfile> people, Texts t)
    {
        ArgumentNullException.ThrowIfNull(services);
        return ForName(
            name, services.GetRequiredService<IIngredientCatalog>(), services.GetRequiredService<IRecipeQuery>(),
            services.GetRequiredService<RecipeExtrasStore>().GetAll(), people, t);
    }

    /// <summary>The answer to a list the ingest has rated.</summary>
    public static HostAnswer ForList(RecipeDetail list, IReadOnlyList<PersonProfile> people, Texts t)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(people);
        ArgumentNullException.ThrowIfNull(t);
        return Judge(list.Title.Length > 0 ? list.Title : null, list, people, t);
    }

    /// <summary>
    /// Whether the ingest may be asked about a name nothing else knows. Of several words it often
    /// knows only one ("Spaghetti" of "Spaghetti Carbonara") and would call the dish fine.
    /// </summary>
    public static bool IsSingleWord(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return !name.Trim().Any(char.IsWhiteSpace);
    }

    /// <summary>
    /// The answer to a single word the ingest has rated, or null when a list does not know it: then it
    /// may be a dish ("Lasagne"), and only its ingredients tell.
    /// </summary>
    public static HostAnswer? ForRatedName(RecipeDetail rated, IReadOnlyList<PersonProfile> people, Texts t)
    {
        ArgumentNullException.ThrowIfNull(rated);
        ArgumentNullException.ThrowIfNull(people);
        ArgumentNullException.ThrowIfNull(t);
        return rated.Ingredients is [var line] && !rated.Flags.Any(f => f.Gap is not null) ? AsFood(ShoppingList.NameOf(line), rated, people, t) : null;
    }

    /// <summary>One food as a list of one line.</summary>
    private static HostAnswer ForFood(IngredientInfo food, IReadOnlyList<PersonProfile> people, Texts t)
    {
        var line = new RecipeIngredientDto(food.DisplayName, food.CanonicalName, null, null, "Supporting");
        FlaggedIngredientDto[] flags = food.Flag is { } flag ? [flag with { CanonicalName = food.CanonicalName }] : [];
        return AsFood(food.DisplayName, new RecipeDetail("", food.DisplayName, "", Verdict.Green, HasUnfixableCore: false, [line], flags, [], HasLegacyFlags: food.LegacyOnly), people, t);
    }

    /// <summary>Without a way around it the answer is no: there is no dish left to cook.</summary>
    private static HostAnswer AsFood(string name, RecipeDetail rated, IReadOnlyList<PersonProfile> people, Texts t)
    {
        var answer = Judge(null, rated, people, t);
        return answer with
        {
            Title = answer.Changes.Count + answer.Fresh.Count + answer.Open.Count > 0 ? null : t["Ingredient.Title", name],
            Verdict = answer.Changes.Any(c => c is { To: null, CheckLabel: false }) ? Verdict.Red : answer.Verdict,
        };
    }

    private static IReadOnlyList<HostAnswer> DishesNamed(
        string name, IRecipeQuery recipes, IReadOnlyDictionary<string, RecipeExtras> extras, IReadOnlyList<PersonProfile> people, Texts t)
    {
        if (name.Length < MinTitleQuery)
        {
            return [];
        }

        var homemade = recipes.HomemadeLinks();
        return [.. recipes.Query(new RecipeFilter(HideRed: false, Audience: [.. people.Select(p => p.Settings)], Language: t.Language.Content))
            .Where(r => r.Title.Contains(name, StringComparison.CurrentCultureIgnoreCase)
                && extras.GetValueOrDefault(r.Id) is not { DeletedAt: not null } and not { Book: not null })
            .OrderBy(r => r.Verdict)
            .ThenBy(r => r.Title.Length)
            .ThenBy(r => r.Id, StringComparer.Ordinal)
            .Select(r => recipes.GetOriginal(r.Id, t.Language.Content))
            .OfType<RecipeDetail>()
            .Where(r => HostGuide.SourceOf(r.SourceUrl) is not null && HostGuide.IsAsPrinted(r, homemade))
            .Take(MaxDishes)
            .Select(r => Judge(r.Title, r, people, t) with { Source = HostGuide.SourceOf(r.SourceUrl) })
            .OrderBy(a => a.Verdict)];
    }

    /// <summary>
    /// The verdict as everywhere in the app, then what only this page adds: own words compared wider
    /// (<see cref="OwnWords"/>), and what must be very fresh, because a host does not know that.
    /// </summary>
    private static HostAnswer Judge(string? title, RecipeDetail stored, IReadOnlyList<PersonProfile> people, Texts t)
    {
        IReadOnlyList<IntoleranceSettings> party = [.. people.Select(p => p.Settings)];
        var own = HostGuide.OwnOf(people);
        var judged = stored.EvaluatedFor(party);
        // A substitute with an own word in it is none: the line is left out instead.
        var recipe = judged with
        {
            Flags = [.. judged.Flags.Select(f => f.SuggestedSubstitution is { } swap && HostGuide.IsOwn(own, swap) ? f with { SuggestedSubstitution = null } : f)],
        };
        var changes = HostGuide.ChangesOf(recipe, t);
        var ownLines = stored.Ingredients
            .Where(i => own.AreIn([i.CanonicalName, i.RawText, i.Item, .. NamesOf(stored, i)]))
            .ToList();
        var ownNames = ownLines.Select(ShoppingList.NameOf).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        changes = [.. changes.Where(c => !ownNames.Contains(c.From, StringComparer.OrdinalIgnoreCase)),
            .. ownNames.Select(n => new HostChange(n, null, CheckLabel: false, null))];

        var named = changes.Select(c => c.From).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var open = (recipe.GapFlags ?? []).Select(f => f.DisplayName).Where(n => !named.Contains(n)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (recipe.HasLegacyFlags && RecipeEvaluation.NeedsFullFlags(party) && open.Count == 0)
        {
            open = [stored.Title];
        }

        var fresh = stored.Flags.Where(f => NeedsFresh(f, party) && !named.Contains(f.DisplayName)).Select(f => f.DisplayName).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var blocked = recipe.Flags.Any(RecipeEvaluation.Blocks)
            || ownLines.Exists(i => i.Role.Equals("defining", StringComparison.OrdinalIgnoreCase));
        var verdict = (recipe.Verdict, changes.Count + open.Count) switch
        {
            _ when blocked => Verdict.Red,
            (Verdict.Green, > 0) => Verdict.Yellow,
            _ => recipe.Verdict,
        };
        return new HostAnswer(title, verdict, changes, fresh, open);
    }

    private static IEnumerable<string> NamesOf(RecipeDetail stored, RecipeIngredientDto line) =>
        stored.Flags.Where(f => string.Equals(f.CanonicalName, line.CanonicalName, StringComparison.OrdinalIgnoreCase))
            .SelectMany(f => f.DisplayNames?.Values ?? []);

    /// <summary>Only fine because the household buys it very fresh: somebody would react to it otherwise.</summary>
    private static bool NeedsFresh(FlaggedIngredientDto flag, IReadOnlyList<IntoleranceSettings> party)
    {
        var domain = RecipeEvaluation.ToDomain(flag);
        return flag.FreshnessDependent && party.Any(s => s.AssumeFresh
            && !VerdictRule.IsProblematic(domain, s)
            && VerdictRule.IsProblematic(domain, s with { AssumeFresh = false }));
    }
}
