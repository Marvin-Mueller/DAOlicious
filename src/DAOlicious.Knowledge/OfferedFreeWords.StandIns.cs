using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// "Butter (<b>vegan:</b> Margarine)": the word tells who takes the stand-in behind it and says nothing about the butter,
/// which still holds its milk. Such a line is read without the stand-in as well, and the strictest reading counts, so
/// what the stand-in brings stays on the line too. Only a mark or wording that hands over to another food makes a
/// word such a hint: "Butter (vegan)" and "Butter (vegan, weich)" are vegan.
/// </summary>
internal static partial class OfferedFreeWords
{
    private const int MostStandIns = 5;

    /// <summary>Bounds for lines of any length: no recipe line says more, and reading on would take ever longer.</summary>
    private const int MostWords = 20;

    private const int LongestHint = 120;

    /// <summary>
    /// The other ways to read a line with a stand-in, none for any other line: the food without it, and outside of brackets,
    /// where nothing tells whether a food behind the stand-in belongs to it, with the stand-in as one more food.
    /// </summary>
    /// <param name="isFood">Tells a food from a note: "vegan - Margarine" names a stand-in, "vegan - weich" does not.</param>
    public static IEnumerable<(string Name, string Line)> ReadingsWithoutStandIn(string canonicalName, string rawText, Func<string, bool> isFood)
    {
        // "Butter (oder vegan: Margarine)": the two are rated one by one already.
        var isChoice = ChoiceRegex().IsMatch(canonicalName);
        var line = Without(rawText, asFood: false);
        var name = Without(canonicalName, asFood: false);

        // "Vegan: Butter" names no food in front that the word could be wrong about.
        if ((line == rawText && name == canonicalName) || !HasLetterRegex().IsMatch(name) || !HasLetterRegex().IsMatch(line))
        {
            return [];
        }

        var (nameWithIt, lineWithIt) = (Without(canonicalName, asFood: true), Without(rawText, asFood: true));
        return (line == lineWithIt && name == nameWithIt, FreeWordRegex().IsMatch(lineWithIt)) switch
        {
            (true, _) => [(name, line)],
            (_, false) => [(nameWithIt, lineWithIt)],

            // "Butter, vegan: vegane Margarine": with the stand-in its own word could free the butter again.
            _ => [(name, line), (nameWithIt, lineWithIt)],
        };

        string Without(string text, bool asFood)
        {
            return WithoutStandIns(text, isFood, isChoice, asFood);
        }
    }

    private static string WithoutStandIns(string text, Func<string, bool> isFood, bool isChoice, bool asFood)
    {
        var rest = text;
        for (var i = 0; i < MostStandIns && StandInOf(rest, isFood, isChoice) is { } standIn; i++)
        {
            var front = rest[..standIn.Start].TrimEnd(' ', ',', ';', ':', '-', '–', '—', '*', '|', '/', '.', '=');
            var isWholeNote = front is [.., '(' or '['];
            rest = (standIn.InBrackets, asFood) switch
            {
                (true, _) when isWholeNote => $"{front[..^1].TrimEnd()} {rest[(standIn.End + (standIn.End < rest.Length ? 1 : 0))..].TrimStart()}",
                (true, _) => front + rest[standIn.End..],
                (false, true) => $"{front}, {rest[standIn.Food..]}",
                (false, false) => front,
            };
        }

        return rest == text ? text : Tidy(rest);
    }

    /// <summary>Where the hint starts, where its food starts and where both end.</summary>
    private readonly record struct StandIn(int Start, int Food, int End, bool InBrackets);

    private static StandIn? StandInOf(string text, Func<string, bool> isFood, bool isChoice)
    {
        foreach (var word in FreeWordRegex().Matches(text).Take(MostWords))
        {
            var open = OpenBracketBefore(text, word.Index);
            var end = open < 0 ? text.Length : CloseOf(text, open);
            var start = StartOfHint(text, open + 1, word.Index);
            if (isChoice && PickInFrontRegex().IsMatch(text.AsSpan(start, word.Index - start)))
            {
                continue;
            }

            if (FoodBehind(text[..end], start, word, isFood) is { } food)
            {
                return new StandIn(start, food, end, open >= 0);
            }

            // "Butter (Margarine für vegan)": the stand-in stands in front of its hint.
            if (open >= 0 && start < word.Index && ForWhomRegex().IsMatch(text[start..word.Index]) && isFood(FirstFoodOf(text[(open + 1)..start])))
            {
                return new StandIn(open + 1, open + 1, end, InBrackets: true);
            }
        }

        return null;
    }

    /// <summary>Where the food behind the hint starts, null when the word is about the food in front of it.</summary>
    private static int? FoodBehind(string text, int start, Match word, Func<string, bool> isFood)
    {
        var hint = HintRegex().Match(text, word.Index + word.Length);
        var food = hint.Index + hint.Length;
        var rest = text[food..];
        if (!HasLetterOrDigitRegex().IsMatch(rest))
        {
            return null;
        }

        var isForWhom = ForWhomRegex().IsMatch(text[start..word.Index]) && !InflectedAdjectiveRegex().IsMatch(word.Value);
        var namesTheCase = hint.Groups["kind"].Success || hint.Groups["people"].Success || isForWhom;
        var handsOver = hint switch
        {
            _ when hint.Groups["mark"].Success => true,
            _ when hint.Groups["comma"].Success => isForWhom && isFood(FirstFoodOf(rest)),
            _ when hint.Groups["weak"].Success || hint.Groups["filler"].Success => isFood(FirstFoodOf(rest)),
            _ => InsteadRegex().IsMatch(rest) || (namesTheCase && !AboutTheFoodRegex().IsMatch(rest)),
        };
        return handsOver ? food : null;
    }

