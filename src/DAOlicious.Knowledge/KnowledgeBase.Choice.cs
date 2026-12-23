using System.Text;
using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Foods the written line offers instead of its own ("1 Zwiebel (oder 1 Stange <b>Lauch</b>)"). Whoever takes
/// the swap for the onion cooks no leek. Choices inside the name itself are read in KnowledgeBase.EitherOr.cs.
/// </summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// The keys named only instead of a food the swap replaces. In "50 g Cashewkerne, 1 oder 2 <b>Zwiebeln</b>"
    /// the choice is between two amounts and in "mit roten oder weissen <b>Zwiebeln</b>" between two kinds of
    /// a further food, which is in the dish either way.
    /// </summary>
    private HashSet<string> OnlyInAlternative(string swap, string canonicalName, string text)
    {
        var offeredParts = OfferedInstead(swap, text);
        if (offeredParts.Count == 0)
        {
            return [];
        }

        var offered = KeysOf(string.Join(", ", offeredParts.Select(p => text[p])));
        offered.ExceptWith(KeysOf(Without(text, offeredParts)));
        offered.ExceptWith(KeysOf(Without(canonicalName, OfferedInstead(swap, canonicalName))));
        return offered;
    }

    /// <summary>
    /// The parts of the text behind a choice whose first option is a food the swap replaces. A part that starts
    /// with the choice ("Zwiebeln, gehackt (oder Lauch)") goes on with the last food in front of it.
    /// </summary>
    private List<Range> OfferedInstead(string swap, string text)
    {
        var offered = new List<Range>();
        if (!ChoiceRegex.IsMatch(text))
        {
            return offered;
        }

        var lastFoodIsReplaced = false;
        foreach (var part in FurtherFoodRegex().EnumerateSplits(text))
        {
            var start = part.Start.Value;
            var clause = text[part];
            var goesOn = ChoiceRegex.Match(clause) is { Success: true } first && string.IsNullOrWhiteSpace(clause[..first.Index]);
            var isReplaced = goesOn && lastFoodIsReplaced;
            var isOffered = false;
            var before = string.Empty;
            foreach (var range in ChoiceRegex.EnumerateSplits(clause))
            {
                var option = clause[range];
                isOffered = JoinsStatesOfOneFood(before, option) ? isOffered : isReplaced;
                if (isOffered)
                {
                    offered.Add((start + range.Start.Value)..(start + range.End.Value));
                }
                else
                {
                    isReplaced |= traits.Match(option).EntriesInLine.Any(e => e.Alternatives.Any(a => a.ToDisplay == swap));
                }

                before = option;
            }

            if (!goesOn && KeysOf(clause).Count > 0)
            {
                lastFoodIsReplaced = isReplaced;
            }
        }

        return offered;
    }

    /// <summary>"Zwiebel <b>1 oder 2</b> Knoblauchzehen" and "Zwiebel, <b>frischer oder getrockneter</b> Knoblauch".</summary>
    private bool JoinsStatesOfOneFood(string before, string after) =>
        (AmountAtEndRegex().IsMatch(before) && AmountAtStartRegex().IsMatch(after))
        || (StateAtEndRegex().Match(before) is { Success: true } last && StateAtStartRegex().Match(after) is { Success: true } next
            && KeysOf(last.Value).Count == 0 && KeysOf(next.Value).Count == 0);

    private HashSet<string> KeysOf(string text) => [.. traits.Match(text).EntriesInLine.Select(e => e.Key)];

    private static string Without(string text, List<Range> parts)
    {
        var rest = new StringBuilder(text);
        foreach (var part in parts)
        {
            for (var i = part.Start.Value; i < part.End.Value; i++)
            {
                rest[i] = ' ';
            }
        }

        return rest.ToString();
    }

    private const string Amount = @"(?:[\d½¼¾⅓⅔]+|(?:ein(?:e[mnrs]?)?|zwei|drei|vier|fünf|sechs)(?!\p{L}))";

    private const string State = @"(?<!\p{L})\p{L}+e[mnrs]?";

    /// <summary>"und/oder" is no choice: <see cref="FurtherFoodRegex"/> takes it first.</summary>
    private static readonly Regex ChoiceRegex = new(
        $@"(?<!\p{{L}})(?:{string.Join('|', TraitMatcher.ChoiceMarkers)})(?!\p{{L}})\.?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Where the next food of the line starts, one that comes along with those in front of it.</summary>
    [GeneratedRegex(
        @"(?<!\p{L})(?:und\s*/\s*oder|oder\s*/\s*und|mit|und|sowie|samt|plus)(?!\p{L})|[()\[\]&+;]|\s[-\u2013]\s|(?<!\d),|,(?!\d)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FurtherFoodRegex();

    [GeneratedRegex($@"(?<!\p{{L}}){Amount}\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AmountAtEndRegex();

    [GeneratedRegex($@"^\s*{Amount}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AmountAtStartRegex();

    [GeneratedRegex($@"{State}(?=\s*$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex StateAtEndRegex();

    [GeneratedRegex($@"(?<=^\s*){State}(?!\p{{L}})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex StateAtStartRegex();
}
