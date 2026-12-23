using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Parts of an ingredient line: which words belong together when a species settles a meat
/// guess, and what an exclusion ("ohne …") takes out.
/// </summary>
public sealed partial class TraitMatcher
{
    /// <summary>
    /// What an excluded word ("ohne …") takes out of the line: only the narrowest kind it names.
    /// "ohne Mandeln" excludes almonds, not every nut; "ohne Schwein" excludes pork, not the
    /// beef or lamb the mince may still be; "ohne Huhn" names a species that is no trait of its
    /// own and excludes no meat. A word without a kind ("ohne Fleisch", "ohne Nüsse") excludes
    /// every kind below it.
    /// </summary>
    private static FoodTraits Excludes(List<(TraitEntry Entry, int End)> excluded)
    {
        // "ohne Schweinefleisch": "fleisch" is the head of the species word, not meat as such.
        var namesKind = excluded.Any(f => f.Entry.Species || f.Entry.Contains.HasFlag(FoodTraits.Pork));
        return excluded.Aggregate(FoodTraits.None, (all, f) => all | Excludes(f.Entry, namesKind));
    }

    private static FoodTraits Excludes(TraitEntry entry, bool namesKind)
    {
        if (entry.Component)
        {
            return FoodTraits.None;
        }

        var traits = TraitFamilies.Narrowest(entry.Contains);
        if (traits.HasFlag(FoodTraits.Rye))
        {
            // "Brot ohne Roggen" still has the gluten of wheat.
            traits &= ~FoodTraits.Gluten;
        }

        if (namesKind || entry.Species)
        {
            traits &= ~(FoodTraits.Meat | FoodTraits.MammalMeat);
        }

        // "Müesli ohne Weizen" may still hold rye: only a word that can mean rye leaves it out.
        var canBeRye = entry.Key == "gluten" || (entry.Contains | entry.MayContain).HasFlag(FoodTraits.Rye);
        var kinds = TraitFamilies.WithKinds(traits);
        return canBeRye ? kinds | FoodTraits.Rye : kinds & ~FoodTraits.Rye;
    }

    /// <summary>
    /// The entries whose generic meat guess a named species settles: every entry that occurs in a
    /// part of the line (<see cref="SegmentStarts"/>) together with a species word. An entry the
    /// canonical name and the raw text both carry counts once it sits next to a species anywhere.
    /// A sausage is never settled: "Rindswurst" comes in pork casing, a poultry or lamb sausage
    /// may carry pork fat or casing, so its "may be pork" stays (<see cref="TraitEntry.Sausage"/>).
    /// </summary>
    private static HashSet<TraitEntry> NamedBySpecies(List<(TraitEntry Entry, int End)> found, List<int> starts)
    {
        int SegmentOf((TraitEntry Entry, int End) f)
        {
            return starts.Count(s => s <= f.End - f.Entry.Key.Length);
        }

        var withSpecies = found.Where(f => f.Entry.Species).Select(SegmentOf).ToHashSet();
        return found.Where(f => !f.Entry.Sausage && withSpecies.Contains(SegmentOf(f)))
            .Select(f => f.Entry)
            .ToHashSet(ReferenceEqualityComparer.Instance as IEqualityComparer<TraitEntry>);
    }

    /// <summary>
    /// Where the parts of a line start in the folded <paramref name="text"/>: the canonical name,
    /// and every item of the raw text separated by a comma, semicolon, "&", "+", "und" or "sowie"
    /// ("Putenbrust, Wiener Würstchen"). Falls back to one part when the pieces do not fold to
    /// the same text.
    /// </summary>
    private static List<int> SegmentStarts(string text, params string[] parts)
    {
        var starts = new List<int>();
        var offset = 0;
        foreach (var piece in parts.SelectMany(p => SeparatorRegex().Split(p)).Select(Fold).Where(p => p.Length > 0))
        {
            starts.Add(offset);
            offset += piece.Length + 1;
        }

        if (offset - 1 != text.Length)
        {
            return [0];
        }

        var padded = $" {text} ";
        foreach (var word in ListWords)
        {
            for (var i = padded.IndexOf($" {word} ", StringComparison.Ordinal); i >= 0;
                 i = padded.IndexOf($" {word} ", i + 1, StringComparison.Ordinal))
            {
                starts.Add(i + word.Length + 1);
            }
        }

        return starts;
    }

    private static readonly string[] ListWords = ["und", "sowie"];

    [GeneratedRegex(@"[,;&+]", RegexOptions.CultureInvariant)]
    private static partial Regex SeparatorRegex();
}
