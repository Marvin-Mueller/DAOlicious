using System.Text.RegularExpressions;

namespace DAOlicious.Data;

/// <content>The adjectives in front of a left-out food: they go with it or keep it in the step, never stay alone.</content>
public static partial class StepLeaveOut
{
    /// <summary>Words that end like an adjective but describe no food.</summary>
    private static readonly HashSet<string> NoAdjectives = new(
    [
        "unter", "hinter", "neben", "gegen", "ohne", "zwischen", "inzwischen", "aber", "oder", "wieder", "weiter", "immer", "gerne",
    ], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// True when the adjectives at [<paramref name="described"/>, <paramref name="at"/>) belong to the mention alone
    /// and can go with it ("Den jungen Gouda und die Butter zugeben."). Not when they may describe the next item too
    /// ("Gehackten Knoblauch und Ingwer"), more words hang on them ("den fein gehackten Knoblauch") or a kept line is
    /// described the same way: such a mention stays as written.
    /// </summary>
    private static bool AdjectivesCanGo(string text, int start, int described, int at, int end, IReadOnlyList<string> keptOnly, IReadOnlyList<string> names)
    {
        var stems = text[described..at].Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => AdjectiveEnding().Replace(w, ""));
        if (keptOnly.Any(k => FoodAlone.CouldMean(text[at..end], k) && stems.Any(s => k.Contains(s, StringComparison.OrdinalIgnoreCase))))
        {
            return false;
        }

        var before = text[..start];
        if (Joins.Prepend(", ").Any(j => before.EndsWith(j, StringComparison.Ordinal) && NameEndsAt(text, start - j.Length, names)))
        {
            return true;
        }

        var next = Joins.Prepend(", ").FirstOrDefault(j => text[end..].StartsWith(j, StringComparison.Ordinal));
        return next is not null
            && (start < described || before.Length == 0)
            && text[(end + next.Length)..].Split(' ', 2) is [var article, _] && Determiners.Contains(article);
    }

    /// <summary>Where the adjectives right in front of <paramref name="start"/> begin ("den |jungen Gouda"), else <paramref name="start"/>.</summary>
    private static int WithAdjectives(string text, int start)
    {
        while (LastWord(text[..start]) is { } word && IsAdjective(word.Trim(), start == word.Length))
        {
            start -= word.Length;
        }

        return start;
    }

    /// <summary>By its ending; a capital makes it a noun, except at the start of the sentence.</summary>
    private static bool IsAdjective(string word, bool first) =>
        word.Length > 3 && (first || char.IsLower(word[0])) && word.All(char.IsLetter) && AdjectiveEnding().IsMatch(word)
        && !Determiners.Contains(word) && !Prepositions.Contains(word) && !NoAdjectives.Contains(word);

    [GeneratedRegex("e[nmrs]?$")]
    private static partial Regex AdjectiveEnding();
}
