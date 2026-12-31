using System.Text.RegularExpressions;

namespace DAOlicious.Data;

/// <content>Amounts and shares of a left-out food: cut alone, they would belong to the next one.</content>
public static partial class StepLeaveOut
{
    /// <summary>Words that tie a food to the noun before it: "Scheiben vom Gouda", "half of the Gouda".</summary>
    private static readonly HashSet<string> ShareOf = new(["vom", "von", "of", "de", "del"], StringComparer.OrdinalIgnoreCase);

    /// <summary>Amounts that no capital or number in front shows, or that can open a sentence ("Scheiben Gouda").</summary>
    private static readonly HashSet<string> Measures = new(
    [
        "Hälfte", "Drittel", "Viertel", "Teil", "Teile", "Rest", "Prise", "Prisen", "Stück", "Stücke", "Handvoll", "Schuss", "Spritzer",
        "Bund", "Dose", "Dosen", "Becher", "Glas", "Packung", "Esslöffel", "Teelöffel", "Löffel", "EL", "TL", "Scheibe", "Scheiben",
        "Würfel", "Streifen", "Zweig", "Zweige", "Blatt", "Blätter", "Zehe", "Zehen", "Tasse", "Tassen",
        "wenig", "wenige", "reichlich", "viel", "viele", "mehr", "einige", "mehrere", "paar", "bisschen", "zwei", "drei", "vier", "fünf", "sechs", "acht", "zehn",
        "half", "third", "quarter", "rest", "part", "pinch", "handful", "piece", "few", "two", "three", "four",
        "mitad", "tercio", "cuarto", "resto", "parte", "pizca", "puñado", "trozo", "dos", "tres", "cuatro",
    ], StringComparer.OrdinalIgnoreCase);

    /// <summary>Times and temperatures: their number counts no food ("Nach 5 Minuten |Knoblauch").</summary>
    private static readonly HashSet<string> NoFoodUnits = new(
    [
        "Sekunde", "Sekunden", "Sek", "Minute", "Minuten", "Min", "Stunde", "Stunden", "Std", "Tag", "Tage", "Tagen", "Nacht", "Uhr", "Grad", "C", "F", "mal",
        "second", "seconds", "minutes", "hour", "hours", "days", "degree", "degrees",
        "segundos", "minuto", "minutos", "hora", "horas", "grado", "grados",
    ], StringComparer.OrdinalIgnoreCase);

    /// <summary>What a number starts with: "½", "10-15", "1/2".</summary>
    private const string NumberSigns = "0123456789.,-–/½¼¾";

    /// <summary>Words that give every piece its amount: "Gouda |à 200 g", "Gouda |je eine Scheibe".</summary>
    private static readonly HashSet<string> Each = new(["à", "á", "je", "jeweils", "pro", "each", "per", "cada"], StringComparer.OrdinalIgnoreCase);

    /// <summary>What can stand between a food and the amount behind it: "Gouda |zu ca. 200 g".</summary>
    private static readonly HashSet<string> AmountLeads = new(
        ["zu", "von", "a", "of", "de", "ca.", "ca", "circa", "etwa", "ungefähr", "rund", "insgesamt", "total", "about", "approx.", "around", "unos", "unas"], StringComparer.OrdinalIgnoreCase);

    /// <summary>What leads to a place, a time or a purpose, not to an amount: "In der Pfanne |Knoblauch", "Zum Schluss |Gouda".</summary>
    private static readonly HashSet<string> LeadsElsewhere = new(
    [
        "in", "im", "ins", "auf", "an", "am", "ans", "bei", "beim", "nach", "vor", "zu", "zum", "zur", "für", "unter", "über", "aus", "neben",
        "während", "gegen", "bis", "ohne", "durch", "dem",
    ], StringComparer.OrdinalIgnoreCase);

