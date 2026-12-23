using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// The first part of a joined bake ("<b>Hack</b>strudel", "<b>Rum</b>-Kuchen"). The bake itself says
/// nothing about its filling, so the filling is matched as a food of its own, and one that nobody
/// knows leaves the line unchecked (<see cref="TraitMatch.OpenFilling"/>).
/// </summary>
public sealed partial class TraitMatcher
{
    /// <summary>
    /// Entries that hold only at the end of a word ("rum", "wein", "aal") and are the filling of a
    /// bake: without this "Rumkuchen" would hold no alcohol, because the word goes on after "rum".
    /// Ranked below every other entry, so nothing found before is lost ("Kirschkuchen" stays the cherry, not the spirit),
    /// except an animal named with its cut: "Brosmenfiletstrudel" is the fish, not the breadcrumbs.
    /// </summary>
    private IEnumerable<(int Start, int End, int Rank, TraitEntry Entry)> FillingCandidates(
        string text, string joined, IEnumerable<(int Start, int End, int Rank, TraitEntry Entry)> candidates)
    {
        foreach (var bake in candidates.Where(c => c.Entry.Bake).Select(c => c.Start).Distinct())
        {
            // "Gemüsequiche", "Gemüse-Quiche": the mixture may hold there what it may hold alone.
            if (Entries.FirstOrDefault(e => e.Mixture && EndsAsFirstPart(e.Key, bake, text, joined)) is { } mixture)
            {
                var mixtureEnd = text[bake - 1] == ' ' ? bake - 1 : bake;
                yield return (mixtureEnd - mixture.Key.Length, mixtureEnd, 0, mixture);
            }

            var wordStart = WordStart(text, bake);
            var filling = text[wordStart..bake];
            foreach (var entry in Entries)
            {
                var begins = filling.StartsWith(entry.Key, StringComparison.Ordinal);
                var fits = entry.Mode switch
                {
                    TraitMatchMode.Word => filling == entry.Key,
                    // The word ends where the bake starts, so the rules for cuts read the filling alone:
                    // "Störfiletstrudel" is the fish, "Köhlerstrudel" without a cut is not.
                    TraitMatchMode.Cuts => begins && OnlyCutsRegex().IsMatch(filling, entry.Key.Length),
                    TraitMatchMode.BeforeCut => begins && BeforeCutRegex().IsMatch(filling, entry.Key.Length),
                    TraitMatchMode.Suffix => filling.Length > entry.Key.Length && filling.EndsWith(entry.Key, StringComparison.Ordinal),
                    TraitMatchMode.Prefix or TraitMatchMode.Part or TraitMatchMode.Name or _ => false,
                };
                if (fits)
                {
                    var start = entry.Mode == TraitMatchMode.Suffix ? bake - entry.Key.Length : wordStart;
                    yield return (start, start + entry.Key.Length, entry.Mode == TraitMatchMode.BeforeCut ? RankOf(entry) : 0, entry);
                }
            }
        }
    }

    /// <summary>True when the key is the whole first part of the bake, in the same word or before a hyphen.</summary>
    private static bool EndsAsFirstPart(string key, int bake, string text, string joined) =>
        FirstPartOf(bake, text[bake..WordEnd(text, bake)], text, joined) is (var start, var end) && text.AsSpan(start, end - start).SequenceEqual(key);

    /// <summary>The longer entry wins, and an animal named with its cut wins over the same word alone.</summary>
    private static int RankOf(TraitEntry entry) =>
        (entry.Key.Length * 2) + (entry.Mode == TraitMatchMode.BeforeCut ? 1 : 0);

    /// <summary>
    /// True when the first part of a joined bake is neither a food with an entry nor a reviewed plain word.
    /// A plain word or a mixture says nothing about what stands in front of it ("<b>Maronen</b>-Weihnachtskuchen",
    /// "<b>Maronen</b>-Gemüse-Quiche"), so there the part before it is looked at as well.
    /// </summary>
    private static bool HasOpenFilling(List<(TraitEntry Entry, int End)> found, string text, string joined) =>
        found.Any(bake => bake.Entry.Bake && IsOpenBefore(bake.End - bake.Entry.Key.Length, bake.Entry.Key, found, text, joined));

