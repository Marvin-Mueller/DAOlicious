using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace DAOlicious.Data;

/// <summary>
/// The words of one sentence, folded for comparing, and which of them are already understood:
/// a word counts once, so "nicht gut" is never read as "gut" as well.
/// </summary>
internal sealed partial class SentenceTokens
{
    /// <summary>Most words a ".." in a pattern stands for.</summary>
    private const int Gap = 5;

    /// <summary>Signs that go with a good day; any other one may say the opposite of the words.</summary>
    private const string HappySigns = "😀😃😄😁😊🙂☺😌😋😍🥰😎🤗🥳👍👌💪🙌👏🎉❤💚✨✅☀";

    private readonly string _text;
    private readonly List<Match> _words;
    private readonly string[] _folded;
    private readonly bool[] _taken;
    private readonly bool[] _closed;

    /// <summary>Splits a sentence.</summary>
    /// <param name="text">The sentence.</param>
    /// <param name="closed">Words a ".." never covers: a negation or "aber" changes what follows.</param>
    public SentenceTokens(string text, IReadOnlyList<string>? closed = null)
    {
        _text = text;
        _words = [.. Words().Matches(text).Cast<Match>()];
        _folded = [.. _words.Select(w => DiaryWords.Fold(w.Value))];
        _taken = new bool[_words.Count];
        _closed = [.. Enumerable.Range(0, _words.Count).Select(i => closed is not null && Is(i, closed))];
    }

    /// <summary>Number of words.</summary>
    public int Count => _words.Count;

    /// <summary>One folded word; empty outside the sentence.</summary>
    public string this[int index] => index >= 0 && index < Count ? _folded[index] : "";

    /// <summary>Whether a word is understood already.</summary>
    public bool IsTaken(int index) => index >= 0 && index < Count && _taken[index];

    /// <summary>Marks words as understood.</summary>
    public void Take(int start, int length) => Array.Fill(_taken, true, start, length);

    /// <summary>"Alles gut?" asks and tells nothing.</summary>
    public bool IsQuestion => _text.Contains('?', StringComparison.Ordinal);

    /// <summary>"Alles gut 🤢", "alles gut :(": a sign that no word explains.</summary>
    public bool HasDoubtfulSign => SadFace().IsMatch(_text)
        || _text.EnumerateRunes().Any(r => Rune.GetUnicodeCategory(r) == UnicodeCategory.OtherSymbol && !HappySigns.EnumerateRunes().Contains(r));

    /// <summary>A full stop at the very end, as in "Bauchweh am 5.12.".</summary>
    public bool EndsWithStop => _text.TrimEnd().EndsWith('.', StringComparison.Ordinal);

    /// <summary>What stands between a word and the one before; empty at the start and outside the sentence.</summary>
    public string Before(int index) => index > 0 && index < Count
        ? _text[(_words[index - 1].Index + _words[index - 1].Length).._words[index].Index]
        : "";

    /// <summary>What stands between a word and the one before, or the start of the sentence.</summary>
    public string Ahead(int index) => index == 0 && Count > 0 ? _text[.._words[0].Index] : Before(index);

    /// <summary>Whether a comma or a full stop stands before a word.</summary>
    public bool BreaksBefore(int index) => Break().IsMatch(Before(index));

    /// <summary>Whether no comma or full stop stands between two words.</summary>
    public bool InOneClause(int one, int other) =>
        !Enumerable.Range(Math.Min(one, other) + 1, Math.Abs(one - other)).Any(BreaksBefore);

    /// <summary>The sentence between two words, both included, as it was written.</summary>
    public string Written(int first, int last) => _text[_words[first].Index..(_words[last].Index + _words[last].Length)];

    /// <summary>Where the words from one to another stand in the sentence, both included.</summary>
    public (int Start, int End) Place(int first, int last) => (_words[first].Index, _words[last].Index + _words[last].Length);

    /// <summary>Whether one of the patterns starts at a word; returns how many words it covers, 0 for none.</summary>
    public int LengthAt(int index, IEnumerable<string> patterns) =>
        Longest(index, patterns) is { } words ? words[^1] - index + 1 : 0;

    /// <summary>Whether one of the patterns starts at a word.</summary>
    public bool Is(int index, IEnumerable<string> patterns) => LengthAt(index, patterns) > 0;

    /// <summary>
    /// Every place a pattern is found, the longest first at each place, and takes its words. What a
    /// ".." covers stays free: in "mir war nach der Pizza schlecht" the pizza is still to be read.
    /// </summary>
    public IReadOnlyList<(int Start, int Length)> Find(IReadOnlyList<string> patterns)
    {
        var found = new List<(int Start, int Length)>();
        for (var i = 0; i < Count; i++)
        {
            if (Longest(i, patterns) is { } words && !words.Exists(IsTaken))
            {
                words.ForEach(w => _taken[w] = true);
                found.Add((i, words[^1] - i + 1));
            }
        }

        return found;
    }

    private List<int>? Longest(int index, IEnumerable<string> patterns) =>
        index < 0 ? null : patterns.Select(p => Covered(index, DiaryWords.Fold(p).Split(' '))).OfType<List<int>>().MaxBy(w => (w[^1], w.Count));

    /// <summary>The words a pattern covers from a word on, without those of a ".."; null when it does not fit.</summary>
    private List<int>? Covered(int index, string[] pattern)
    {
        var covered = new List<int>();
        var at = index;
        for (var p = 0; p < pattern.Length; p++)
        {
            if (pattern[p] == "..")
            {
                var rest = pattern[(p + 1)..];
                for (var skipped = 0; skipped <= Gap && at + skipped < Count && !BreaksBefore(at + skipped); skipped++)
                {
                    if (Covered(at + skipped, rest) is { } words)
                    {
                        return [.. covered, .. words];
                    }

                    if (_closed[at + skipped])
                    {
                        return null;
                    }
                }

                return null;
            }

            if (!Fits(this[at], pattern[p]) || (p > 0 && BreaksBefore(at)))
            {
                return null;
            }

            covered.Add(at++);
        }

        return covered;
    }

    private static bool Fits(string word, string pattern) => word.Length > 0 && (pattern[0], pattern[^1]) switch
    {
        ('*', '*') => word.Contains(pattern[1..^1], StringComparison.Ordinal),
        ('*', _) => word.EndsWith(pattern[1..], StringComparison.Ordinal),
        (_, '*') => word.StartsWith(pattern[..^1], StringComparison.Ordinal),
        _ => string.Equals(word, pattern, StringComparison.Ordinal),
    };

    // Only the digits a number is parsed from: \d takes those of every script.
    [GeneratedRegex(@"[0-9]{1,2}[:.][0-9]{2}(?![0-9])|[0-9]+[.,][0-9](?![0-9])|[0-9]+|\p{L}[\p{L}\p{M}]*")]
    private static partial Regex Words();

    [GeneratedRegex(@"[:;=]['’]?-?[(\[/\\|]")]
    private static partial Regex SadFace();

    // A full stop only with a space: "p.m." is one time.
    [GeneratedRegex(@"[,;!?:\n]|\.\s")]
    private static partial Regex Break();
}
