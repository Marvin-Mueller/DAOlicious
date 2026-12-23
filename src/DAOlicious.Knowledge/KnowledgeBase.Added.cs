using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Histamine of lines that leave something out and add something ("Tomate ohne Haut mit Reis").</summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// A food and everything that comes with it ("tomate ohne haut mit reis"): the strictest of all, because the
    /// name as a whole is rated by its last word only. An unknown one leaves the rating open unless another warns.
    /// For "mit oder ohne" an unknown addition changes nothing, since the plain food is on the table too.
    /// </summary>
    private HistamineProfile? HistamineWithAdded(HistamineProfile? whole, string food, IReadOnlyList<AddedFood> added)
    {
        var inFront = LookupOne(food, food).Histamine;
        var additions = added.Select(a => (a.Optional, LookupOne(a.Name, a.Name).Histamine)).ToList();
        var rated = additions.Select(a => a.Histamine)
            .Append(inFront)
            .Append(additions.Exists(a => a.Optional) ? null : whole)
            .OfType<HistamineProfile>().ToList();

        // The whole name can stand for its only addition, never for one of several.
        var isOpen = inFront is null
            || additions.Exists(a => !a.Optional && a.Histamine is null && (additions.Count > 1 || whole is null));
        return rated.Count == 0 || (isOpen && rated.All(h => h.Class == ToleranceClass.WellTolerated)) ? null : WorstWithNut(rated);
    }

    /// <summary>
    /// The histamine of what a line adds outside its name ("Reis mit oder ohne Butter, <b>mit Tomaten</b>"), which
    /// no lookup by name sees: the ratings that warn, and whether an unrated food leaves the line open.
    /// Behind an "ohne" a word no list knows ("mit der Gabel zerdrückt") mostly is no food and leaves it as it is.
    /// </summary>
    private (List<HistamineProfile> Warnings, bool IsOpen) HistamineOutsideName(string canonicalName, string? rawText)
    {
        List<HistamineProfile> warnings = [];
        var isOpen = false;
        if (rawText?.Contains("ohne", StringComparison.OrdinalIgnoreCase) is not true || neutral.IsNonFood(canonicalName))
        {
            return (warnings, isOpen);
        }

        // Such a name was never checked as a whole, so there an unknown word leaves it open.
        var isOptional = canonicalName.Contains(AddingWords.OptionalMark, StringComparison.Ordinal);
        foreach (var added in TraitMatcher.AddedOutsideName(canonicalName, AddingWords.Respell(rawText)))
        {
            var (match, histamine, _) = LookupOne(added.Name, added.Name);
            if (histamine is null && WordBehindFood().Replace(added.Name, string.Empty) is { Length: > 0 } food)
            {
                histamine = LookupOne(food, food).Histamine;
            }

            if (histamine is { Class: not ToleranceClass.WellTolerated })
            {
                warnings.Add(histamine);
            }

            isOpen |= histamine is null && !added.Optional && (isOptional || match.Entries.Any(e => e.States));
        }

        return (warnings, isOpen);
    }

    private IntoleranceProfile? WithHistamineOutsideName(IntoleranceProfile? profile, string canonicalName, string rawText)
    {
        var (warnings, _) = HistamineOutsideName(canonicalName, rawText);
        return warnings.Count == 0 ? profile : (profile ?? new(warnings[0], new(LactoseLoad.None))) with
        {
            Histamine = WorstWithNut([.. warnings, .. profile is null ? [] : new[] { profile.Histamine }]),
        };
    }

    /// <summary>"mit Butter bestrichen": what was done with the food hides its rating by the last word.</summary>
    [GeneratedRegex(@"\s+\p{Ll}+(?:t|en)$", RegexOptions.CultureInvariant)]
    private static partial Regex WordBehindFood();
}
