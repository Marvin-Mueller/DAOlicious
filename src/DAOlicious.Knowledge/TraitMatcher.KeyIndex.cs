namespace DAOlicious.Knowledge;

/// <summary>
/// Which entries a text can hold at all. A line of a recipe holds a handful of the thousands of keys, and one
/// rating matches dozens of texts, so asking every entry for its key took nearly all the time of a rating.
/// </summary>
public sealed partial class TraitMatcher
{
    private readonly KeyIndex _keys;
    private readonly TraitEntry[] _nameEntries;
    private readonly TraitEntry[] _bridges;

    /// <summary>The entries by the first two letters of their key.</summary>
    private sealed class KeyIndex(IReadOnlyList<TraitEntry> entries)
    {
        private readonly Dictionary<(char First, char Second), int[]> _byStart = Enumerable.Range(0, entries.Count)
            .GroupBy(i => StartOf(entries[i].Key))
            .ToDictionary(g => g.Key, g => g.ToArray());

        /// <summary>
        /// The entries whose key stands anywhere in the folded text, whatever their mode, in the order of
        /// traits.json: it decides between two matches of the same rank.
        /// </summary>
        public List<TraitEntry> In(string text)
        {
            var found = new SortedSet<int>();
            for (var start = 0; start < text.Length; start++)
            {
                var rest = text.AsSpan(start);
                AddKeysAt(rest, StartOf(rest), found);
                if (rest.Length > 1)
                {
                    AddKeysAt(rest, StartOf(rest[..1]), found);
                }
            }

            return [.. found.Select(i => entries[i])];
        }

        private void AddKeysAt(ReadOnlySpan<char> rest, (char First, char Second) start, SortedSet<int> found)
        {
            foreach (var i in _byStart.GetValueOrDefault(start, []))
            {
                if (rest.StartsWith(entries[i].Key, StringComparison.Ordinal))
                {
                    _ = found.Add(i);
                }
            }
        }

        /// <summary>A key of one letter has no second one.</summary>
        private static (char First, char Second) StartOf(ReadOnlySpan<char> text) => (text[0], text.Length > 1 ? text[1] : '\0');
    }
}
