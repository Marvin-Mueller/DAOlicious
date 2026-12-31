using System.Text.RegularExpressions;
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

/// <summary>Who a host cooks for, as the check compares them.</summary>
/// <param name="people">The people of the link.</param>
/// <param name="translated">Names of the household's ingredients in other languages (<see cref="IRecipeQuery.TranslatedIngredients"/>).</param>
/// <param name="t">Texts in the host's language.</param>
public sealed class HostTable(IReadOnlyList<PersonProfile> people, IReadOnlyDictionary<string, IReadOnlyList<string>> translated, Texts t)
{
    /// <summary>What each of them tolerates.</summary>
    public IReadOnlyList<IntoleranceSettings> Party { get; } = [.. people.Select(p => p.Settings)];

    /// <summary>Texts in the host's language.</summary>
    public Texts T => t;

    /// <summary>Own words no ingredient of the household could be compared with: the host has to look for them.</summary>
    public IReadOnlyList<string> Unplaced => Own.Unplaced;

    /// <summary>Everybody's own words.</summary>
    internal OwnWords Own { get; } = HostGuide.OwnOf(people, translated);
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
    public const int MaxLines = 60;

    /// <summary>Longest text that can be the name of a food or a dish.</summary>
    public const int MaxName = 60;

    /// <summary>Dishes shown for one name.</summary>
    private const int MaxDishes = 3;

    /// <summary>Shorter text is in the title of nearly every dish.</summary>
    private const int MinTitleQuery = 4;

    /// <inheritdoc cref="IsDishToo"/>
    private static readonly string[] DishWords =
        ["schnitzel", "geschnetzeltes", "gulasch", "goulash", "ragout", "braten", "burger", "nuggets", "cordon bleu", "st\u00e4bchen",
         "fondue", "raclette", "lasagne", "ravioli", "gnocchi", "stew"];

