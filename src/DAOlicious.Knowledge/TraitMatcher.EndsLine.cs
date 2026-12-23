using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// "Blätterteig mit Butter" is a dough made with butter, but in "Blätterteig, mit Butter eingepinselt" and
/// "Blätterteig mit Butter, Zimt und Zucker" the butter is a food of its own. No list of verbs covers every
/// such line, so an entry marked <see cref="TraitEntry.EndsLine"/> holds only when nothing follows its key.
/// </summary>
public sealed partial class TraitMatcher
{
    /// <summary>
    /// The entries of the name alone, without the foods only the written line names. That line still decides
    /// whether an entry marked <see cref="TraitEntry.EndsLine"/> holds.
    /// </summary>
    internal TraitMatch MatchName(string canonicalName, string? rawText)
    {
        var name = Match(canonicalName, string.Empty);
        return name.Entries.Any(e => e.EndsLine)
            && !string.IsNullOrWhiteSpace(rawText)
            && !Match(canonicalName, rawText).Entries.Any(e => e.EndsLine)
                ? Match(canonicalName, string.Empty, somethingFollows: true)
                : name;
    }

    /// <summary>
    /// The canonical name often lost what follows ("…, bestrichen"), so every place that names the food counts,
    /// and a name the written line does not back up is not enough. An aside ("zum Bestreichen") is no longer in
    /// the text, but may well have followed the key.
    /// </summary>
    private static bool EndsLine(TraitEntry entry, string text, NameGaps gaps)
    {
        var places = Occurrences(text, entry.Key, entry.Mode).ToList();
        var hasWrittenLine = gaps.NameLength > 0 && gaps.NameLength < text.Length;
        return !gaps.HasAsides
            && (!hasWrittenLine || places.Exists(start => start > gaps.NameLength))
            && places.TrueForAll(start =>
            {
                var end = start + entry.Key.Length;
                return OnlyDoughNotesRegex().IsMatch(text[end..Math.Max(end, gaps.EndOfText(text, end))]);
            });
    }

    /// <summary>
    /// Notes that can only mean the dough. An amount is none of them: "(50 g)" may be the butter's.
    /// </summary>
    [GeneratedRegex(@"\A(?: (?:ausgerollt|ausgewallt|rund|rechteckig|eckig|backfertig|tiefgekuehlt|tk|aufgetaut|aus dem (?:kuehlregal|tiefkuehlregal)))*\z", RegexOptions.CultureInvariant)]
    private static partial Regex OnlyDoughNotesRegex();
}
