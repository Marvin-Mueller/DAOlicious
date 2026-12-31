using System.Text.RegularExpressions;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// Cuts a long preparation step into short parts for the cooking mode (docs/features/cooking-mode.md): one or a
/// few sentences each, so a screen shows one action. Remarks at the end without a duration ("Anmerkung: Das
/// Rezept ergibt 12 Stücke …", "Tip: …") leave the step and become a quiet note. Presentation
/// only: deterministic sentence splitting of the stored text, the text itself stays as written.
/// </summary>
public static partial class StepSplitter
{
    /// <summary>Sentences are joined while the part stays this short (characters).</summary>
    public const int TargetLength = 120;

    /// <summary>A sentence shorter than this ("Dann herausnehmen.") stays with the one before.</summary>
    public const int ShortSentence = 40;

    /// <summary>The step's parts in order and the remark cut off its end, if any.</summary>
    /// <param name="step">The step as written.</param>
    /// <param name="mayJoin">Whether a sentence may join the part before it; null = always, by length alone.</param>
    public static SplitStep Split(string step, Func<string, string, bool>? mayJoin = null)
    {
        ArgumentNullException.ThrowIfNull(step);
        var sentences = Sentences(step.Trim());
        var noteAt = sentences.FindIndex(s => NoteStart().IsMatch(s));
        var note = noteAt < 0 ? null : string.Join(' ', sentences[noteAt..]);

        // The note is quiet text without timer chips: a tail that still holds a duration
        // ("Tipp: Kalt arbeiten. Dann 20 Minuten backen.") is an action and stays in the parts.
        if (note is not null && StepTimers.Split(note).Any(part => part.Seconds is not null))
        {
            (note, noteAt) = (null, -1);
        }
        var body = noteAt < 0 ? sentences : sentences[..noteAt];

        var parts = new List<string>();
        foreach (var sentence in body)
        {
            if (parts.Count > 0 && (mayJoin?.Invoke(parts[^1], sentence) ?? true)
                && (sentence.Length < ShortSentence || parts[^1].Length + 1 + sentence.Length <= TargetLength))
            {
                parts[^1] = $"{parts[^1]} {sentence}";
            }
            else
            {
                parts.Add(sentence);
            }
        }

        // A step that is only a remark stays a step: nothing to cook would be stranger.
        return parts.Count == 0 && note is not null ? new SplitStep([note], null) : new SplitStep(parts, note);
    }

    /// <summary>Sentences: a cut after . ! ? when the next word starts with a capital letter, not after abbreviations.</summary>
    internal static List<string> Sentences(string text)
    {
        var sentences = new List<string>();
        var start = 0;
        foreach (Match end in SentenceEnd().Matches(text))
        {
            var cut = end.Index + 1;
            if (Abbreviation().IsMatch(text[..cut]))
            {
                continue;
            }

            sentences.Add(text[start..cut].Trim());
            start = end.Index + end.Length;
        }

        if (start < text.Length && text[start..].Trim() is { Length: > 0 } rest)
        {
            sentences.Add(rest);
        }

        return sentences;
    }

    /// <summary>End of a sentence: punctuation (and a closing bracket or quote), space, then a capital letter.</summary>
    [GeneratedRegex(@"[.!?][)""“”»]?\s+(?=[\p{Lu}¡¿])", RegexOptions.CultureInvariant, RegexLimits.MatchMs)]
    private static partial Regex SentenceEnd();

    /// <summary>Abbreviations and single letters whose dot does not end a sentence ("ca. Hälfte", "z. B. Butter").</summary>
    [GeneratedRegex(@"(?<![\p{L}])(?:\p{L}|ca|bzw|evtl|ggf|inkl|z\. ?B|u\. ?a|d\. ?h|etc|approx|aprox|e\.g|i\.e|vs|Nr|No|St|Dr)\.$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexLimits.MatchMs)]
    private static partial Regex Abbreviation();

    /// <summary>A remark rather than an action: "Anmerkung:", "Hinweis:", "Tipp:", "Note:", "Tip:", "Nota:", "Consejo:".</summary>
    [GeneratedRegex(@"^(?:Anmerkung|Hinweis|Tipp?|Info|Note|Notes|Nota|Consejo|Truco)\s*:",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexLimits.MatchMs)]
    private static partial Regex NoteStart();
}

/// <summary>A step cut into short parts, plus a remark that was at its end (or null).</summary>
public sealed record SplitStep(IReadOnlyList<string> Parts, string? Note);
