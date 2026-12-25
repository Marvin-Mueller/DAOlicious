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
    private List<string> PartsOf(string line, TraitEntry source, TraitAlternative swap)
    {
        List<string> parts = [string.Empty];
        var text = WithAmountsApart(line);
        var end = 0;
        foreach (Match bracket in LineBracketRegex().Matches(text))
        {
            var before = text[end..bracket.Index];
            Add(PartSeparatorRegex().Split(before));
            var inside = AddedFoodRegex().Replace(bracket.Groups["inside"].Value, "+");
            if (IsNamedLast(before, source, swap))
            {
                Add(IsMadeOf(inside) ? [inside] : (BareCocoa().IsMatch(inside) ? PartSeparatorRegex() : JoiningWordRegex()).Split(inside));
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
    }

    /// <summary>Puts a "+" in front of every amount that a food follows: "Schokolade <b>+</b> 2 EL Kakao", but not "Soba 200 g (Buchweizen)".</summary>
    private string WithAmountsApart(string text) =>
        AmountRegex().Replace(text, amount =>
            traits.Match(UntilNextPart().Match(text, amount.Index + amount.Length).Value).EntriesInLine.Any(e => !IsPackOrWholeGrain(e))
                ? $" + {amount.Value}"
                : amount.Value);

    /// <summary>Words of the trait list that name no food of their own ("Hirse 1 <b>Dose</b>").</summary>
    private static bool IsPackOrWholeGrain(TraitEntry entry) => entry.Key is "dose" or "dosen" or "buechse" or "buechsen" or "konserve" or "vollkorn";

    /// <summary>
    /// The line without a soy sauce that is named twice, by its kind and by what it is made of ("Ponzu (Sojasauce)",
    /// "Teriyaki Sauce (Sojasauce und Zucker)", "Ponzu-Sojasauce"). Anywhere else another soy sauce is a food of its own,
    /// also next to such a pair ("Ponzu (Sojasauce) und Sojasauce"). The name may hold nothing but sauces: in
    /// "Erdnuss-Sojasauce" and "Teriyaki-Tofu (Sojasauce)" the other food must stay visible.
    /// </summary>
    private string WithoutSauceNamedTwice(string text, TraitEntry source)
    {
        if (!SoySauces.Contains(source.Key))
        {
            return text;
        }

        var rest = SauceNamedTwice().Replace(text, sauce => IsMadeOfSoySauce(sauce.Groups["inside"]) && Names(sauce.Value, source) ? " " : sauce.Value);
        return NamesASoySauce(rest) ? text : rest;
    }

    private bool IsMadeOfSoySauce(Group bracket) => !bracket.Success || (NamesASoySauce(bracket.Value) && IsMadeOf(bracket.Value));

    private bool NamesASoySauce(string text) => traits.Match(text).EntriesInLine.Any(e => SoySauces.Contains(e.Key));

    /// <summary>
    /// Whether a bracket lists raw materials and nothing else. An unknown word, a state, a place or an amount
    /// makes it a list of foods, which is the strict side.
    /// </summary>
    private static bool IsMadeOf(string inside) => ListSeparator().Split(inside).All(RawMaterialRegex().IsMatch);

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

    [GeneratedRegex(@"\((?<inside>[^()]*)(?:\)|$)", RegexOptions.CultureInvariant)]
    private static partial Regex LineBracketRegex();

    /// <summary>What stands between two foods. A comma does not when a description follows ("Soba, aus Buchweizen", "Buchweizenmehl, Vollkorn").</summary>
    [GeneratedRegex(@"\b(?:mit|und|sowie|samt|plus|oder|in|auf)\b|[+&/]|\s[-\u2013]\s|[,;](?!\s*(?:aus\b|vollkorn\s*(?:$|[,;])))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PartSeparatorRegex();

    [GeneratedRegex(@"\b(?:mit|und|sowie|samt|plus|oder|in|auf)\b|[+&/]|\s[-\u2013]\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JoiningWordRegex();

    /// <summary>"Schokolade (gehackt, <b>Kakao</b>)" is a second food, "Schokolade (Zucker, Kakaomasse)" is not.</summary>
    [GeneratedRegex(@"\bkakao\b(?!-)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BareCocoa();

    [GeneratedRegex(@"^\s*(?:(?:mit|und|sowie|samt|plus|oder|in|auf|dazu|extra|zusätzlich|etwas|wenig)\b|[+&/])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AddedFoodRegex();

    /// <summary>One raw material of a sauce, a chocolate, a pasta or a plant drink, with its share at most.</summary>
    [GeneratedRegex("""
        ^\s*(?:aus\s+)?(?:bio-?\s*)?
        (?:\p{L}*(?:wasser|zucker|salz|essig|alkohol|milchpulver|weizen|gerste|mais|reis)|vanille|vanillin|mirin|sake|zitronensaft|yuzusaft
        |kakao(?:-?butter|-?masse|-?bohnen)|soja(?:-?bohnen?)?|buchweizen(?:-?mehl)?|weizenmehl|hafer|hirse
        |(?:soja|teriyaki)\s?-?(?:sauce|so(?:ss|ß)e)|shoyu|tamari|ponzu)
        \s*(?:\d+\s*%)?\s*$
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex RawMaterialRegex();

    [GeneratedRegex(@"[,;/&+]|\bund\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ListSeparator();

    /// <summary>What an amount can belong to: "2 EL <b>Ponzu</b>, Salz", but not "1 l <b>aus Sojabohnen</b>".</summary>
    [GeneratedRegex(@"\G(?:(?!\b(?:mit|und|sowie|samt|plus|oder|in|auf|aus)\b)[^,;()+&/])*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UntilNextPart();

    private const string SoySauceName =
        @"(?:soja[\s-]?(?:sauce|so(?:ss|ß)e)|shoyu|tamari|ponzu|teriyaki|kecap)(?:[\s-]?(?:sauce|so(?:ss|ß)e|marinade|glasur|manis|asin))?";

    /// <summary>A name made of soy sauces only, with a bracket behind it or a second sauce in it.</summary>
    [GeneratedRegex(
        $@"(?<![\p{{L}}-])(?:bio-)?{SoySauceName}(?:(?:-{SoySauceName})*\s*\((?<inside>[^()]*)(?:\)|$)|(?:-{SoySauceName})+(?![\p{{L}}-]))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SauceNamedTwice();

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
