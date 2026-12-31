using System.Text;
using System.Text.RegularExpressions;

namespace DAOlicious.Data;

/// <summary>
/// Takes left-out ingredients out of a step of the adapted view, so the step reads as the dish
/// is cooked (a "weglassen" mark at every mention made steps unreadable).
/// Deterministic and pure, a fallback until a written variant (ADR 0034) has rewritten the
/// step; it only removes what it can remove without breaking the sentence:
/// <list type="bullet">
/// <item>a sentence that names left-out ingredients, no kept ingredient and no number, joins
/// only ingredients (no second clause) and has at most three other words besides articles and
/// prepositions
/// ("Den Ingwer und die Knoblauchzehe hacken.") goes as a whole;</item>
/// <item>a left-out item of an enumeration goes with its article and separator
/// ("Fett, Sojasauce und Mirin" → "Fett"); a comma or join counts as part of an enumeration only
/// when an ingredient name stands on its other side, so clauses ("Die Zwiebel anbraten und den
/// Knoblauch mitbraten.") are never glued together;</item>
/// <item>a whole enumeration after a preposition goes with the preposition
/// ("durch ein Sieb über Sojasauce abgießen" → "durch ein Sieb abgießen").</item>
/// </list>
/// Every other mention stays and is marked as left out by <see cref="AdaptedRecipe.MarkStep(string, AdaptedRecipe?, IReadOnlyList{string}, IReadOnlyList{string}?)"/>.
/// A step is never emptied: if nothing would be left, it stays as written.
/// </summary>
public static partial class StepLeaveOut
{
    /// <summary>Articles and the like that belong to an ingredient's name (de, en, es).</summary>
    private static readonly HashSet<string> Determiners = new(
    [
        "der", "die", "das", "den", "dem", "des", "ein", "eine", "einen", "einem", "einer", "etwas",
        "the", "a", "an", "some",
        "el", "la", "los", "las", "un", "una", "unos", "unas",
    ], StringComparer.OrdinalIgnoreCase);

    /// <summary>Words that join the last item of an enumeration.</summary>
    private static readonly string[] Joins = [" und ", " oder ", " sowie ", " and ", " or ", " y ", " e ", " o "];

    /// <summary>
    /// Salt counts as kept even when no line lists it (de, en, es): steps ask for it anyway, and
    /// "mit Salz und Pfeffer abschmecken" is where pepper is mostly left out.
    /// </summary>
    private static readonly string[] Salt = ["Salz", "salt", "sal"];

    /// <summary>
    /// Verbs that read like a food's name with an ending ("Salz" + "en"). They ask to do something, so
    /// they are never an item of an enumeration: "Das Fleisch salzen und Pfeffer zugeben."
    /// </summary>
    private static readonly HashSet<string> Verbs = new(
        ["salzen", "salze", "pfeffern", "zuckern", "buttern", "fetten", "mehlen", "würzen"], StringComparer.OrdinalIgnoreCase);

    /// <summary>Words that end like an adjective but describe no food.</summary>
    private static readonly HashSet<string> NoAdjectives = new(
    [
        "unter", "hinter", "neben", "gegen", "ohne", "zwischen", "inzwischen", "aber", "oder", "wieder", "weiter", "immer", "gerne",
    ], StringComparer.OrdinalIgnoreCase);

    /// <summary>What ties the next word to a mention without a join.</summary>
    private static readonly string[] BoundTo = [" (", " & ", "/"];

    /// <summary>What is done to a food before it is salted.</summary>
    private static readonly string[] Preparing = ["waschen", "putzen", "rüsten", "schälen", "schneiden", "würfeln", "halbieren", "vierteln"];

    /// <summary>What separates two instructions within a sentence.</summary>
    private static readonly char[] ClauseEnds = [',', ';', ':', '&', '/', '(', ')'];