    /// <summary>Words that are no noun in spite of a capital: "Wenn |der Knoblauch", "Geben Sie |Knoblauch".</summary>
    private static readonly HashSet<string> NoNouns = new(
        ["Sie", "Ihnen", "Ihr", "Ihre", "Ihren", "Ihrem", "Ihrer", "Du", "Dir", "Dich", "Dein", "Deine", "Deinen", "Euch", "Wir",
        "wenn", "sobald", "sowie", "bis", "während", "falls", "sollte", "sollten", "ist", "sind", "wird", "werden", "weil", "da", "dann", "nun", "jetzt", "danach", "zuletzt", "auch", "damit", "dass"],
        StringComparer.OrdinalIgnoreCase);

    /// <summary>"EL" is the German tablespoon, "El" and "el" the Spanish article.</summary>
    private static bool IsDeterminer(string word) => Determiners.Contains(word) && word != "EL";

    /// <summary>"2 el Petersilie": behind a number it is the spoon in any case.</summary>
    private static bool IsSpoon(string word) => word.Equals("el", StringComparison.OrdinalIgnoreCase);

    private static bool EndsWithNumber(string text) => text.TrimEnd() is [.., var last] && char.IsNumber(last);

    /// <summary>True when the mention is only the first half of a word: "Tomaten|-Sauce".</summary>
    private static bool GoesOnAsWord(string after) => after is ['-' or '–' or '‑', ..];

    /// <summary>True when a sign other than one that ends a word or a clause follows directly: "Tomaten|-Sauce", "Gouda|/Brie", "Gouda|*".</summary>
    private static bool IsTiedToSign(string after) => after is [var sign, ..] && !char.IsWhiteSpace(sign) && !",.;:!?…)]\"'’“”»«".Contains(sign, StringComparison.Ordinal);

    /// <summary>
    /// True when the words behind a mention say more about it, so they would move to another food: a bracket ("Gouda| (200 g)",
    /// "Pfeffer| (und Salz)"), an amount ("Gouda| à 200 g", "Gouda|, 200 g, zugeben") or the rest of its word ("Tomaten|-Sauce").
    /// "Gouda| 10 Minuten rühren" and "Gouda|, 200 g Mehl" tell something else.
    /// </summary>
    private static bool TellsMore(string after)
    {
        if (IsTiedToSign(after) || after.TrimStart() is ['(' or '[', ..] || AmountAlone().IsMatch(after))
        {
            return true;
        }

        var words = after.StartsWith(' ') ? after.Split(' ', StringSplitOptions.RemoveEmptyEntries) : [];
        var amount = words.SkipWhile(AmountLeads.Contains).ToList();
        if (amount is [var each, ..] && Each.Contains(each))
        {
            return true;
        }

        // "10 bis 15 Minuten", "20 weitere Minuten", "5Min."
        return amount is [var number, ..] && char.IsNumber(number[0]) && !number.Contains('°', StringComparison.Ordinal)
            && !NoFoodUnits.Contains(number.TrimStart([.. NumberSigns]).TrimEnd('.', ',', ';'))
            && !(amount.SkipWhile(w => char.IsNumber(w[0]) || w is "bis" or "to" or "a" or "–" or "-" or "weitere" or "more" or "más").FirstOrDefault() is { } unit
                && (unit[0] == '°' || NoFoodUnits.Contains(unit.TrimEnd('.', ',', ';', '!'))));
    }

