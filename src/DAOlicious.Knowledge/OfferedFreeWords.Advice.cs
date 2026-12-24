using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// What advice next to a free-from word speaks of. "Mehl, am besten glutenfrei" recommends the word, so it frees
/// nothing. In "Brot, selbst gebacken am besten, glutenfrei" and "Hackfleisch, vegan (Empfehlung: Rügenwalder)" the
/// advice is about something else and the word stays certain. This is code and not part of the patterns, because
/// those are repeated in eight generated expressions.
/// </summary>
internal static partial class OfferedFreeWords
{
    /// <summary>What the cook of the recipe takes is advice as well: "Mehl, ich nehme glutenfreies".</summary>
    private const string Recommended = Preferred
        + @"|m(?:ö|oe)gl(?=\.)|vorzugsw(?=\.)|bevorzugterweise|(?:optimal|ideal|empfehlenswert)(?:\s+(?:ist|sind|w(?:ä|ae)ren?))?|empfohlen(?:erweise)?|empfehlung"
        + @"|(?:ich|wir)\s+(?:nehmen?|verwenden?|benutzen?|empfehlen?)|bei\s+(?:mir|uns)";

    /// <summary>"am besten <b>eignet sich</b> glutenfreies", "ich nehme <b>immer</b> glutenfreies".</summary>
    private const string Suits = @"(?:\s{1,3}(?:ist|sind|w(?:ä|ae)ren?|passt|nimmt\s{1,3}(?:man|ihr)|eigne[nt]\s{1,3}sich|immer|stets|meist(?:ens)?|gerne?))?";

    /// <summary>"am besten <b>frisch und</b> glutenfrei" and "am besten <b>feines</b> glutenfreies" recommend both. Only words that name no food: they go with the offer.</summary>
    private const string AlsoRecommended = @"(?:[.:]?\s{1,3}(?:(?:bio|öko|oeko|frisch|regional|saisonal|hochwertig|fein|grob|zart|mild|natur|griechisch|(?:selbst|haus)\s?ge(?:macht|backen))(?:e[mnrs]?)?|\d[\d.,]{0,3}\s?%(?:\s{1,3}fett)?)(?:\s{1,3}(?:und|oder|sowie|bzw\.?|&))?(?=\s{1,3}\p{L}))?";

    /// <summary>How far back the words are read that advice may speak of. The bound keeps long lines cheap.</summary>
    private const int AdviceReach = 80;

    private static string DropInFront(string text, string cutOff)
    {
        var droppedUpTo = 0;
        return InFrontRegex().Replace(text, Rest);

        string Rest(Match offer)
        {
            var advice = offer.Groups["advice"];
            if (IsClear(offer, text) || (advice.Success && RepeatsCertainWord(offer, text, droppedUpTo)))
            {
                return offer.Value;
            }

            if (advice.Success && IsAboutSomethingElse(offer, text))
            {
                // Behind it the line may still offer the word: "Mehl, Type 405 am besten, auch glutenfrei".
                var end = advice.Index + advice.Length - offer.Index;
                return offer.Value[..end] + DropInFront(offer.Value[end..], cutOff);
            }

            droppedUpTo = offer.Index + offer.Length;
            return WithCutOff(offer, " ", cutOff);
        }
    }

    private static bool IsAboutSomethingElse(Match offer, string text)
    {
        var advice = offer.Groups["advice"];
        var inFront = Before(advice.Index, text);
        return (text.AsSpan(advice.Index + advice.Length).TrimStart(". ") is [',' or ')' or '(' or '–' or '-', ..] && HasWordsOfItsOwn(inFront))
            || (PlainWordAndRegex().IsMatch(advice.Value) && LongWordRegex().IsMatch(inFront) && NamesFoodRegex().IsMatch(text, offer.Index + offer.Length));
    }

    /// <summary>
    /// True for "Brot, selbst gebacken" in front of the advice. Not for "Mehl," or "Mehl, unsere", where the advice starts its
    /// part of the line, nor for a food alone ("Mehl am besten (glutenfrei)"): there it introduces the free-from word.
    /// </summary>
    private static bool HasWordsOfItsOwn(string inFront)
    {
        var start = PartStartRegex().Match(inFront);
        return LongWordRegex().Count(inFront, start.Index + start.Length) > (start.Success ? 0 : 1);
    }

