using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DAOlicious.Data;
using DAOlicious.Web.Components.UI;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// Which ingredient lines a preparation step mentions, so the cooking mode can show them
/// (with their substitute) next to the step (docs/features/cooking-mode.md). Compares the line's item and canonical
/// name with the words of the step: case- and accent-insensitive, plural endings and the
/// start of compounds allowed ("Zwiebeln" in "Zwiebelwürfel"). Presentation only: plain string
/// matching on stored data, no knowledge-base lookup. A step that names no line shows none.
/// </summary>
public static partial class StepIngredients
{
    /// <summary>Shortest name that may match as the start of a longer word ("Ei" must not match "Eis").</summary>
    private const int MinStemLength = 4;

    /// <summary>
    /// Indexes into <paramref name="ingredients"/> of the lines the step mentions, in list order.
    /// A word that names one line exactly ("TOMATENMARK") does not also count as the start of
    /// another line's name ("TOMATEN"); only words without an exact match fall back to prefixes.
    /// </summary>
    public static IReadOnlyList<int> For(string step, IReadOnlyList<RecipeIngredientDto> ingredients)
    {
        ArgumentNullException.ThrowIfNull(step);
        ArgumentNullException.ThrowIfNull(ingredients);

        var heads = ingredients.Select(line => Names(line).Select(Head).OfType<string>().ToList()).ToList();
        var found = new SortedSet<int>();
        foreach (var word in Words(step))
        {
            var exact = Matching(heads, head => word == head || word == Stem(head));
            var hits = exact.Count > 0
                ? exact
                : Matching(heads, head => Stem(head) is { Length: >= MinStemLength } stem && word.StartsWith(stem, StringComparison.Ordinal));
            found.UnionWith(hits);
        }

        return [.. found];
    }

    /// <summary>
    /// The lines of every step, like <see cref="For"/>, but a name the recipe lists more than once
    /// ("150 g Zucker" for the dough, "450 g Zucker" for the filling) goes to one step each: recipes
    /// list such lines in the order they are used, so the first step that names it gets the first
    /// line, the second step the second, and any later step the last. Only when a single step
    /// names it does that step keep all of them.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<int>> ForAll(IReadOnlyList<string> steps, IReadOnlyList<RecipeIngredientDto> ingredients)
    {
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(ingredients);

        var perStep = steps.Select(step => new SortedSet<int>(For(step, ingredients))).ToList();
        var twins = ingredients
            .Select((line, i) => (key: Key(line), i))
            .Where(x => x.key.Length > 0)
            .GroupBy(x => x.key, StringComparer.Ordinal)
            .Select(g => g.Select(x => x.i).ToList())
            .Where(lines => lines.Count > 1);
        foreach (var lines in twins)
        {
            var naming = perStep.Where(used => lines.Any(used.Contains)).ToList();
            if (naming.Count < 2)
            {
                continue;
            }

            for (var n = 0; n < naming.Count; n++)
            {
                naming[n].ExceptWith(lines);
                _ = naming[n].Add(lines[Math.Min(n, lines.Count - 1)]);
            }
        }

        return [.. perStep.Select(used => (IReadOnlyList<int>)[.. used])];
    }

    /// <summary>Whether <paramref name="word"/> is the line's own name as the step writes it: not just the start of a compound, and no verb made of it ("salzen").</summary>
    internal static bool Names(RecipeIngredientDto line, string word) =>
        Words(word) is [var only] && !SeasoningVerb().IsMatch(word)
        && Names(line).Select(Head).OfType<string>().Any(head => IsHead(only, head) && (only == head || !LowerCaseVerb().IsMatch(word)));

    /// <summary>
    /// Whether <paramref name="word"/> is only the wider name a line is rated as ("Gemüse", "Käse") while the recipe
    /// calls the food something else ("Zucchini", "Gouda"): the step may then mean more than this line.
    /// </summary>
    internal static bool IsWiderName(RecipeIngredientDto line, string word) =>
        Words(word) is [var only] && (string.IsNullOrWhiteSpace(line.Item) ? OwnWord(line) : line.Item) is { } own
        && Head(own) is { } head && !IsHead(only, head);

    private static bool IsHead(string word, string head) => word == head || word == Stem(head) || Stem(word) == head;

