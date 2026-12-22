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
        string text, string joined, int nameEnd, List<(int Start, int End, int Rank, TraitEntry Entry)> foods)
    {
        var bakes = new List<(int Start, int End, int Rank, TraitEntry Entry)>();
        foreach (var entry in Entries.Where(e => e.After is not null || IsSnailWord(e)))
        {
            for (var start = text.IndexOf(entry.Key, StringComparison.Ordinal);
                start > 0;
                start = text.IndexOf(entry.Key, start + 1, StringComparison.Ordinal))
            {
                var end = start + entry.Key.Length;
                var twoWords = text[start - 1] == ' ';
                var endsWord = end == text.Length || text[end] == ' ';
                // The name and the written line only follow each other: "käse" + "2 Stangen Käse" is no pastry.
                if (!endsWord || (twoWords && start - 1 == nameEnd))
                {
                    continue;
                }

                var firstEnd = twoWords ? start - 1 : start;
                var holds = entry.After is { } after
                    ? after.Contains(FoodEndingAt(firstEnd, text, foods), StringComparer.Ordinal)
                    : twoWords && (IsBun(text[..firstEnd])
                        || joined.Contains(text[WordStart(text, firstEnd)..firstEnd] + entry.Key, StringComparison.Ordinal));
                if (holds)
                {
                    bakes.Add((start, end, RankOf(entry), entry));
                }
            }
        }

        return bakes;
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

    /// <summary>"<b>Käse</b>stangen" are a pastry: the food in front is its filling, so its swaps do not fit.</summary>
    private static bool IsFillingOfSplitBake((TraitEntry Entry, int End) food, List<(TraitEntry Entry, int End)> found, string text) =>
        found.Any(bake =>
        {
            var gap = bake.End - bake.Entry.Key.Length - food.End;
            return bake.Entry.After is not null && gap is >= 0 and <= 2 && text.AsSpan(food.End, gap) is "" or "n" or " " or "n ";
        });
}
