using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Foods the written line offers instead of its own ("1 Zwiebel (oder 1 Stange <b>Lauch</b>)"). Whoever takes
/// the swap for the onion cooks no leek. Choices inside the name itself are read in KnowledgeBase.EitherOr.cs.
/// </summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// The keys named only in an alternative. None when the source is such a food itself: its swap is for
    /// those who cook the alternative, with everything that comes along ("oder Lauch mit Knoblauch").
    /// </summary>
    private HashSet<string> OnlyInAlternative(TraitEntry source, string canonicalName, string text)
    {
        var alternatives = string.Join(", ", AlternativeRegex().Matches(text).Select(m => m.Value));
        if (alternatives.Length == 0)
        {
            return [];
        }

        var own = KeysOf(AlternativeRegex().Replace(canonicalName, " "));
        own.UnionWith(KeysOf(AlternativeRegex().Replace(text, " ")));
        var offered = KeysOf(alternatives);
        offered.ExceptWith(own);
        return own.Contains(source.Key) ? offered : [];
    }

    private HashSet<string> KeysOf(string text) => [.. traits.Match(text).EntriesInLine.Select(e => e.Key)];

    private const string InsteadWord = @"(?:(?<!\bund\s*/\s*)oder|alternativ|bzw\.?|ersatzweise)(?!\p{L})";

    /// <summary>
    /// A bracket that starts with the choice, or what follows the word up to the next food that comes along:
    /// the garlic of "Zwiebel oder Lauch mit <b>Knoblauch</b>" is in the dish either way.
    /// </summary>
    [GeneratedRegex(
        $@"\(\s*{InsteadWord}[^()]*\)|(?<!\p{{L}}){InsteadWord}(?:(?!\s[-\u2013]\s|[,;](?!\d)|(?<!\p{{L}})(?:mit|und|sowie|samt|plus)(?!\p{{L}}))[^()+&])*",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AlternativeRegex();
}
