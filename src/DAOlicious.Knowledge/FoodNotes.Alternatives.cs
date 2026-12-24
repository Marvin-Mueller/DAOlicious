using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

public static partial class FoodNotes
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    /// <summary>The slash of "1/2" and the "oder" of "mit oder ohne" join no foods.</summary>
    private const string AlternativeJoiner =
        @"(?:(?<!\d\s*)/|/(?!\s*\d)|(?<![\p{L}-]|(?<!\p{L})mit\s+)(?:oder|bzw\.?|beziehungsweise|alternativ|wahlweise|ersatzweise)(?![\p{L}-]|\s+ohne(?!\p{L})))";

    /// <summary>
    /// What the line says of each alternative of "Gurken (mit Sellerie) oder Tomaten", in the order of
    /// <paramref name="alternatives"/>: the piece of the line from its joiner to the next one. What follows a
    /// comma behind the last one may be meant for any of them, so all get it. When an alternative is not
    /// found, all get every note of the line: the caller only adds what a note names, so one read too much is
    /// the safer mistake.
    /// </summary>
    public static IReadOnlyList<string> OfAlternatives(string? rawText, IReadOnlyList<string> alternatives)
    {
        ArgumentNullException.ThrowIfNull(alternatives);
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return [.. alternatives.Select(_ => string.Empty)];
        }

        var withoutBrackets = WithoutBrackets(rawText);
        var pieces = new List<(int Start, bool InBracket)>();
        var end = 0;
        foreach (var alternative in alternatives)
        {
            // "Weisswein (oder Brühe)": the alternative itself may stand in the bracket.
            var outside = Span(withoutBrackets, alternative, end);
            if ((outside ?? Span(rawText, alternative, end)) is not { } span)
            {
                if (OfChoiceInside(rawText, withoutBrackets, alternatives) is { } inside)
                {
                    return inside;
                }

                var notes = NotesOfTheLine(rawText, withoutBrackets, alternatives);
                return [.. alternatives.Select(_ => notes)];
            }

            pieces.Add((pieces.Count == 0 ? 0 : StartOfNext(rawText, end, span.Start), outside is null));
            end = span.End;
        }

        var comma = Comma().Match(withoutBrackets, end);
        var behind = comma.Success ? rawText[comma.Index..] : string.Empty;
        return [.. pieces.Select((piece, i) => i == pieces.Count - 1
            ? rawText[piece.Start..]
            : rawText[piece.Start..pieces[i + 1].Start].TrimEnd(' ', '(') + BehindBrackets(rawText, pieces, i) + behind)];
    }

    /// <summary>
    /// Where the piece of the next alternative begins: at the joiner in front of it, so that "Tomaten oder
    /// (mit Sellerie) Gurken" leaves the note with the gherkins. A note of the food in front may hold an "oder" of
    /// its own ("Gurken, mit Dill oder Sellerie, oder Tomaten"), then the last joiner counts.
    /// </summary>
    private static int StartOfNext(string rawText, int from, int food)
    {
        var between = WithoutBrackets(rawText[from..food]);
        var joiners = Joiners().Matches(between);
        return joiners.Count == 0 ? food
            : from + (string.IsNullOrWhiteSpace(between[..joiners[0].Index].TrimEnd(' ', '(')) ? joiners[0] : joiners[^1]).Index;
    }

    /// <summary>"Essiggurken (oder Tomaten) mit Sellerie": what follows the bracket is said of the food in front of it.</summary>
    private static string BehindBrackets(string rawText, List<(int Start, bool InBracket)> pieces, int index)
    {
        var next = index + 1;
        while (next < pieces.Count - 1 && pieces[next + 1].InBracket)
        {
            next++;
        }

        if (pieces[index].InBracket || !pieces[next].InBracket)
        {
            return string.Empty;
        }

        var piece = rawText[pieces[next].Start..(next == pieces.Count - 1 ? rawText.Length : pieces[next + 1].Start)];
        var close = piece.IndexOf(')', StringComparison.Ordinal);
        return close < 0 ? string.Empty : " " + piece[(close + 1)..];
    }

    /// <summary>
    /// "Reis (oder 1 Dose Mais) und Zucchini": the bracket stands inside the first alternative "reis und zucchini".
    /// Each food of the bracket gets its own piece of it, the foods around it the rest of the line. Only the food right
    /// in front makes way for a pick, so what is said of the others counts for the picks too. Null for any other line.
    /// </summary>
    private static List<string>? OfChoiceInside(string rawText, string withoutBrackets, IReadOnlyList<string> alternatives)
    {
        var around = Joiner().Replace(alternatives[0], " "); // the line may write "+" or a comma for "und"
        if (Span(withoutBrackets, around, 0) is null || ChoiceBracket().Match(rawText) is not { Success: true } bracket)
        {
            return null;
        }

        var offered = bracket.Groups["offered"].Value;
        var starts = new List<int>();
        var end = 0;
        foreach (var alternative in alternatives.Skip(1))
        {
            if (Span(offered, alternative, end) is not { } span)
            {
                return null;
            }

            starts.Add(starts.Count == 0 ? 0 : StartOfNext(offered, end, span.Start));
            end = span.End;
        }

        var inFront = OtherFoodsInFront().Match(withoutBrackets[..bracket.Index]).Length;
        var staying = $" {rawText[(bracket.Index + bracket.Length)..]} {rawText[..inFront]}";
        return [
            rawText.Remove(bracket.Index, bracket.Length),
            .. starts.Select((start, i) => offered[start..(i + 1 < starts.Count ? starts[i + 1] : offered.Length)] + staying),
        ];
    }

    /// <summary>
    /// Every note in brackets and what follows the first comma, without the alternatives themselves: a pick must
    /// not carry the load of the other food.
    /// </summary>
    private static string NotesOfTheLine(string rawText, string withoutBrackets, IReadOnlyList<string> alternatives)
    {
        var line = rawText.ToCharArray();
        foreach (var alternative in alternatives)
        {
            if (WordsOf(withoutBrackets, alternative, 0) is { } words)
            {
                words.ForEach(w => Array.Fill(line, ' ', w.Start, w.End - w.Start));
            }
        }

        // One the line spells differently from its name: whatever stands behind the joiner, up to its own note.
        var text = UnfoundAlternative().Replace(new string(line), m => new string(' ', m.Length));
        var comma = Comma().Match(withoutBrackets);
        return string.Join(' ', Brackets().Matches(comma.Success ? text[..comma.Index] : text).Select(n => n.Value))
            + (comma.Success ? text[comma.Index..] : string.Empty);
    }

    private static (int Start, int End)? Span(string text, string food, int from) =>
        WordsOf(text, food, from) is [var first, ..] words ? (first.Start, words[^1].End) : null;

    /// <summary>
    /// Where the words of a food stand in the line, one after the other; null when one is missing. The parser writes
    /// some foods in the singular ("Gurken/Äpfel" is "gurke oder apfel"), so a word may have a short ending more
    /// and an umlaut. The "und" of the name may be a "+", "plus" or comma in the line and its "mit" a "samt",
    /// so neither is looked for.
    /// </summary>
    private static List<(int Start, int End)>? WordsOf(string text, string food, int from)
    {
        var plain = WithoutUmlauts(text);
        var found = new List<(int Start, int End)>();
        foreach (Match word in Words().Matches(WithoutUmlauts(food)))
        {
            if (word.Value is "und" or "&" or "mit")
            {
                continue;
            }

            var match = Regex.Match(plain[from..], $@"(?<!\p{{L}}){Regex.Escape(word.Value)}(?:e|n|en|er|s)?(?!\p{{L}})", Options);
            if (!match.Success)
            {
                return null;
            }

            found.Add((from + match.Index, from + match.Index + match.Length));
            from = found[^1].End;
        }

        return found.Count == 0 ? null : found;
    }

    /// <summary>Same length, so that positions fit both.</summary>
    private static string WithoutUmlauts(string text) => text
        .Replace('ä', 'a').Replace('ö', 'o').Replace('ü', 'u')
        .Replace('Ä', 'A').Replace('Ö', 'O').Replace('Ü', 'U');

    /// <summary>"(oder Mais (Dose))", with one more bracket inside.</summary>
    [GeneratedRegex(@"\((?<offered>\s*(?:oder|bzw|beziehungsweise|alternativ|wahlweise|ersatzweise)(?!\p{L})(?:[^()]|\([^()]*\))*)\)", Options)]
    private static partial Regex ChoiceBracket();

    /// <summary>"Gurken und " of "Gurken und Zucchini": up to the last joiner or comma.</summary>
    [GeneratedRegex(@"^.*(?:(?<!\p{L})(?:und|plus|sowie|u)(?!\p{L})|[+&]|(?<!\d),|,(?!\d))", Options | RegexOptions.Singleline)]
    private static partial Regex OtherFoodsInFront();

    [GeneratedRegex(AlternativeJoiner, Options)]
    private static partial Regex Joiners();

    /// <summary>The "oder" behind a "mit" ("mit Dill oder Sellerie") belongs to the note.</summary>
    [GeneratedRegex(@"(?<=(?:^|[,(])(?:(?!(?<!\p{L})mit(?!\p{L}))[^,()])*)" + AlternativeJoiner + @"(?:(?!\smit\s)[^,()])*", Options)]
    private static partial Regex UnfoundAlternative();

    /// <summary>Not the one of "1,5 kg".</summary>
    [GeneratedRegex(@"(?<!\d),|,(?!\d)")]
    private static partial Regex Comma();
}