    /// <summary>
    /// True when the words before the mention at [<paramref name="start"/>, <paramref name="end"/>) say how much or
    /// which part of it: "200 g |Gouda", "2 kleine Dosen |Tomaten", "Einen Zweig |Petersilie", "Den Rest vom |Gouda",
    /// "Die Rinde |des Goudas". Any noun that is no ingredient counts, unless its phrase is a place or a time.
    /// </summary>
    private static bool IsShareOf(string text, int start, int end, IReadOnlyList<string> names)
    {
        // Nearest word first, back to where the phrase begins.
        // An aside or "×" between the number and the food does not part them: "2 (kleine) |Gouda", "2 × |Gouda".
        var before = BetweenAmountAndFood().Replace(text[..start], " ").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var words = before.Reverse().TakeWhile(w => !EndsPhrase(w)).Select(w => w.TrimEnd('.')).ToList();
        if (words is not [var last, ..])
        {
            return false;
        }

        var article = text[start..end].Split(' ', 2)[0];
        // A sentence's first word has a capital whatever it is: "Schäle |Knoblauch", also behind "1." and "...".
        var opens = words.Count == 1 && (before.Length == 1 || !",;)".Contains(before[^2][^1], StringComparison.Ordinal));
        return ShareOf.Contains(last) || Measures.Contains(last) || article switch
        {
            "des" or "der" => IsNoun(last),
            _ when IsDeterminer(article) => false,
            _ => IsCounted(words)
                || (!opens && IsNoun(last) && !NameEndsAt(text, text[..start].TrimEnd().Length, names) && !LeadsToAPlace(words)),
        };
    }

    /// <summary>True for a word the next one does not hang on: "Butter,", a free-standing "..." or "&amp;", the "1." of a list.</summary>
    private static bool EndsPhrase(string word) =>
        ",;:)!".Contains(word[^1], StringComparison.Ordinal)
        || !word.Any(c => char.IsLetter(c) || char.IsNumber(c))
        || (word[^1] == '.' && word[..^1].All(char.IsDigit));

    /// <summary>A number at most two words away that counts neither another food nor minutes or degrees.</summary>
    private static bool IsCounted(List<string> words)
    {
        foreach (var (at, word) in words.Take(3).Index())
        {
            if (char.IsNumber(word[0]))
            {
                return !word.Contains('°', StringComparison.Ordinal)
                    && !NoFoodUnits.Contains(word.TrimStart([.. NumberSigns]))
                    && words.ElementAtOrDefault(at + 1) is not "Stufe";
            }

            if (word[0] == '°' || NoFoodUnits.Contains(word) || Prepositions.Contains(word) || LeadsElsewhere.Contains(word) || IsJoin(word))
            {
                return false;
            }
        }

        return false;
    }

    /// <summary>True when the phrase of the noun at the front is no amount: "In einer großen Pfanne", "Mit dem Mixer".</summary>
    private static bool LeadsToAPlace(List<string> words)
    {
        var lead = words.Skip(1).TakeWhile(w => !Prepositions.Contains(w) && !LeadsElsewhere.Contains(w) && !IsNoun(w)).Take(4).ToList();
        return words.ElementAtOrDefault(lead.Count + 1) is { } first
            && (LeadsElsewhere.Contains(first) || (Prepositions.Contains(first) && !lead.Any(w => char.IsNumber(w[0]) || w.StartsWith("ein", StringComparison.OrdinalIgnoreCase))));
    }

    private static bool IsNoun(string word) => char.IsUpper(word[0]) && !NoFoodUnits.Contains(word) && !NoNouns.Contains(word);

    private static bool IsJoin(string word) => Joins.Any(j => j.AsSpan().Trim().Equals(word, StringComparison.OrdinalIgnoreCase));

    [GeneratedRegex(@" (?:\([^()]*\)|\[[^\[\]]*\]|(?<=\p{N} )[×*]) ")]
    private static partial Regex BetweenAmountAndFood();

    /// <summary>An amount set off by commas, dashes or a colon, or at the end: ", 200 g, zugeben", " – 200 g –", ", ca. 2 Stück."</summary>
    [GeneratedRegex(@"^\s*[,:–-]\s*(?:(?:à|je|davon|zu|ca\.?|circa|etwa|ungefähr|rund|insgesamt|total|about|each|cada)\s+)*\p{N}[\p{N}.,/–-]*\s?(?:\p{L}+\.?)?\s*(?:[,.;:!)–-]|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AmountAlone();
}
