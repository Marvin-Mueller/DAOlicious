using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

public static partial class FoodNotes
{
    /// <summary>
    /// What the line says of each alternative of "Gurken (mit Sellerie) oder Tomaten", in the order of
    /// <paramref name="alternatives"/>: the piece of the line it stands in. What follows a comma behind the
    /// last one may be meant for any of them, so all get it. When an alternative is not found, all get every
    /// note of the line: the caller only adds what a note names, so one read too much is the safer mistake.
    /// </summary>
    public static IReadOnlyList<string> OfAlternatives(string? rawText, IReadOnlyList<string> alternatives)
    {
        ArgumentNullException.ThrowIfNull(alternatives);
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return [.. alternatives.Select(_ => string.Empty)];
        }

        var withoutBrackets = WithoutBrackets(rawText);
        var starts = new List<int>();
        var end = 0;
        foreach (var alternative in alternatives)
        {
            // "Weisswein (oder Brühe)": the alternative itself may stand in the bracket.
            if ((Span(withoutBrackets, alternative, end) ?? Span(rawText, alternative, end)) is not { } span)
            {
                var notes = NotesOfTheLine(rawText, withoutBrackets);
                return [.. alternatives.Select(_ => notes)];
            }

            starts.Add(starts.Count == 0 ? 0 : span.Start);
            end = span.End;
        }

        var comma = withoutBrackets.IndexOf(',', end, StringComparison.Ordinal);
        var behind = comma < 0 ? string.Empty : rawText[comma..];
        return [.. starts.Select((start, i) => i == starts.Count - 1
            ? rawText[start..]
            : JoinerAtTheEnd().Replace(rawText[start..starts[i + 1]], string.Empty) + behind)];
    }

    /// <summary>Every note in brackets that does not name an alternative itself, and what follows the first comma.</summary>
    private static string NotesOfTheLine(string rawText, string withoutBrackets)
    {
        var comma = withoutBrackets.IndexOf(',', StringComparison.Ordinal);
        return string.Join(' ', Brackets().Matches(comma < 0 ? rawText : rawText[..comma])
            .Select(n => n.Value).Where(n => !JoinerInBracket().IsMatch(n)))
            + (comma < 0 ? string.Empty : rawText[comma..]);
    }

    /// <summary>
    /// Where the words of a food stand in the line, one after the other. The parser writes some foods in the
    /// singular ("Gurken/Tomaten" is "gurke oder tomate"), so a word may have a short ending more.
    /// </summary>
    private static (int Start, int End)? Span(string text, string food, int from)
    {
        var start = -1;
        var end = from;
        foreach (Match word in Words().Matches(food))
        {
            var found = Regex.Match(text[end..], $@"(?<!\p{{L}}){Regex.Escape(word.Value)}(?:e|n|en|er|s)?(?!\p{{L}})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (!found.Success)
            {
                return null;
            }

            start = start < 0 ? end + found.Index : start;
            end += found.Index + found.Length;
        }

        return start < 0 ? null : (start, end);
    }

    /// <summary>"(oder " or "/ 3 " between two alternatives: the joiner, an open bracket and the amount of the next one.</summary>
    [GeneratedRegex(@"[\s(]*(?:/|(?<!\p{L})(?:oder|bzw\.?)(?!\p{L}))[^()]*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JoinerAtTheEnd();

    [GeneratedRegex(@"^\(\s*(?:oder|bzw|alternativ)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JoinerInBracket();
}
