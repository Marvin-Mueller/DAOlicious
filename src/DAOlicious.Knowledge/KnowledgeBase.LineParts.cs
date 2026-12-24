using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>The foods of a line one by one, to tell a second food from a word about the first ("Soba (Buchweizen)").</summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// The line split between its foods. A bracket belongs to <paramref name="source"/> only right behind it, where it says
    /// what the food is made of ("Sojasauce (aus Weizen und Sojabohnen)"). Behind any other word it lists foods
    /// ("Topping (Schokolade und Kakao)").
    /// </summary>
    private List<string> PartsOf(string text, TraitEntry source, TraitAlternative swap)
    {
        List<string> parts = [string.Empty];
        var end = 0;
        foreach (Match bracket in LineBracketRegex().Matches(text))
        {
            var before = text[end..bracket.Index];
            Add(PartSeparatorRegex().Split(before));
            var inside = bracket.Groups["inside"].Value;
            if (IsNamedLast(before, source, swap))
            {
                AddWhatItIsMadeOf(inside);
            }
            else
            {
                Add((Names(inside, source) ? PartSeparatorRegex() : JoiningWordRegex()).Split(inside));
            }

            end = bracket.Index + bracket.Length;
        }

        Add(PartSeparatorRegex().Split(text[end..]));
        return parts;

        void Add(string[] pieces)
        {
            parts[^1] += $" {pieces[0]}";
            parts.AddRange(pieces[1..]);
        }

        void AddWhatItIsMadeOf(string inside)
        {
            var pieces = PartSeparatorRegex().Split(inside);
            if (AddedFoodRegex().IsMatch(inside) || !IsRawMaterial(pieces[0]))
            {
                // "(mit Linsen)", "(gehackt und Kakao)": no list of raw materials
                Add(JoiningWordRegex().Split(AddedFoodRegex().Replace(inside, "+")));
                return;
            }

            var ofItsOwn = pieces.ToLookup(p => AmountRegex().IsMatch(p));
            parts[^1] += $" {string.Join(", ", ofItsOwn[false])}";
            parts.InsertRange(parts.Count - 1, ofItsOwn[true]);
        }
    }

    private bool Names(string text, TraitEntry source) => traits.Match(text).EntriesInLine.Any(e => e.Key == source.Key);

    /// <summary>Whether the text ends with the food: "Zartbitter Schokolade", "Teriyaki Sauce", but not "Schokoladen Topping".</summary>
    private bool IsNamedLast(string text, TraitEntry source, TraitAlternative swap)
    {
        var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return words.Length > 0 && (Names(words[^1], source)
            || (words.Length > 1 && Names($"{words[^2]} {words[^1]}", source)
                && (KindOfFoodRegex().IsMatch(words[^1])
                    || traits.Match(words[^1]).EntriesInLine.Any(e => e.Alternatives.Any(a => a.ToDisplay == swap.ToDisplay)))));
    }

    /// <summary>What a list of raw materials can begin with; a state ("gehackt", "hell") does not begin one.</summary>
    private bool IsRawMaterial(string piece) => RawMaterialRegex().IsMatch(piece) || traits.Match(piece).EntriesInLine.Count > 0;

    [GeneratedRegex(@"\((?<inside>[^()]*)(?:\)|$)", RegexOptions.CultureInvariant)]
    private static partial Regex LineBracketRegex();

    /// <summary>What stands between two foods. A comma does not when a description follows ("Soba, aus Buchweizen", "Buchweizenmehl, Vollkorn").</summary>
    [GeneratedRegex(@"\b(?:mit|und|sowie|samt|plus|oder|in|auf)\b|[+&/]|\s[-\u2013]\s|[,;](?!\s*(?:aus\b|vollkorn\s*(?:$|[,;])))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PartSeparatorRegex();

    [GeneratedRegex(@"\b(?:mit|und|sowie|samt|plus|oder|in|auf)\b|[+&/]|\s[-\u2013]\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JoiningWordRegex();

    [GeneratedRegex(@"^\s*(?:(?:mit|und|sowie|samt|plus|oder|in|auf|dazu|extra|zusätzlich|etwas|wenig)\b|[+&/])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AddedFoodRegex();

    [GeneratedRegex(@"^\s*(?:aus\b|\p{L}*(?:wasser|zucker|salz|butter|milchpulver|milch|vanille|vanillin|alkohol|essig|weizen|gerste|mais|reis)\s*$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RawMaterialRegex();

    [GeneratedRegex(@"^(?:sauce|so(?:ss|ß)e|nudeln?|flocken|mehl)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex KindOfFoodRegex();

    /// <summary>An amount in figures or words; a percentage is a share, not an amount.</summary>
    [GeneratedRegex("""
        [½⅓⅔¼¾⅕⅖⅗⅘⅙⅚⅛⅜⅝⅞] | \d(?![\d.,]*\s*(?:%|prozent))
        | \b(?:eine?[nmrs]?|zwei|drei|vier|fünf|sechs|sieben|acht|neun|zehn|halbe?[nmrs]?|viertel|paar|handvoll|prisen?|msp|messerspitzen?|schuss|bisschen
           |etwas|wenig|viel|extra|zusätzlich|dazu|\p{L}*löffel\p{L}*|el|tl)\b
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex AmountRegex();
}
