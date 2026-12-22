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

        var traits = entry.Contains;
        if ((traits & TreeNutKinds.All) != FoodTraits.None)
        {
            traits &= ~FoodTraits.TreeNuts;
        }

        if (namesKind || entry.Species)
        {
            traits &= ~(FoodTraits.Meat | FoodTraits.MammalMeat);
        }

        return TreeNutKinds.WithKinds(MeatKinds.WithKinds(traits));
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

    /// <summary>Linking letters between a protein word and the cut ("Linse<b>n</b>schnitzel").</summary>
    private static readonly string[] CutLinks = ["", "n", "s", "e", "en"];

    /// <summary>
    /// A bare meat cut or dish ("Filetstreifen", "Steak", "Geschnetzeltes") right after a fish,
    /// seafood or plant protein in the same word or the word before ("Lachsfiletstreifen",
    /// "Tofu-Geschnetzeltes", "Thunfisch Steak") is that protein, not meat: the cut loses its
    /// meat traits and its meat substitutes, but keeps those for its breading ("Fischnuggets").
    /// One rule instead of a counter-entry per pair. A meat dish behind a comma or "+" is a food of
    /// its own ("Lachs, Pulled Pork"), while a cut or a breading there still describes the fish ("Lachs, Filet", "Lachs, Nuggets").
    /// </summary>
    private static List<(TraitEntry Entry, int End)> WithoutMeatOfProteinCuts(List<(TraitEntry Entry, int End)> found, string text, List<int> gaps)
    {
        const FoodTraits meat = FoodTraits.Meat | MeatKinds.All;
        const FoodTraits seafood = FoodTraits.Fish | FoodTraits.Crustaceans | FoodTraits.Molluscs;
        static bool IsProtein(TraitEntry e)
        {
            return (e.Protein || (e.Contains & seafood) != FoodTraits.None) && (e.Contains & meat) == FoodTraits.None;
        }

        return found.ConvertAll(f =>
        {
            if (!f.Entry.Cut)
            {
                return f;
            }

            var start = f.End - f.Entry.Key.Length;
            var afterProtein = found.Any(p => IsProtein(p.Entry) && p.End <= start
                && !(f.Entry.Bake && f.Entry.Contains.HasFlag(FoodTraits.Meat) && gaps.Exists(g => p.End <= g && g < start))
                && TrimOneSpace(text[p.End..start]) is var gap
                && (CutLinks.Contains(gap, StringComparer.Ordinal) || OnlyCutsBetweenRegex().IsMatch(gap)));
            return afterProtein
                ? (f.Entry with
                {
                    Contains = f.Entry.Contains & ~meat,
                    MayContain = f.Entry.MayContain & ~meat,
                    Alternatives = [.. f.Entry.Alternatives.Where(a => a.FixesTraits != FoodTraits.None && (a.FixesTraits & meat) == FoodTraits.None)],
                }, f.End)
                : f;
        });
    }

    private static string TrimOneSpace(string gap) => gap is [.. var rest, ' '] ? rest : gap;

    private static readonly string[] ListWords = ["und", "sowie"];

    [GeneratedRegex(@"[,;&+]", RegexOptions.CultureInvariant)]
    private static partial Regex SeparatorRegex();
}
