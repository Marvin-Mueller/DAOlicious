using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>
/// How much of a recipe is at home (docs/features/pantry.md point 6).
/// </summary>
/// <param name="Covered">Canonical names of the recipe that the pantry covers, in recipe order.</param>
/// <param name="Missing">Canonical names that are not at home, in recipe order (staples left out).</param>
public sealed record PantryMatch(IReadOnlyList<string> Covered, IReadOnlyList<string> Missing)
{
    /// <summary>Nothing at home for this recipe: no match at all.</summary>
    public static readonly PantryMatch None = new([], []);

    /// <summary>At least one ingredient is at home, so the recipe counts for "Cook with what I have".</summary>
    public bool Counts => Covered.Count > 0;

    /// <summary>Everything except staples is at home.</summary>
    public bool Complete => Counts && Missing.Count == 0;

    /// <summary>At most <see cref="PantryCoverage.AlmostMissing"/> things are missing.</summary>
    public bool Almost => Counts && Missing.Count is > 0 and <= PantryCoverage.AlmostMissing;
}

/// <summary>
/// "Cook with what I have": compares the canonical ingredient names stored at import
/// with the names of the household's pantry rows. Plain string matching (<see cref="Covers"/>),
/// no knowledge base, no lookup, never part of the verdict (ADR 0001).
/// </summary>
public static class PantryCoverage
{
    /// <summary>A recipe with at most this many missing ingredients "almost" fits.</summary>
    public const int AlmostMissing = 2;

    /// <summary>
    /// Staples nearly every kitchen has; they count as covered and are never listed as missing
    /// (docs/features/pantry.md: salt, pepper, oil and water).
    /// </summary>
    public static readonly IReadOnlyList<string> Staples =
        ["Salz", "Pfeffer", "Wasser", "Öl", "Olivenöl", "Rapsöl", "Sonnenblumenöl", "Speiseöl", "Pflanzenöl"];

    /// <summary>
    /// What of the recipe is at home. Names are compared case-insensitively and each counts
    /// once; staples are left out of both lists.
    /// </summary>
    /// <param name="canonicalNames">Canonical names stored at import; null or empty = no match.</param>
    /// <param name="pantry">The household's pantry rows.</param>
    public static PantryMatch Of(IReadOnlyList<string>? canonicalNames, IReadOnlyList<PantryItem> pantry)
    {
        ArgumentNullException.ThrowIfNull(pantry);
        return Of(canonicalNames, [.. pantry.Select(p => p.Name)], []);
    }

    /// <summary>
    /// What of the recipe the pantry and the words typed under "Ich habe noch" cover together
    /// (docs/features/leftovers.md): one rule for every "what I have" question. A typed word also counts
    /// for a compound that ends with it, as a dislike does ("Reis" for "basmatireis"), because
    /// the person names the kind of food, while a pantry row names the exact product.
    /// </summary>
    /// <param name="canonicalNames">Canonical names stored at import; null or empty = no match.</param>
    /// <param name="pantry">Names of the pantry rows that count.</param>
    /// <param name="words">Words the person typed; empty for the pantry alone.</param>
    /// <param name="swaps">
    /// Lines the party cooks with a marked substitute: a pantry row counts for such a line only when
    /// it is the substitute (<see cref="CoversSubstitute"/>), not the original, and the line is
    /// named by its substitute in both lists. Typed words keep naming the food of the line.
    /// </param>
    public static PantryMatch Of(
        IReadOnlyList<string>? canonicalNames, IReadOnlyList<string> pantry, IReadOnlyList<string> words, IReadOnlyList<LineSwap>? swaps = null)
    {
        ArgumentNullException.ThrowIfNull(pantry);
        ArgumentNullException.ThrowIfNull(words);
        if (canonicalNames is not { Count: > 0 } || (pantry.Count == 0 && words.Count == 0))
        {
            return PantryMatch.None;
        }

        var covered = new List<string>();
        var missing = new List<string>();
        foreach (var name in canonicalNames
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => n.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(n => !IsStaple(n)))
        {
            var swap = swaps?.FirstOrDefault(s => string.Equals(s.Original.Trim(), name, StringComparison.OrdinalIgnoreCase));
            var atHome = swap is null ? pantry.Any(p => Covers(p, name)) : pantry.Any(p => CoversSubstitute(p, swap.Substitute));
            if (atHome)
            {
                covered.Add(swap?.Substitute ?? name);
            }
            else if (words.Any(w => CoversWord(w, name)))
            {
                covered.Add(name);
            }
            else
            {
                missing.Add(swap?.Substitute ?? name);
            }
        }

        return new PantryMatch(covered, missing);
    }

