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

    private readonly string _text;
    private readonly List<Match> _words;
    private readonly string[] _folded;
    private readonly bool[] _taken;

    /// <summary>Splits a sentence.</summary>
    public SentenceTokens(string text)
    {
        _text = text;
        _words = [.. Words().Matches(text).Cast<Match>()];
        _folded = [.. _words.Select(w => DiaryWords.Fold(w.Value))];
        _taken = new bool[_words.Count];
    }

    /// <summary>Number of words.</summary>
    public int Count => _words.Count;

    /// <summary>One folded word; empty outside the sentence.</summary>
    public string this[int index] => index >= 0 && index < Count ? _folded[index] : "";

    /// <summary>Whether a word is understood already.</summary>
    public bool IsTaken(int index) => _taken[index];

    /// <summary>Marks words as understood.</summary>
    public void Take(int start, int length) => Array.Fill(_taken, true, start, length);

    /// <summary>The sentence between two words, both included, as it was written.</summary>
    public string Written(int first, int last) => _text[_words[first].Index..(_words[last].Index + _words[last].Length)];

    /// <summary>Whether one of the patterns starts at a word; returns how many words it covers, 0 for none.</summary>
    public int LengthAt(int index, IEnumerable<string> patterns) =>
        index < 0 ? 0 : patterns.Select(p => Covered(index, DiaryWords.Fold(p).Split(' '))).DefaultIfEmpty(0).Max();

    /// <summary>Whether one of the patterns starts at a word.</summary>
    public bool Is(int index, IEnumerable<string> patterns) => LengthAt(index, patterns) > 0;

    /// <summary>Every place a pattern is found, the longest first at each place, and takes the words.</summary>
    public IReadOnlyList<(int Start, int Length)> Find(IReadOnlyList<string> patterns)
    {
        var found = new List<(int Start, int Length)>();
        for (var i = 0; i < Count; i++)
        {
            if (LengthAt(i, patterns) is > 0 and var length && !Enumerable.Range(i, length).Any(IsTaken))
            {
                Take(i, length);
                found.Add((i, length));
            }
        }

        return found;
    }

    private int Covered(int index, string[] pattern)
    {
        var at = index;
        for (var p = 0; p < pattern.Length; p++)
        {
            if (pattern[p] == "..")
            {
                var rest = pattern[(p + 1)..];
                for (var skipped = 0; skipped <= Gap; skipped++)
                {
                    if (Covered(at + skipped, rest) is > 0 and var length)
                    {
                        return at + skipped + length - index;
                    }
                }

                return 0;
            }

            if (!Fits(this[at], pattern[p]))
            {
                return 0;
            }

            at++;
        }

        return at - index;
    }

    private static bool Fits(string word, string pattern) => word.Length > 0 && (pattern[0], pattern[^1]) switch
    {
        ('*', '*') => word.Contains(pattern[1..^1], StringComparison.Ordinal),
        ('*', _) => word.EndsWith(pattern[1..], StringComparison.Ordinal),
        (_, '*') => word.StartsWith(pattern[..^1], StringComparison.Ordinal),
        _ => string.Equals(word, pattern, StringComparison.Ordinal),
    };

    [GeneratedRegex(@"\d{1,2}[:.]\d{2}(?!\d)|\d+|\p{L}[\p{L}\p{M}]*")]
    private static partial Regex Words();
}