    /// <summary>"glutenfreie Nudeln, am besten glutenfreie Spaghetti": the recommended variety takes nothing back.</summary>
    private static bool RepeatsCertainWord(Match offer, string text, int droppedUpTo)
    {
        var end = offer.Groups["advice"].Index;
        var inFront = Before(end, text);
        var said = SaidInFrontRegex().Match(inFront);
        return said.Success
            && end - inFront.Length + said.Index >= droppedUpTo
            && !BehindRegex().IsMatch(said.Value)
            && !FreeStems(offer.Groups["free"].Value).Except(FreeStems(said.Value)).Any();
    }

    private static string Before(int index, string text) => text[Math.Max(0, index - AdviceReach)..index];

    /// <summary>
    /// True where advice behind the word names a product or goes on: "vegan (Empfehlung: Rügenwalder)", "vegan (wir nehmen, was
    /// da ist)", "glutenfrei, mögl. fein". A note of its own recommends the word only when it says nothing else.
    /// </summary>
    private static bool IsTip(Match offer, string text)
    {
        var advice = offer.Groups["advice"];
        if (!advice.Success)
        {
            return false;
        }

        var behind = text.AsSpan(advice.Index + advice.Length).TrimStart();
        var isOwnNote = text.AsSpan(offer.Groups["free"].Index + offer.Groups["free"].Length).TrimStart() is [',' or '(' or '–' or '-' or ':', ..];
        var goesOn = behind.TrimStart(". ") is not ([] or [')' or ';', ..]);
        return goesOn && (isOwnNote || behind is [':', ..] || ShortFormRegex().IsMatch(advice.Value));
    }

    /// <summary>"Hackfleisch, vegan, glutenfrei bevorzugt" is certainly vegan: advice recommends only the words of its own part.</summary>
    private static string CertainInFront(Match offer)
    {
        var words = offer.Groups["free"].Value;
        var comma = offer.Groups["advice"].Success ? words.LastIndexOf(',') : -1;
        while (comma > 0 && words.AsSpan(0, comma).TrimEnd() is [.., '-'])
        {
            // "laktose-, glutenfrei" is one part.
            comma = words.LastIndexOf(',', comma - 1);
        }

        return words[..(comma + 1)] + " ";
    }

    [GeneratedRegex(@"[,;:(–]|\s-\s", RegexOptions.RightToLeft)]
    private static partial Regex PartStartRegex();

    /// <summary>A word that says something. "aber" and "unsere" only lead over to the advice.</summary>
    [GeneratedRegex(@"(?<!\p{L})(?!(?:und|aber|oder|also|hier|dann|dazu|daf(?:ü|ue)r|nur|sonst|nat(?:ü|ue)rlich|(?:unser|mein)e?|als|wir|ich)(?!\p{L}))\p{L}{3,}", Options)]
    private static partial Regex LongWordRegex();

    /// <summary>"bio und" in front of "glutenfreie Nudeln": without an ending it does not go with them, so they are another food.</summary>
    [GeneratedRegex(@"(?:%|fett|bio|öko|oeko|frisch|regional|saisonal|hochwertig|fein|grob|zart|mild|natur|griechisch|gemacht|gebacken)\s{1,3}(?:und|sowie|&)\z", Options)]
    private static partial Regex PlainWordAndRegex();

    /// <summary>The free-from word right in front of the advice, with the food it belongs to: "Milch, <b>laktosefrei</b> (", "<b>vegane Sahne</b>, ".</summary>
    [GeneratedRegex("(?:" + FreeWord + @"|(?:" + FreeWord + @")(?<=e[mnrs]?)(?:\s{1,3}(?!(?:und|oder|sowie|bzw|mit|ohne)(?!\p{L}))\p{L}[\p{L}-]{0,40}){1,2})\s{0,3}(?:[,:(–]|\s-)\s{0,3}\z", Options)]
    private static partial Regex SaidInFrontRegex();

    [GeneratedRegex(@"(?:gl|sw)\z", Options)]
    private static partial Regex ShortFormRegex();
}