    /// <summary>Prepositions that go along when the whole enumeration after them goes.</summary>
    private static readonly HashSet<string> Prepositions = new(
    [
        "in", "im", "mit", "über",
        "with", "over",
        "en", "con", "sobre",
    ], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// <paramref name="step"/> without the left-out ingredients it can drop cleanly.
    /// <paramref name="leftOut"/> are the names of the left-out lines, <paramref name="kept"/>
    /// the names of every other line (to tell a sentence about left-out things only).
    /// <paramref name="guessed"/> are those of <paramref name="leftOut"/> the list does not say itself:
    /// a sentence that needs one of them never goes as a whole, it may be about another food.
    /// </summary>
    public static string Clean(string step, IReadOnlyList<string> leftOut, IReadOnlyList<string> kept, IReadOnlyList<string>? guessed = null)
    {
        ArgumentNullException.ThrowIfNull(step);
        ArgumentNullException.ThrowIfNull(leftOut);
        ArgumentNullException.ThrowIfNull(kept);
        if (leftOut.Count == 0 || step.Length == 0)
        {
            return step;
        }

        var gone = leftOut.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var keptOnly = kept.Where(k => !gone.Contains(k)).ToList();
        var salt = Salt.Where(k => !gone.Contains(k)).ToList();
        var names = leftOut.Concat(keptOnly).Concat(salt).ToList();
        var listed = guessed is null ? leftOut : [.. leftOut.Except(guessed, StringComparer.OrdinalIgnoreCase)];
        var sentences = SentenceEnd().Split(step);
        var result = new StringBuilder();
        foreach (var sentence in sentences)
        {
            if (OnlyLeftOut(sentence, leftOut, keptOnly)
                && Mentions(sentence, leftOut).Count == Mentions(sentence, listed).Count
                && !AsksForSalt(sentence, leftOut, salt))
            {
                continue;
            }

            var cleaned = CleanSentence(sentence, leftOut, keptOnly, [.. names, .. SaltCompound().Matches(sentence).Select(m => m.Value)]);
            if (cleaned.Length > 0)
            {
                _ = result.Append(result.Length > 0 ? " " : "").Append(cleaned);
            }
        }

        var text = result.ToString();
        return text.Any(char.IsLetter) ? text : step;
    }

    /// <summary>
    /// True when the sentence names left-out ingredients, no kept one, no number, every join in it
    /// stands between two ingredients (so there is no second clause about something else), and
    /// besides them, articles and prepositions it holds at most three words (verb and manner).
    /// </summary>
    private static bool OnlyLeftOut(string sentence, IReadOnlyList<string> leftOut, IReadOnlyList<string> keptOnly)
    {
        var mentions = Mentions(sentence, leftOut);
        if (mentions.Count == 0 || Foods(sentence, keptOnly).Count > 0 || sentence.Any(char.IsDigit))
        {
            return false;
        }

        foreach (var join in Joins)
        {
            for (var at = sentence.IndexOf(join, StringComparison.OrdinalIgnoreCase); at >= 0;
                 at = sentence.IndexOf(join, at + 1, StringComparison.OrdinalIgnoreCase))
            {
                if (!NameEndsAt(sentence, at, leftOut) || !NameStartsAt(sentence, at + join.Length, leftOut))
                {
                    return false;
                }
            }
        }

        var rest = new StringBuilder(sentence);
        foreach (var (at, length) in Enumerable.Reverse(mentions))
        {
            _ = rest.Remove(at, length).Insert(at, ' ');
        }

        var words = rest.ToString()
            .Split([' ', ',', '.', '!', '?', ';', ':'], StringSplitOptions.RemoveEmptyEntries)
            .Where(w => !Determiners.Contains(w) && !Prepositions.Contains(w) && !Joins.Any(j => j.Trim().Equals(w, StringComparison.OrdinalIgnoreCase)));
        return words.Count() <= 3;
    }

    /// <summary>
    /// True when the sentence needs its salt without the left-out food too: "Salz zugeben, Pfeffer
    /// darübermahlen.", "Kräftig salzen, pfeffern." In "Die Auberginen mit Salz bestreuen." and "Die
    /// Auberginen salzen." the salt only serves that food.
    /// </summary>
    private static bool AsksForSalt(string sentence, IReadOnlyList<string> leftOut, IReadOnlyList<string> salt)
    {
        if (Foods(sentence, salt).Any(s => !ServesLeftOut(sentence, s.Start, leftOut)))
        {
            return true;
        }

        // The household leaves out salt itself: then no form of it is asked for.
        if (!salt.Contains(Salt[0]))
        {
            return false;
        }

        var gone = Mentions(sentence, leftOut);
        return SaltCompound().Matches(sentence).Any(m => !gone.Any(g => g.Start <= m.Index && m.Index < g.Start + g.Length) && !ServesLeftOut(sentence, m.Index, leftOut))
            || SaltVerb().Matches(sentence).Any(m => !SaltsLeftOut(sentence, m.Index, leftOut));
    }

    /// <summary>
    /// True when the verb at <paramref name="verb"/> salts a left-out food: one its clause names ("Die
    /// Auberginen salzen."), or one the clause before only prepares ("Die Auberginen waschen, salzen.").
    /// </summary>
    private static bool SaltsLeftOut(string sentence, int verb, IReadOnlyList<string> leftOut)
    {
        // An aside is no clause of its own: "Die Auberginen (geschält) salzen."
        var text = Aside().Replace(sentence, m => m.Index < verb && verb < m.Index + m.Length ? m.Value : new string(' ', m.Length));
        var start = text.LastIndexOfAny(ClauseEnds, verb) + 1;
        var end = text.IndexOfAny(ClauseEnds, verb);
        var clause = text[start..(end < 0 ? text.Length : end)];
        if (Foods(clause, leftOut).Count > 0)
        {
            return true;
        }

        if (start < 2)
        {
            return false;
        }

        var earlier = text[(text.LastIndexOfAny(ClauseEnds, start - 2) + 1)..(start - 1)].TrimEnd();
        return !clause.Trim(' ', '.', '!').Contains(' ', StringComparison.Ordinal)
            && Preparing.Any(p => earlier.EndsWith(" " + p, StringComparison.OrdinalIgnoreCase))
            && Foods(earlier, leftOut).Count > 0;
    }

    /// <summary>True when the salt at <paramref name="salt"/> follows a left-out food with a preposition in between, in the same clause.</summary>
    private static bool ServesLeftOut(string sentence, int salt, IReadOnlyList<string> leftOut)
    {
        var before = sentence[..WithDeterminer(sentence, salt)];
        if (LastWord(before) is { } adjective && adjective.TrimEnd().EndsWith("em", StringComparison.OrdinalIgnoreCase))
        {
            before = before[..^adjective.Length]; // "mit grobem Salz"
        }

        if (LastWord(before) is not { } word || !Prepositions.Contains(word.Trim()))
        {
            return false;
        }

        var clause = before[..^word.Length];
        return Mentions(clause, leftOut) is { Count: > 0 } found
            && !clause[(found[^1].Start + found[^1].Length)..].Any(char.IsPunctuation);
    }

    private static string CleanSentence(string sentence, IReadOnlyList<string> leftOut, IReadOnlyList<string> keptOnly, IReadOnlyList<string> names)
    {
        var text = sentence;
        var limit = text.Length;
        while (Foods(text[..limit], leftOut) is { Count: > 0 } found)
        {
            var (at, length) = found[^1];
            var end = at + length;
            var described = WithAdjectives(text, at);
            var start = WithDeterminer(text, described);
            limit = start;
            if ((described == at || AdjectivesCanGo(text, start, described, at, end, keptOnly, names))
                && Removal(text, start, end, names) is { } cut)
            {
                text = text.Remove(cut.Start, cut.Length).Insert(cut.Start, cut.Insert);
                limit = Math.Min(cut.Start + cut.Insert.Length, text.Length);
            }
        }

        return Tidy(text, sentence);
    }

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

    /// <summary>What to cut around a mention at [start, end), or null when it must stay.</summary>
    private static (int Start, int Length, string Insert)? Removal(string text, int start, int end, IReadOnlyList<string> names)
    {
        var before = text[..start];
        var after = text[end..];
        if (after.StartsWith(", ", StringComparison.Ordinal) && NameStartsAt(text, end + 2, names))
        {
            // "X, B und C" / "A, X, B": the next item takes its place.
            return (start, end + 2 - start, "");
        }

        if (before.EndsWith(", ", StringComparison.Ordinal) && NameEndsAt(text, start - 2, names)
            && Joins.FirstOrDefault(j => after.StartsWith(j, StringComparison.Ordinal)) is { } then
            && NameStartsAt(text, end + then.Length, names))
        {
            // "A, X und B": "A und B".
            return (start - 2, end - start + 2, "");
        }

        if (Joins.FirstOrDefault(j => before.EndsWith(j, StringComparison.Ordinal)) is { } join
            && NameEndsAt(text, start - join.Length, names))
        {
            // "A, B und X": "A und B" (the last comma of the chain becomes the join).
            var cutStart = start - join.Length;
            var comma = LastChainComma(text, cutStart);
            if (comma >= 0 && !NameEndsAt(text, comma, names))
            {
                comma = -1;
            }

            return comma < 0
                ? (cutStart, end - cutStart, "")
                : (comma, end - comma, join + text[(comma + 2)..cutStart]);
        }

        if (Joins.FirstOrDefault(j => after.StartsWith(j, StringComparison.Ordinal)) is { } next
            && NameStartsAt(text, end + next.Length, names))
        {
            // "X und B": "B".
            return (start, end + next.Length - start, "");
        }

        if (BoundTo.Any(b => after.StartsWith(b, StringComparison.Ordinal)) || Joins.Any(j => after.StartsWith(j, StringComparison.Ordinal)))
        {
            // "Mit X (und Salz)", "Mit X & Salz", "con X y con sal": what follows hangs on the mention.
            return null;
        }

        // The whole enumeration is gone: a preposition in front of it goes along.
        var word = LastWord(before);
        return word is { Length: > 0 } && Prepositions.Contains(word.Trim())
            ? (start - word.Length, end - start + word.Length, "")
            : null;
    }

    /// <summary>The ", " that separates the item before <paramref name="pos"/> in a short chain, or -1.</summary>
    private static int LastChainComma(string text, int pos)
    {
        var comma = text.LastIndexOf(", ", pos, StringComparison.Ordinal);
        if (comma < 0 || comma + 2 > pos)
        {
            return -1;
        }

        var between = text[(comma + 2)..pos];
        return between.IndexOfAny([',', '.', ';', ':']) < 0 && between.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= 3
            ? comma
            : -1;
    }

    /// <summary>The word right before <paramref name="pos"/> with the space in front of it (" über "), or null.</summary>
    private static string? LastWord(string before)
    {
        var trimmed = before.TrimEnd();
        if (trimmed.Length == before.Length)
        {
            return null;
        }

        var space = trimmed.LastIndexOf(' ', StringComparison.Ordinal);
        return before[(space + 1)..];
    }

    /// <summary>True when an ingredient name (after an optional article) starts at <paramref name="pos"/>.</summary>
    private static bool NameStartsAt(string text, int pos, IReadOnlyList<string> names)
    {
        var space = text.AsSpan(pos).IndexOf(' ') is var i and >= 0 ? pos + i : -1;
        if (space > pos && Determiners.Contains(text[pos..space]))
        {
            pos = space + 1;
        }

        return pos < text.Length && names.Any(n => n.Length > 1
            && AdaptedRecipe.WordLengthAt(text, pos, n, inflected: true) is > 0 and var length && !Verbs.Contains(text.Substring(pos, length)));
    }

    /// <summary>True when a mention of an ingredient name ends right at <paramref name="pos"/>.</summary>
    private static bool NameEndsAt(string text, int pos, IReadOnlyList<string> names) =>
        Foods(text[..pos], names) is { Count: > 0 } found && found[^1].Start + found[^1].Length == pos;

    private static int WithDeterminer(string text, int start) =>
        LastWord(text[..start]) is { } word && Determiners.Contains(word.Trim()) ? start - word.Length : start;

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

    /// <summary>Spaces and commas left behind by a cut; a sentence that began with a capital keeps one.</summary>
    private static string Tidy(string text, string original)
    {
        var tidy = DoubleComma().Replace(Spaces().Replace(text, " "), ",")
            .Replace(" ,", ",", StringComparison.Ordinal)
            .Replace(" .", ".", StringComparison.Ordinal)
            .TrimStart(' ', ',').TrimEnd();
        var first = original.TrimStart();
        return tidy.Length > 0 && char.IsLower(tidy[0]) && first.Length > 0 && char.IsUpper(first[0])
            ? char.ToUpperInvariant(tidy[0]) + tidy[1..]
            : tidy;
    }

    /// <summary>The <see cref="Mentions"/> that name a food, without the <see cref="Verbs"/>.</summary>
    private static List<(int Start, int Length)> Foods(string text, IReadOnlyList<string> names) =>
        [.. Mentions(text, names).Where(m => !Verbs.Contains(text.Substring(m.Start, m.Length)))];

    /// <summary>Whole-word mentions of the names in <paramref name="text"/>, in order; longer names first where they overlap.</summary>
    private static List<(int Start, int Length)> Mentions(string text, IReadOnlyList<string> names)
    {
        var found = new List<(int Start, int Length)>();
        var ordered = names.Where(n => n.Length > 1).OrderByDescending(n => n.Length).ToList();
        var pos = 0;
        while (pos < text.Length)
        {
            var length = ordered.Select(n => AdaptedRecipe.WordLengthAt(text, pos, n, inflected: true)).FirstOrDefault(l => l > 0);
            if (length > 0)
            {
                found.Add((pos, length));
                pos += length;
            }
            else
            {
                pos++;
            }
        }

        return found;
    }

    [GeneratedRegex(@"(?<=\p{L}{3}[.!?;])\s+(?=\p{Lu})")]
    private static partial Regex SentenceEnd();

    [GeneratedRegex("e[nmrs]?$")]
    private static partial Regex AdjectiveEnding();

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex Aside();

    /// <summary>"Meersalz", "Kräutersalz".</summary>
    [GeneratedRegex(@"\b\p{L}+salz\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SaltCompound();

    /// <summary>"salzen", "salze", "nachsalzen".</summary>
    [GeneratedRegex(@"\b\p{L}*salzen?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SaltVerb();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex Spaces();

    [GeneratedRegex(@",\s*,")]
    private static partial Regex DoubleComma();
}