    private static bool IsOpenBefore(int bakeStart, string bake, List<(TraitEntry Entry, int End)> found, string text, string joined)
    {
        while (FirstPartOf(bakeStart, bake, text, joined) is (var start, var end))
        {
            var part = text[start..end];
            var saysNothingBefore = IsPlainFirstPart(part, text.AsSpan(end))
                || found.Exists(f => f.Entry.Mixture && f.End == end && f.Entry.Key == part);
            if (!saysNothingBefore)
            {
                return !BunParts.Any(bun => part.EndsWith(bun, StringComparison.Ordinal))
                    && !found.Exists(f => f.Entry.States && f.End - f.Entry.Key.Length < end && f.End > start);
            }

            bakeStart = start;
            bake = part + bake;
        }

        return false;
    }

    /// <summary>"Bourbon" is plain only before vanilla, where it names the variety; before anything else it is the whiskey.</summary>
    private static bool IsPlainFirstPart(string part, ReadOnlySpan<char> behind) =>
        PlainFirstParts.Contains(part, StringComparer.Ordinal) || (part == "bourbon" && behind.TrimStart(' ').StartsWith("vanille"));

    private static (int Start, int End)? FirstPartOf(int start, string bake, string text, string joined)
    {
        var wordStart = WordStart(text, start);
        if (wordStart < start)
        {
            return (wordStart, start);
        }

        if (start == 0)
        {
            return null;
        }

        var before = WordStart(text, start - 1);
        return ContainsKey(joined, text[before..(start - 1)], bake, string.Empty) ? (before, start - 1) : null;
    }

    /// <summary>
    /// True when the line without its hyphens holds the key between the two words. A hyphen inside the key is
    /// gone there too ("Maronen-<b>Kokos-Ecken</b>"), while a space stays ("Obst-<b>Pizza Stange</b>").
    /// </summary>
    private static bool ContainsKey(string joined, string before, string key, string behind) =>
        joined.Contains(before + key + behind, StringComparison.Ordinal)
        || joined.Contains(before + key.Replace(" ", string.Empty, StringComparison.Ordinal) + behind, StringComparison.Ordinal);

    private static int WordStart(string text, int position) =>
        text.AsSpan(0, position).LastIndexOf(' ') + 1;

    /// <summary>First parts that only say how the food is sold.</summary>
    private static readonly string[] SoldAs = ["bio", "mini", "tk"];

    /// <summary>First parts that name a shape, an occasion, a small size or how it is sold, not a filling.</summary>
    private static readonly string[] PlainFirstParts =
    [
        "marmor", "napf", "blech", "ruehr", "sand", "kasten", "topf", "tassen", "streusel", "geburtstags", "hochzeits",
        "christ", "weihnachts", "advents", "silvester", "faschings", "fasnachts", "karnevals", "oster", "baby", "low", "carb", .. SoldAs,
    ];

    /// <summary>
    /// The words that name a food of the line and where they start: the canonical name, or every
    /// part of a joined one, so "Teig und Butter" holds the dough like "Teig" alone.
    /// </summary>
    private static List<(string Name, int Start)> NameHeads(string canonical)
    {
        if (JoinedFoods.Parts(canonical) is not { Count: > 0 } parts)
        {
            return [NameHead(canonical)];
        }

        var text = Fold(canonical);
        var heads = new List<(string Name, int Start)>();
        var offset = 0;
        foreach (var part in parts)
        {
            var at = text.IndexOf(Fold(part), offset, StringComparison.Ordinal);
            if (at < 0)
            {
                continue;
            }

            var (name, start) = NameHead(part);
            heads.Add((name, at + start));
            offset = at + Fold(part).Length;
        }

        return heads;
    }
}