    /// <inheritdoc cref="IsPurpose"/>
    private static readonly string[] Purposes = ["f\u00fcr ", "for ", "para "];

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
        HostTable table)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(extras);
        ArgumentNullException.ThrowIfNull(table);
        var deleted = extras.Where(e => e.Value.DeletedAt is not null).Select(e => e.Key).ToHashSet(StringComparer.Ordinal);
        var typed = name.Trim();
        // "Ei" is too short to search for, but exact.
        var food = typed.Length < IngredientCatalog.MinQueryLength
            ? IngredientCatalog.Named(catalog.Ingredients(deleted), typed, table.T.Language.Content)
            : catalog.FindIngredient(typed, table.T.Language.Content, deleted);
        return food is { } found && !IngredientCatalog.IsCollective(found) && found.Flag?.Gap is null
            && ForFood(found, table) is var answer && !(answer.Verdict == Verdict.Green && IsDishToo(typed))
            ? [answer]
            : DishesNamed(typed, recipes, extras, table);
    }

    /// <summary>The people with the ingredient names of the request's household.</summary>
    public static HostTable TableOf(IReadOnlyList<PersonProfile> people, IServiceProvider services, Texts t) =>
        new(people, services.GetRequiredService<IRecipeQuery>().TranslatedIngredients(), t);

    /// <summary>The answer to a name from the stores of the request's household.</summary>
    public static IReadOnlyList<HostAnswer> ForName(string name, IServiceProvider services, HostTable table)
    {
        ArgumentNullException.ThrowIfNull(services);
        return ForName(
            name, services.GetRequiredService<IIngredientCatalog>(), services.GetRequiredService<IRecipeQuery>(),
            services.GetRequiredService<RecipeExtrasStore>().GetAll(), table);
    }

    /// <summary>The answer to a list the ingest has rated.</summary>
    public static HostAnswer ForList(RatedList list, HostTable table)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(table);
        var title = list.Lines.Title.Length > 0 ? list.Lines.Title : null;
        // The name on top of a pasted list is a heading and judged below; the one of a page or photo is not.
        var isHeading = list.Headings.Any(h => string.Equals(h.Ingredients[0].RawText, title, StringComparison.OrdinalIgnoreCase));
        var answer = Judge(isHeading ? null : title, list.Lines, table) with { Title = title };
        foreach (var heading in list.Headings)
        {
            // "Erdnüsse" on top is a problem like in any line, "Für die Sauce" is only a name. A dish no
            // list knows completely ("Lasagne") may be cooked without what is usually in it.
            var line = heading.Ingredients[0];
            var found = Judge(null, heading, table);
            var name = ShoppingList.NameOf(line);
            var isDish = IsPurpose(name) || (heading.Flags.Any(f => f.Gap is not null) && !table.Own.AreIn([line.CanonicalName, line.RawText, line.Item]));
            answer = answer with
            {
                Verdict = found.Changes.Count > 0 && answer.Verdict == Verdict.Green ? Verdict.Yellow : answer.Verdict,
                Changes = isDish ? answer.Changes : [.. answer.Changes, .. found.Changes],
                // "Für den Fisch" over "4 Filets" may be the only place that names the fish.
                Fresh = [.. answer.Fresh.Union(found.Fresh, StringComparer.OrdinalIgnoreCase)],
                Open = isDish && found.Changes.Count > 0 ? [.. answer.Open, name] : answer.Open,
            };
        }

        foreach (var line in list.Uncertain)
        {
            answer = WithUnsure(answer, line, list);
        }

        return answer.Changes.Select(c => c.From).Concat(answer.Open).Concat(answer.Fresh).Contains(answer.Title, StringComparer.OrdinalIgnoreCase) ? answer with { Title = null } : answer;
    }

    /// <summary>
    /// Adds that <paramref name="line"/> was hard to read: beside its change, or as not checked unless the
    /// answer names every ingredient it may stand for.
    /// </summary>
    private static HostAnswer WithUnsure(HostAnswer answer, string line, RatedList list)
    {
        var shown = answer.Changes.Select(c => c.From).Concat(answer.Open).ToHashSet(StringComparer.OrdinalIgnoreCase);
        List<HashSet<string>> named = [.. LinesFor(line, list).Select(l => ShownNamesOf(l.Part, l.Line).ToHashSet(StringComparer.OrdinalIgnoreCase))];
        if (named.Count == 0)
        {
            named = [new([line], StringComparer.OrdinalIgnoreCase)];
        }

        return answer with
        {
            Verdict = answer.Verdict == Verdict.Green ? Verdict.Yellow : answer.Verdict,
            Changes = [.. answer.Changes.Select(c => named.Exists(names => names.Contains(c.From)) ? c with { IsUnsure = true } : c)],
            Open = named.TrueForAll(shown.Overlaps) ? answer.Open : [.. answer.Open, line],
        };
    }

    /// <summary>
    /// The ingredients a hard-to-read line stands for: the ones worded like it, and only without any
    /// those that hold it as whole words. "Milch" must not pass for "Buttermilch".
    /// </summary>
    private static IReadOnlyList<(RecipeDetail Part, RecipeIngredientDto Line)> LinesFor(string line, RatedList list)
    {
        var words = WordsOf(line);
        if (words.Length == 0)
        {
            return [];
        }

        var all = list.Headings.Prepend(list.Lines).SelectMany(part => part.Ingredients.Select(i => (Part: part, Line: i))).ToList();
        var same = all.FindAll(l => WordsOf(l.Line.RawText).Equals(words, StringComparison.OrdinalIgnoreCase));
        return same.Count > 0
            ? same
            : all.FindAll(l => Regex.IsMatch(l.Line.RawText, $@"(?<!\w){Regex.Escape(words)}(?!\w)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
    }

    /// <summary>The text without marks around it: a reader adds "(?)" to what it is not sure of.</summary>
    private static string WordsOf(string text)
    {
        var start = 0;
        var end = text.Length;
        while (start < end && !char.IsLetterOrDigit(text[start]))
        {
            start++;
        }

        while (end > start && !char.IsLetterOrDigit(text[end - 1]))
        {
            end--;
        }

        return text[start..end];
    }

    /// <summary>What an answer may call the line.</summary>
    private static IEnumerable<string> ShownNamesOf(RecipeDetail part, RecipeIngredientDto line) =>
        part.Flags.Where(f => string.Equals(f.CanonicalName, line.CanonicalName, StringComparison.OrdinalIgnoreCase))
            .Select(f => f.DisplayName).Append(ShoppingList.NameOf(line));

    /// <summary>
    /// Whether a heading says what its lines are for ("Für die Nudeln"). Nothing to leave out then: the
    /// lines below tell, and if they do not, it stays open.
    /// </summary>
    private static bool IsPurpose(string heading) =>
        Purposes.Any(word => heading.StartsWith(word, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Whether the word is a food and a finished dish: a list calls the meat of "Schnitzel" fine, but most
    /// hosts mean the breaded one. Then only the ingredients tell.
    /// </summary>
    private static bool IsDishToo(string word) => DishWords.Any(dish => word.TrimEnd().EndsWith(dish, StringComparison.OrdinalIgnoreCase));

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
    public static HostAnswer? ForRatedName(RatedList rated, HostTable table)
    {
        ArgumentNullException.ThrowIfNull(rated);
        ArgumentNullException.ThrowIfNull(table);
        return rated.Lines.Ingredients is [var line] && !rated.Lines.Flags.Any(f => f.Gap is not null)
            && AsFood(ShoppingList.NameOf(line), rated.Lines, table) is var answer && !(answer.Verdict == Verdict.Green && IsDishToo(line.RawText))
                ? answer
                : null;
    }

    /// <summary>One food as a list of one line.</summary>
    private static HostAnswer ForFood(IngredientInfo food, HostTable table)
    {
        var line = new RecipeIngredientDto(food.DisplayName, food.CanonicalName, null, null, "Supporting");
        FlaggedIngredientDto[] flags = food.Flag is { } flag ? [flag with { CanonicalName = food.CanonicalName }] : [];
        return AsFood(food.DisplayName, new RecipeDetail("", food.DisplayName, "", Verdict.Green, HasUnfixableCore: false, [line], flags, [], HasLegacyFlags: food.LegacyOnly), table);
    }

    /// <summary>Without a way around it the answer is no: there is no dish left to cook.</summary>
    private static HostAnswer AsFood(string name, RecipeDetail rated, HostTable table)
    {
        var answer = Judge(null, rated, table);
        return answer with
        {
            Title = answer.Changes.Count + answer.Fresh.Count + answer.Open.Count > 0 ? null : table.T["Ingredient.Title", name],
            Verdict = answer.Changes.Any(c => c is { To: null, CheckLabel: false }) ? Verdict.Red : answer.Verdict,
        };
    }

    private static IReadOnlyList<HostAnswer> DishesNamed(
        string name, IRecipeQuery recipes, IReadOnlyDictionary<string, RecipeExtras> extras, HostTable table)
    {
        if (name.Length < MinTitleQuery)
        {
            return [];
        }

        var homemade = recipes.HomemadeLinks();
        return [.. recipes.Query(new RecipeFilter(HideRed: false, Audience: table.Party, Language: table.T.Language.Content))
            .Where(r => r.Title.Contains(name, StringComparison.CurrentCultureIgnoreCase)
                && extras.GetValueOrDefault(r.Id) is not { DeletedAt: not null } and not { Book: not null })
            .OrderBy(r => r.Verdict)
            .ThenBy(r => r.Title.Length)
            .ThenBy(r => r.Id, StringComparer.Ordinal)
            .Select(r => recipes.GetOriginal(r.Id, table.T.Language.Content))
            .OfType<RecipeDetail>()
            .Where(r => HostGuide.SourceOf(r.SourceUrl) is not null && HostGuide.IsAsPrinted(r, homemade))
            .Take(MaxDishes)
            .Select(r => Judge(r.Title, r, table) with { Source = HostGuide.SourceOf(r.SourceUrl) })
            .OrderBy(a => a.Verdict)];
    }

    /// <summary>
    /// The verdict as everywhere in the app, then what only this page adds: own words compared wider
    /// (<see cref="OwnWords"/>), and what must be very fresh, because a host does not know that.
    /// </summary>
    private static HostAnswer Judge(string? title, RecipeDetail stored, HostTable table)
    {
        var (party, own) = (table.Party, table.Own);
        var judged = stored.EvaluatedFor(party);
        // A substitute with an own word in it is none: the line is left out instead.
        var recipe = judged with
        {
            Flags = [.. judged.Flags.Select(f => f.SuggestedSubstitution is { } swap && HostGuide.IsOwn(own, swap) ? f with { SuggestedSubstitution = null } : f)],
        };
        var changes = HostGuide.ChangesOf(recipe, table.T);
        var ownLines = stored.Ingredients
            .Where(i => own.AreIn([i.CanonicalName, i.RawText, i.Item, .. NamesOf(stored, i), .. own.NamesOf(i.CanonicalName)]))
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

        // "Pilzrisotto" with a line that only says "Steinpilze": nobody can tell from the lines.
        if (title is not null && ownNames.Count == 0 && own.AreIn([title]))
        {
            open.Add(title);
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
