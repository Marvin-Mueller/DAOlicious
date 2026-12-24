using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>What a line with a pickled vegetable says that its name leaves out ("…, sauer eingelegt gefüllt mit Thunfisch").</summary>
internal static partial class PickledVegetables
{
    /// <summary>What the vinegar swaps lead to.</summary>
    internal const string OtherVinegar = "branntweinessig";

    /// <summary>
    /// The words of the line that may name a food its name does not tell of. An allow list on purpose: the
    /// ways to add a food are endless ("samt", "dazu", "in Essig: …"), so any word not known to be harmless counts.
    /// </summary>
    internal static IEnumerable<string> UnreadWords(string canonicalName, string rawText)
    {
        var named = Words(canonicalName);
        if (named.Contains(FoodInMedium.PickledGherkin))
        {
            named.Add("gurke");
        }

        // In front of the first food stand its amount, unit and size.
        return Words(LeftOut().Replace(rawText, " "))
            .SkipWhile(word => !named.Exists(n => IsSameWord(n, word)))
            .Where(word => !named.Exists(n => IsSameWord(n, word)) && !HarmlessWord().IsMatch(word));
    }

    /// <summary>
    /// Whether the line has a pickled vegetable in it, alone or next to other foods. "Gurken, eingelegt" goes by
    /// the list's own name for gherkins.
    /// </summary>
    internal static bool AreIn(string canonicalName, string rawText) =>
        Names(canonicalName) || JoinedFoods.Parts(canonicalName).Any(Names)
        || (rawText.Contains("eingelegt", StringComparison.OrdinalIgnoreCase) && Words(canonicalName).Contains(FoodInMedium.PickledGherkin));

    /// <summary>Whether the line says "eingelegt" next to a vegetable, also where its name does not read as a pickled one.</summary>
    internal static bool AreLaidIn(string rawText) =>
        rawText.Contains("eingelegt", StringComparison.OrdinalIgnoreCase) && AnyVegetable().IsMatch(rawText);

    [GeneratedRegex(WordStart + Vegetable + WordEnd, RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex AnyVegetable();

#pragma warning disable CA1308 // names are compared in lower case by design
    private static List<string> Words(string text) => [.. Word().Matches(text.ToLowerInvariant()).Select(m => m.Value)];
#pragma warning restore CA1308

    /// <summary>The same word with another ending: "gurke" and "gurken", "rote" and "rot".</summary>
    private static bool IsSameWord(string one, string other)
    {
        var (shorter, longer) = one.Length <= other.Length ? (one, other) : (other, one);
        return longer.StartsWith(shorter, StringComparison.Ordinal)
            && (shorter.Length == longer.Length || (shorter.Length > 2 && WordEnding().IsMatch(longer[shorter.Length..])));
    }

    /// <summary>What is not in the line: "ohne Sojasauce" (but "mit oder ohne" may bring it), or what it is for ("für den Salat").</summary>
    [GeneratedRegex(@"(?<!\boder\s+)\b(?:ohne|statt|anstatt)\s+\p{L}+|\b(?:zu[mr]|f(?:ü|ue)r\s+(?:die|den|das))\s+\p{L}+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LeftOut();

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex Word();

    [GeneratedRegex("^(?:e[nmrs]?|n|s)$", RegexOptions.CultureInvariant)]
    private static partial Regex WordEnding();

    /// <summary>Joining and measuring words, what pickles and goes with it, packs, times, cuts and steps.</summary>
    [GeneratedRegex(
        "^(?:und|oder|mit|ohne|in|im|ins|aus|von|vom|der|die|das|dem|den|des|ein|eine[nmrs]?|f(?:ü|ue)r|(?:ü|ue)ber|nach|bis|je|ca|circa|etwa|rund|mindestens|mind"
        + "|bzw|sowie|plus|auch|dann|danach|anschlie(?:ss|ß)end|sehr|gut|leicht|kurz|etwas|viel|wenig|reichlich|evtl|eventuell"
        + "|g|gr|kg|ml|cl|dl|l|el|tl|gramm|liter|st(?:ü|ue)ck|abtropfgewicht|gewicht|prozent"
        + @"|\p{L}*(?:essig(?:essenz|sud)?|(?:ö|oe)l|lake|salz|salzwasser)|wasser|marinade|sud|zucker|dill|senf|senfk(?:ö|oe)rnern?|kr(?:ä|ae)utern?|gew(?:ü|ue)rzen?"
        + @"|\p{L}*gl(?:as|(?:ä|ae)sern?)|dosen?|b(?:ü|ue)chsen?|k(?:ü|ue)hl(?:regal|schrank)|keller"
        + "|min|minuten?|std|stunden?|h|tage?n?|nacht|(?:ü|ue)bernacht|wochen?|lang|zwei|drei|einige"
        + "|ringe?n?|streifen|scheiben|w(?:ü|ue)rfeln?|st(?:ü|ue)cken?|stiften?|spalten"
        + "|belieben|bedarf|wunsch|geschmack"
        + "|(?:ab|aus|ein)?ge(?:legt|tropft|gossen|sp(?:ü|ue)lt|k(?:ü|ue)hlt|dr(?:ü|ue)ckt|waschen|schnitten|hackt|w(?:ü|ue)rfelt|hobelt|sch(?:ä|ae)lt|viertelt|f(?:ü|ue)llt|w(?:ü|ue)rzt|kocht|raspelt)"
        + "|eingelegte[nmrs]?|halbiert|entkernt|verfeinert|abgeschmeckt|fertig|selbst|selber|gemacht|hausgemacht|optional|rezept|siehe|unten|oben"
        + "|(?:rot|gelb|gr(?:ü|ue)n|wei(?:ss|ß)|schwarz|bunt|klein|gro(?:ss|ß)|fein|grob|d(?:ü|ue)nn|dick|ganz|halb|jung|frisch|mild|scharf|pikant|w(?:ü|ue)rzig|s(?:ü|ue)(?:ss|ß)|sauer|saur|kalt|warm|lauwarm|hell)(?:e[nmrs]?)?)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HarmlessWord();
}