    /// <summary>
    /// Whether a pantry row stands for the ingredient: its whole name or one of its words is the
    /// ingredient's canonical name or its plural ("Tomaten" for "Tomate", "Milch laktosefrei"
    /// for "Milch"), or a word ends with it as the head of a compound, because the ingest stores
    /// the general name ("Basmatireis" at home covers "reis"). The other way round does not
    /// hold: "Reis" at home does not cover a recipe's "Basmatireis".
    /// </summary>
    public static bool Covers(string pantryName, string canonicalName) =>
        !string.IsNullOrWhiteSpace(pantryName) && !string.IsNullOrWhiteSpace(canonicalName)
        && (TasteRule.MatchesWhole(pantryName, canonicalName)
            || TasteRule.Matches(canonicalName, pantryName)
            || pantryName.Split([' ', '-', '/', ','], StringSplitOptions.RemoveEmptyEntries)
                .Any(word => TasteRule.MatchesWhole(word, canonicalName)));

    /// <summary>A word this long may stand for a longer form of itself ("laktosefrei" for "Laktosefreie").</summary>
    private const int MinWordStem = 5;

    /// <summary>
    /// Whether a pantry row is the marked substitute: the same name, or every word of the
    /// substitute is a word of the row in any order and inflection ("Sahne laktosefrei" for
    /// "Laktosefreie Sahne"). The original alone never counts: "Sahne" at home is not
    /// "Laktosefreie Sahne", and neither is another product ("Laktosefreier Rahm").
    /// </summary>
    public static bool CoversSubstitute(string pantryName, string substitute)
    {
        if (string.IsNullOrWhiteSpace(pantryName) || string.IsNullOrWhiteSpace(substitute))
        {
            return false;
        }

        if (TasteRule.MatchesWhole(pantryName, substitute))
        {
            return true;
        }

        var row = Words(pantryName);
        var wanted = Words(substitute);
        return wanted.Length > 0 && wanted.All(w => row.Any(r => SameWord(r, w)));
    }

    private static string[] Words(string name) =>
        TasteRule.Normalize(name).Split([' ', '-', '/', ','], StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Equal, or one is an inflected form of the other ("laktosefrei", "laktosefreie").</summary>
    private static bool SameWord(string a, string b)
    {
        if (a == b)
        {
            return true;
        }

        var (shorter, longer) = a.Length <= b.Length ? (a, b) : (b, a);
        return shorter.Length >= MinWordStem && longer.Length - shorter.Length <= 2
            && longer.StartsWith(shorter, StringComparison.Ordinal);
    }

    /// <summary>A typed word this long may also be the start of a compound ("Hähnchen" for "hähnchenschenkel").</summary>
    private const int MinCompoundStart = 4;

    /// <summary>
    /// Whether a typed word stands for the ingredient: as a pantry row does, as the head of a
    /// compound name ("Reis" for "basmatireis", <see cref="TasteRule.Matches"/>), or as its start
    /// ("Hähnchen" for "hähnchenschenkel"): the person names the food, not the cut or the kind.
    /// </summary>
    public static bool CoversWord(string word, string canonicalName)
    {
        if (string.IsNullOrWhiteSpace(word) || string.IsNullOrWhiteSpace(canonicalName))
        {
            return false;
        }

        if (Covers(word, canonicalName) || TasteRule.Matches(word, canonicalName))
        {
            return true;
        }

        // A shortened word ("Brokk") is too short to be folded, so it is also compared as typed.
        var (start, name) = TasteRule.CompoundKeys(word, canonicalName);
        return StartsAWord(start, name, StringComparison.Ordinal)
            || StartsAWord(word.Trim(), canonicalName, StringComparison.OrdinalIgnoreCase);
    }

    private static bool StartsAWord(string start, string name, StringComparison comparison) =>
        start.Length >= MinCompoundStart && !start.Contains(' ', StringComparison.Ordinal)
        && name.Split([' ', '-', '/'], StringSplitOptions.RemoveEmptyEntries).Any(part => part.StartsWith(start, comparison));

    private static bool IsStaple(string name) => Staples.Any(s => string.Equals(s, name, StringComparison.OrdinalIgnoreCase));
}