    /// <summary>"für eine vegane und glutenfreie": all words in front that belong to the hint, back to the food or the bracket.</summary>
    private static int StartOfHint(string text, int from, int wordStart)
    {
        from = Math.Max(from, wordStart - LongestHint);
        var start = wordStart;
        foreach (var token in TokenRegex().Matches(text[from..wordStart]).Reverse())
        {
            if (!LeadingHintRegex().IsMatch(token.Value) && !(token.Value is [.., '-'] || FreeWordRegex().IsMatch(token.Value)))
            {
                break;
            }

            start = from + token.Index;
        }

        return start;
    }

    private static int OpenBracketBefore(string text, int index)
    {
        var depth = 0;
        for (var i = index - 1; i >= 0; i--)
        {
            depth += text[i] switch { ')' or ']' => 1, '(' or '[' => -1, _ => 0 };
            if (depth < 0)
            {
                return i;
            }
        }

        return -1;
    }

    private static int CloseOf(string text, int open)
    {
        var depth = 0;
        for (var i = open; i < text.Length; i++)
        {
            depth += text[i] switch { '(' or '[' => 1, ')' or ']' => -1, _ => 0 };
            if (depth == 0)
            {
                return i;
            }
        }

        return text.Length;
    }

    /// <summary>"80 g weiche Margarine, gewürfelt" as "weiche Margarine". "3,5 % Fett" is a note and no food.</summary>
    private static string FirstFoodOf(string text) => FirstFoodRegex().Match(text).Groups["food"].Value.Trim();

    /// <summary>What stands between the word and the stand-in: "vegan<b>e Variante:</b> Margarine", "Veganer<b>:innen nehmen</b> Margarine".</summary>
    [GeneratedRegex(@"\G(?:(?<people>[:*/_]?-?innen(?!\p{L}))|\s{0,3}(?<kind>(?:variante|version|variation|fassung|alternative|option|ausführung|zubereitung|ernährung|küche|kost|gäste|esser|ersatz)(?!\p{L})))?"
        + @"\s{0,3}(?<filler>(?:(?:auch|alternativ|ggf\.?|evtl\.?|geht|dann|hier|einfach|eher|gerne?)(?!\p{L})\s{0,3}){1,3})?(?:(?<mark>[:=→⇒➔➜➡>?]|[-–]{1,2}>)[\s>]{0,3}|(?<weak>[-–—;/|])\s{0,3}|(?<comma>,)\s{0,3})?", Options)]
    private static partial Regex HintRegex();

    /// <summary>"Butter (vegan <b>durch</b> Margarine ersetzen)", "Butter (Veganer <b>nehmen</b> Margarine)": nothing but a hint reads like that.</summary>
    [GeneratedRegex(@"\A(?:durch|ersetz|austausch|weglassen|weggelassen|entfällt|stattdessen|dafür|nehmen|nimmt|nimm|verwenden\s+\p{L}|benutzen\s+\p{L}|lassen|tauschen|greifen|können)", Options)]
    private static partial Regex InsteadRegex();

    /// <summary>"vegane Variante <b>aus Cashews</b>", "für Veganer <b>geeignet</b>": more about the food itself, no other one.</summary>
    [GeneratedRegex(@"\A(?:[,.;)]|(?:aus|von|vom|zu[mr]?|für|und|oder|z\.?\s?b|geeignet|passend|okay|ok|verwenden|benutzen|kaufen|wählen)(?!\p{L}))", Options)]
    private static partial Regex AboutTheFoodRegex();

    /// <summary>"für", "wenn", "bei einer": whom or which case the word names.</summary>
    [GeneratedRegex(@"(?<!\p{L})(?:für|fuer|wenn|falls|wer|bei|als)(?!\p{L})", Options)]
    private static partial Regex ForWhomRegex();

    [GeneratedRegex(@"\A(?:oder|bzw|alternativ|alternative)(?!\p{L})", Options)]
    private static partial Regex PickInFrontRegex();

    /// <summary>"Für Veganer" are people, "für vegane Kekse" are not: only there a food follows the word it belongs to.</summary>
    [GeneratedRegex(@"e[mns]?\z", Options)]
    private static partial Regex InflectedAdjectiveRegex();

    [GeneratedRegex(@"\A(?:für|fuer|wenn|falls|wer|bei|als|in|es|und|oder|bzw|sowie|alternativ|alternative|variante|version|option|auch|eine?[mnrs]?|die|der|das|den|dem|alle|unsere|mag|möchte|will|hinweis|tipp|ggf|evtl)\z", Options)]
    private static partial Regex LeadingHintRegex();

    [GeneratedRegex(@"\p{L}+-?|\d+")]
    private static partial Regex TokenRegex();

    [GeneratedRegex(@"\A[\s\d.,/½¼¾–-]{0,20}(?:(?:kg|g|ml|cl|dl|l|el|tl|stk|stück)(?!\p{L})\.?\s{0,3})?(?<food>[^,;()\[\]/:%]{0,60}?)\s{0,3}(?:[,;()\[\]/:]|(?<!\p{L})(?:oder|und|bzw)(?!\p{L})|\z)", Options)]
    private static partial Regex FirstFoodRegex();

    [GeneratedRegex(@"\p{L}{2}")]
    private static partial Regex HasLetterRegex();

    [GeneratedRegex(@"[\p{L}\d]")]
    private static partial Regex HasLetterOrDigitRegex();
}
