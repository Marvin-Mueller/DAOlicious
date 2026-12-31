using System.Text.RegularExpressions;

namespace DAOlicious.Data;

/// <content>The adjectives in front of a left-out food: they go with it or keep it in the step, never stay alone.</content>
public static partial class StepLeaveOut
{
    /// <summary>Words that end like an adjective but describe no food, verbs among them: "Dann werden |Knoblauch und Zwiebel gemischt."</summary>
    private static readonly HashSet<string> NoAdjectives = new(
    [
        "unter", "hinter", "neben", "gegen", "ohne", "zwischen", "inzwischen", "aber", "wieder", "weiter", "immer", "gerne",
        "außerdem", "zudem", "zusammen", "darüber", "darunter", "daneben", "lieber", "besser",
        "then", "when", "after", "under", "together", "antes",
        "werden", "wurden", "können", "könnten", "sollen", "sollten", "müssen", "dürfen", "wollen", "möchten", "haben", "kommen", "lassen",
        "geben", "nehmen", "fügen", "legen", "streuen", "machen", "brauchen", "verwenden", "schneiden", "hacken", "reiben", "schälen", "waschen",
        "mischen", "rühren", "kochen", "braten", "dünsten", "rösten", "schmelzen",
    ], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// True when the adjectives at [<paramref name="described"/>, <paramref name="at"/>) belong to the mention alone
    /// and can go with it ("Den jungen Gouda und die Butter zugeben."). Not when they may describe the next item too
    /// ("Gehackten Knoblauch und Ingwer", also behind "Butter, "), more words hang on them ("den fein gehackten Knoblauch") or a kept line is
    /// described the same way: such a mention stays as written.
    /// </summary>
    private static bool AdjectivesCanGo(string text, int start, int described, int at, int end, IReadOnlyList<string> keptOnly, IReadOnlyList<string> names)
    {
        var stems = text[described..at].Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => AdjectiveEnding().Replace(w, ""));
        if (keptOnly.Any(k => FoodAlone.CouldMean(text[at..end], k) && stems.Any(s => k.Contains(s, StringComparison.OrdinalIgnoreCase))))
        {
            return false;
        }

        var next = Separators.FirstOrDefault(j => text[end..].StartsWith(j, StringComparison.Ordinal)) is { } separator
            && NameStartsAt(text, end + separator.Length, names)
                ? text[(end + separator.Length)..]
                : null;
        if (next is not null && !Determiners.Contains(next.Split(' ', 2)[0]))
        {
            return false;
        }

        var before = text[..start];
        return Joins.Prepend(", ").Any(j => before.EndsWith(j, StringComparison.Ordinal) && NameEndsAt(text, start - j.Length, names))
            || (next is not null && (start < described || before.Length == 0));
    }

    /// <summary>
    /// Where the adjectives right in front of <paramref name="start"/> begin ("den |jungen Gouda"), else
    /// <paramref name="start"/>; null when the word there may be one or not. After an article every word with the
    /// ending is one. Without it only a known one: "Schäle Knoblauch" and "Heute Knoblauch" end the same way.
    /// </summary>
    private static int? WithAdjectives(string text, int start)
    {
        var (known, unknown) = (start, "");
        while (LastWord(text[..start]) is { } word && LooksLikeAdjective(word.Trim(), start == word.Length))
        {
            start -= word.Length;
            if (unknown.Length == 0 && KnownAdjective().IsMatch(word.Trim()))
            {
                known = start;
            }
            else if (unknown.Length == 0)
            {
                unknown = word.Trim();
            }
        }

        if (WithDeterminer(text, start) < start)
        {
            (known, unknown) = (start, "");
        }

        return unknown is "" or [.., 'e'] ? known : null;
    }

    /// <summary>By its ending; a capital makes it a noun, except at the start of the sentence.</summary>
    private static bool LooksLikeAdjective(string word, bool first) =>
        word.Length > 3 && (first || char.IsLower(word[0])) && word.All(char.IsLetter) && AdjectiveEnding().IsMatch(word)
        && !Determiners.Contains(word) && !Prepositions.Contains(word) && !NoAdjectives.Contains(word)
        && !IsJoin(word);

    [GeneratedRegex("e[nmrs]?$")]
    private static partial Regex AdjectiveEnding();

    /// <summary>
    /// Words that describe a food whatever stands around them: those a list uses too, those only a step uses, and
    /// participles ("gehackten", "aufgetaute", "halbierte"). None that is also an order: "Weiche", "Süße", "Verknete".
    /// </summary>
    [GeneratedRegex("^(?:" + FoodAlone.Colours + "|" + FoodAlone.Descriptions
        + "|fein|grob|dünn|zart|roh|halb|warm|lauwarm|heiß|heiss|kalt|flüssig|übrig|restlich|all|beid"
        + @"|vorbereitet|zerlassen|zerdrückt|zerkleinert|verquirlt|entkernt|entsteint|\p{L}*ge\p{L}+(?:t|en)|\p{L}+iert)e[nmrs]?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex KnownAdjective();
}