    /// <summary>What seasoning is called as an action, also at the start of a sentence, where a verb is capitalised.</summary>
    [GeneratedRegex(@"^(?:salzen|pfeffern|buttern|\u00f6len|oelen|zuckern|mehlen|w\u00fcrzen)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexLimits.MatchMs)]
    private static partial Regex SeasoningVerb();

    /// <summary>German nouns are capitalised, so a word in lower case that only gets its ending from an infinitive is a verb.</summary>
    [GeneratedRegex(@"^\p{Ll}+n$", RegexOptions.CultureInvariant, RegexLimits.MatchMs)]
    private static partial Regex LowerCaseVerb();

    /// <summary>Whether the line speaks of <paramref name="word"/> anywhere, also beside its name ("1 TL Butter für die Form").</summary>
    internal static bool Mentions(RecipeIngredientDto line, string word) =>
        Words(word) is [var only] && Words(string.Join(' ', [line.RawText, .. Names(line)])).Exists(other => Stem(other) == Stem(only));

    /// <summary>
    /// The recipe's own word ("Basmatireis", "Zucchini") when the rated name is a wider one ("Reis", "Gemüse"); null when
    /// the line's last word may be no food. German nouns are capitalised, so after dropping what describes the
    /// food ("Butter weich", "Zwiebel gehackt") a word in lower case is taken for no name.
    /// </summary>
    private static string? OwnWord(RecipeIngredientDto line)
    {
        var name = Purpose().Replace(Bracket().Replace(ShoppingList.NameOf(line), " "), "");
        var words = NameWord().Matches(name).Select(m => m.Value).ToList();
        while (words.Count > 1 && (words[^1].Length == 1 || Describes().IsMatch(words[^1])))
        {
            words.RemoveAt(words.Count - 1);
        }

        // NameOf capitalises the first letter, so the line itself is asked how it writes the word.
        return words.Count > 0 && char.IsUpper(words[^1][0]) && line.RawText.Contains(words[^1], StringComparison.Ordinal) ? words[^1] : null;
    }

    [GeneratedRegex(@"\([^)]*\)?", RegexOptions.CultureInvariant, RegexLimits.MatchMs)]
    private static partial Regex Bracket();

    [GeneratedRegex(@"\p{L}[\p{L}\p{M}]*", RegexOptions.CultureInvariant, RegexLimits.MatchMs)]
    private static partial Regex NameWord();

    /// <summary>A state, size or colour behind the food, and participles in lower case ("gehackt", "gewürfelte", "festkochend").</summary>
    [GeneratedRegex(
        @"^(?:(?i:und|sehr|gut|leicht|mehlig|vorwiegend|(?:zimmer|lau|hand)?warm|weich|kalt|heiss|hei\u00df|fl\u00fcssig|fest|frisch|fein|grob|klein|gross|gro\u00df|mittelgross|mittelgro\u00df|dick|d\u00fcnn|roh|reif|ganz|s\u00fcss|s\u00fc\u00df|sauer|scharf|mild|mager|natur|nativ|extra|bio|light|rot|gr\u00fcn|gelb|weiss|wei\u00df|braun|schwarz)(?i:e[nrs]?)?|\p{Ll}*ge\p{Ll}{2,}(?:t|en)(?:e[nrs]?)?|(?:be|ent|ver|zer|ab|auf)\p{Ll}{2,}(?:t|en)(?:e[nrs]?)?|\p{Ll}+iert(?:e[nrs]?)?|\p{Ll}+end(?:e[nrs]?)?)$",
        RegexOptions.CultureInvariant, RegexLimits.MatchMs)]
    private static partial Regex Describes();

    /// <summary>What a line says behind the food: "Butter für die Form", "Zwiebeln, gehackt", "Bohnen aus der Dose", "Eier Grösse M".</summary>
    [GeneratedRegex(@"(?:,|\s(?:f\u00fcr|zum|zur|aus|am|im|in|mit|ohne|nach|gr\u00f6sse|gr\u00f6\u00dfe|gr\.|typ|type|for|from|with|to)\s).*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline, RegexLimits.MatchMs)]
    private static partial Regex Purpose();

    /// <summary>Lines with the same names ("Zucker", "Margarine (weiche)") share a key; empty when a line has no name.</summary>
    private static string Key(RecipeIngredientDto line) =>
        string.Join('|', Names(line).Select(Head).OfType<string>().Select(Stem).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));

    private static List<int> Matching(List<List<string>> heads, Func<string, bool> test) =>
        [.. heads.Select((names, i) => (names, i)).Where(x => x.names.Any(test)).Select(x => x.i)];

    private static IEnumerable<string> Names(RecipeIngredientDto line)
    {
        if (!string.IsNullOrWhiteSpace(line.Item))
        {
            yield return line.Item;
        }
        else if (OwnWord(line) is { } own)
        {
            yield return own;
        }

        if (!string.IsNullOrWhiteSpace(line.CanonicalName))
        {
            yield return line.CanonicalName;
        }
    }

    /// <summary>The name's last word is its head ("frische Petersilie" → "PETERSILIE"); null for an empty name.</summary>
    private static string? Head(string name)
    {
        var words = Words(IngredientMarks.Normalize(name));
        return words.Count == 0 ? null : words[^1];
    }

    /// <summary>Drops a plural or case ending: "ZWIEBELN" → "ZWIEBEL", "TOMATOES" → "TOMATO", "CEBOLLAS" → "CEBOLLA".</summary>
    internal static string Stem(string word)
    {
        foreach (var ending in (ReadOnlySpan<string>)["ES", "EN", "N", "E", "S"])
        {
            if (word.Length - ending.Length >= MinStemLength && word.EndsWith(ending, StringComparison.Ordinal))
            {
                return word[..^ending.Length];
            }
        }

        return word;
    }

    /// <summary>Upper-case words without accents ("Crème fraîche" → "CREME", "FRAICHE").</summary>
    private static List<string> Words(string text)
    {
        var decomposed = text.ToUpperInvariant().Normalize(NormalizationForm.FormD);
        var plain = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(c);
            if (category != UnicodeCategory.NonSpacingMark)
            {
                _ = plain.Append(char.IsLetter(c) ? c : ' ');
            }
        }

        return [.. plain.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries)];
    }
}
