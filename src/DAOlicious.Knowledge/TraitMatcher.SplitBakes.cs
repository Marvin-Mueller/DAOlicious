using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Bakes whose last word part says too little on its own: "Schnecken" are also snails, "Stangen" also
/// leek and cinnamon. They count by what stands right before them, in the same word
/// ("Käseschnecken"), before a hyphen ("Käse-Schnecken") or before a space ("Käse Schnecken").
/// </summary>
public sealed partial class TraitMatcher
{
    /// <summary>The entries of <see cref="TraitEntry.After"/> behind their foods, and buns written in two words.</summary>
    private List<(int Start, int End, int Rank, TraitEntry Entry)> SplitBakeCandidates(
        List<TraitEntry> writtenKeys, string text, string joined, LineShape shape, List<(int Start, int End, int Rank, TraitEntry Entry)> foods)
    {
        var bakes = new List<(int Start, int End, int Rank, TraitEntry Entry)>();
        foreach (var entry in writtenKeys.Where(e => e.After is not null || IsSnailWord(e)))
        {
            foreach (var start in Occurrences(text, entry.Key, TraitMatchMode.Part).Where(s => s > 0))
            {
                var end = start + entry.Key.Length;
                var twoWords = text[start - 1] == ' ';
                var firstEnd = twoWords ? start - 1 : start;
                var first = text[WordStart(text, firstEnd)..firstEnd];
                if (twoWords && !shape.Phrases.Any(p => $" {p}".Contains($" {first} {entry.Key}", StringComparison.Ordinal)))
                {
                    continue;
                }

                if (entry.After is { } after)
                {
                    if (after.Contains(FoodEndingAt(firstEnd, text, foods), StringComparer.Ordinal))
                    {
                        bakes.Add((start, end, RankOf(entry), entry));
                    }
                }
                else if (twoWords && (end == text.Length || text[end] == ' ')
                    && SnailOrBun(entry, first, text[..firstEnd], joined, isName: firstEnd == first.Length && end == shape.NameEnd) is { } meant)
                {
                    bakes.Add((start, end, RankOf(meant), meant));
                }
            }
        }

        return bakes;
    }

    /// <summary>
    /// "Käse-Schnecken" are buns like "Käseschnecken". "Bio-Schnecken" only say how they are sold, so they
    /// read like bare "Schnecken": snails as the name of the line, nothing anywhere else. Small or frozen
    /// ones are often pastries, so there the bun is possible too. After a space only the usual filling of
    /// a bun counts, because any other word may just describe the snails.
    /// </summary>
    private TraitEntry? SnailOrBun(TraitEntry bun, string first, string before, string joined, bool isName)
    {
        if (!SoldAs.Contains(first, StringComparer.Ordinal))
        {
            return IsBun(before) || joined.Contains(first + bun.Key, StringComparison.Ordinal) ? bun : null;
        }

        if (!isName)
        {
            return null;
        }

        var snails = Entries.First(e => e.Mode == TraitMatchMode.Name && e.Key == bun.Key);
        return first is "mini" or "tk"
            ? snails with { MayContain = snails.MayContain | bun.Contains | bun.MayContain, Lactose = bun.Lactose }
            : snails;
    }

    /// <summary>
    /// Key of the longest food that ends at <paramref name="end"/>, also before a linking "n"
    /// ("Pistazie<b>n</b>ecken"). The longest, so "Leberkäsestange" is no cheese stick.
    /// </summary>
    private static string? FoodEndingAt(int end, string text, List<(int Start, int End, int Rank, TraitEntry Entry)> foods) =>
        foods
            .Where(f => f.End == end || (f.End == end - 1 && text[f.End] == 'n'))
            .OrderByDescending(f => f.Rank)
            .Select(f => f.Entry.Key)
            .FirstOrDefault();

    /// <summary>
    /// The pastry a food is the filling of ("<b>Käse</b>stangen"), null for any other food. Both are one
    /// product: the filling has no swap of its own, and it goes with the pastry when that is only the
    /// purpose of the line ("Zucker für die Nussecken").
    /// </summary>
    private static (TraitEntry Entry, int End)? SplitBakeAround((TraitEntry Entry, int End) food, List<(TraitEntry Entry, int End)> found, string text)
    {
        foreach (var bake in found)
        {
            var gap = bake.End - bake.Entry.Key.Length - food.End;
            if (bake.Entry.After is not null && gap is >= 0 and <= 2 && text.AsSpan(food.End, gap) is "" or "n" or " " or "n ")
            {
                return bake;
            }
        }

        return null;
    }

    /// <summary>
    /// What folding hides: where the food in the canonical name ends, how long that name is, and the stretches of the line that hold nothing
    /// but words, spaces and hyphens. "Parmesan (1 Stange)" and "Mandeln, 1 Stange Zimt" are no pastry.
    /// </summary>
    private sealed record LineShape(int NameEnd, int NameLength, IReadOnlyList<string> Phrases)
    {
        /// <summary>An aside ("zum Bestreichen") was taken out of the text.</summary>
        public bool HasAsides { get; init; }

        public static LineShape Of(AsideSplit name, AsideSplit line) =>
            new(Fold(name.InFront).Length, Fold(name.Content).Length, [.. new[] { name.Content, line.Content }.SelectMany(part => BetweenWordsRegex().Split(part)).Select(Fold)])
            {
                HasAsides = name.HasAsides || line.HasAsides,
            };
    }

    [GeneratedRegex(@"[^\p{L}\p{M}\s-]+", RegexOptions.CultureInvariant)]
    private static partial Regex BetweenWordsRegex();
}
