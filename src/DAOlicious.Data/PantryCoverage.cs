using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>
/// How much of a recipe is at home (wish 20d, ADR 0040 point 6).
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
/// "Cook with what I have" (wish 20d): compares the canonical ingredient names stored at import
/// with the names of the household's pantry rows. Plain string matching (<see cref="Covers"/>),
/// no knowledge base, no lookup, never part of the verdict (ADR 0001).
/// </summary>
public static class PantryCoverage
{
    /// <summary>A recipe with at most this many missing ingredients "almost" fits.</summary>
    public const int AlmostMissing = 2;

    /// <summary>
    /// Staples nearly every kitchen has; they count as covered and are never listed as missing
    /// (ADR 0040: salt, pepper, oil and water).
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
        if (canonicalNames is not { Count: > 0 } || pantry.Count == 0)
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
            (pantry.Any(p => Covers(p.Name, name)) ? covered : missing).Add(name);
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

    private static bool IsStaple(string name) => Staples.Any(s => string.Equals(s, name, StringComparison.OrdinalIgnoreCase));
}
