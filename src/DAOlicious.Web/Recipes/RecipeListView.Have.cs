using DAOlicious.Data;
using DAOlicious.Domain;
using Microsoft.Extensions.Primitives;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// "Ich habe noch" (wish 28b, docs/features/leftovers.md) and "Cook with what I have" (wish 20d, docs/features/pantry.md): both
/// ask what a recipe uses of what is there, through the one rule in <see cref="PantryCoverage"/>.
/// </summary>
public sealed partial record RecipeListView
{
    /// <summary>Query parameter of <see cref="Have"/>, repeated once per word.</summary>
    public const string HaveParam = "habe";

    /// <summary>At most this many words count; more are dropped.</summary>
    public const int MaxHaveWords = 10;

    /// <summary>The typed words, cleaned; empty when the filter is off.</summary>
    public IReadOnlyList<string> HaveWords => Have ?? [];

    /// <summary>true when words are set under "Ich habe noch".</summary>
    public bool HasHave => HaveWords.Count > 0;

    /// <summary>
    /// true when the typed words are the only thing narrowing the list (no search, no other
    /// filter), so an empty list really means "no recipe uses these" and drafting one is worth it.
    /// </summary>
    public bool OnlyHaveFilters => HasHave && !HasQuery && FilterCount == HaveWords.Count;

    /// <summary>The same view without one of the typed words (its chip's remove link).</summary>
    public RecipeListView WithoutHave(string word) =>
        this with { Have = Clean(HaveWords.Where(w => !string.Equals(w, word, StringComparison.OrdinalIgnoreCase))) };

    /// <summary>
    /// What of the recipe is there: the pantry when "Cook with what I have" is on, plus the typed
    /// words. A line cooked with a substitute for the party is covered by the substitute at home,
    /// not by the original. No match when both are off or empty.
    /// </summary>
    public PantryMatch AtHome(RecipeListItem recipe, IReadOnlyList<PantryItem>? pantry)
    {
        IReadOnlyList<string> home = FromPantry && pantry is { Count: > 0 } ? [.. pantry.Select(p => p.Name)] : [];
        return recipe is null || (home.Count == 0 && !HasHave)
            ? PantryMatch.None
            : PantryCoverage.Of(recipe.CanonicalNames, home, HaveWords, recipe.Swaps);
    }

    /// <summary>At most this many names are offered while typing.</summary>
    private const int MaxSuggestions = 400;

    /// <summary>
    /// The canonical names of the list's recipes, offered while typing: exactly the words that can
    /// match. Stored in lower case, shown with a capital like a German noun.
    /// </summary>
    public static IReadOnlyList<string> HaveSuggestions(IEnumerable<RecipeListItem> recipes) =>
        recipes is null ? [] : [.. recipes
            .SelectMany(r => r.CanonicalNames ?? [])
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => Capitalized(n.Trim()))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("de"), System.Globalization.CompareOptions.IgnoreCase))
            .Take(MaxSuggestions)];

    /// <summary>"reis" as "Reis".</summary>
    public static string Capitalized(string name) =>
        string.IsNullOrEmpty(name) ? name ?? "" : char.ToUpperInvariant(name[0]) + name[1..];

    /// <summary>Reads the repeated <c>habe</c> values; empty fields (the chip input's text box) are dropped.</summary>
    private static IReadOnlyList<string>? ReadHave(StringValues values) =>
        Clean(values.SelectMany(v => (v ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)));

    /// <summary>Same cleaning as tastes (trimmed, no duplicates, length limit), at most <see cref="MaxHaveWords"/>.</summary>
    private static IReadOnlyList<string>? Clean(IEnumerable<string> words)
    {
        IReadOnlyList<string> clean = [.. TasteRule.Clean(words).Take(MaxHaveWords)];
        return clean.Count == 0 ? null : clean;
    }

    /// <summary>Appends one <c>habe</c> parameter per word to a list URL.</summary>
    private string WithHave(string url) =>
        HaveWords.Aggregate(url, (current, word) => Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(current, HaveParam, word));
}
