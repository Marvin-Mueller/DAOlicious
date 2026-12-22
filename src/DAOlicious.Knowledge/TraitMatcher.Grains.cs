using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Which part of the line a grain word stands for (<see cref="GrainRole"/>), where only the line tells.</summary>
public sealed partial class TraitMatcher
{
    /// <summary>
    /// The entry says what a grain word usually stands for. The line can say otherwise: it names only
    /// what the food is for ("Mehl für <b>Spätzle</b>", "<b>Pizza</b>mehl"), or the grain is cooked whole.
    /// </summary>
    private static List<(TraitEntry Entry, int End)> WithGrainRoles(
        List<(TraitEntry Entry, int End)> found, string text, string joined, string canonical, string raw)
    {
        var hasBake = found.Exists(f => f.Entry.Bake);
        return found.ConvertAll(f => RoleInLine(f) is var role && role == f.Entry.Grain ? f : (f.Entry with { Grain = role }, f.End));

        GrainRole RoleInLine((TraitEntry Entry, int End) f)
        {
            var start = f.End - f.Entry.Key.Length;
            var (part, offset) = PartAt(start, canonical, raw);
            if (PurposeSpans(part, raw).Any(span => span.Start <= start - offset && start - offset < span.NounEnd)
                || DescribesFlour(f, found, text, joined))
            {
                return GrainRole.Purpose;
            }

            if (!f.Entry.Grain.HasFlag(GrainRole.Whole))
            {
                return f.Entry.Grain;
            }

            // "Dinkelmehl", "Dinkel-Mürbeteig": the grain is part of that word and has its role.
            var (product, _) = found.Find(p => p.Entry.Grain is GrainRole.Flour or GrainRole.Dough
                && HeadStart(p) >= f.End && JoinsOnly(text[f.End..HeadStart(p)]));
            return product?.Grain
                ?? (hasBake && (IsWholeGrain(text, start, f.End) || IsAdded(start - offset, part)) ? GrainRole.Whole : f.Entry.Grain);
        }
    }

    /// <summary>A bridged entry ("gerstenmehl" in "Gersten-Vollkornmehl") matches only its head, see TraitMatcher.Bridges.cs.</summary>
    private static int HeadStart((TraitEntry Entry, int End) match) =>
        match.End - (match.Entry.Bridges ? match.Entry.AlternativesOf! : match.Entry.Key).Length;

    /// <summary>True when both ends belong to one word or stand next to each other ("Dinkel-Vollkornmehl").</summary>
    private static bool JoinsOnly(string gap) => !TrimFirstSpace(gap).Contains(' ', StringComparison.Ordinal);

    private static string TrimFirstSpace(string gap) => gap is [' ', .. var rest] ? rest : gap;

    /// <summary>"<b>Pizza</b>mehl", "Brösel aus altem <b>Brot</b>": the other word says what the flour is for or what the crumbs are made of.</summary>
    private static bool DescribesFlour(
        (TraitEntry Entry, int End) match, List<(TraitEntry Entry, int End)> found, string text, string joined)
    {
        var (entry, end) = match;
        var start = end - entry.Key.Length;
        return entry.Grain == GrainRole.None
            && (entry.Contains | entry.MayContain).HasFlag(FoodTraits.Gluten)
            && found.Exists(f => f.Entry.Grain == GrainRole.Flour
                && (f.End <= start
                    ? MadeOfRegex().IsMatch(text[f.End..start])
                    : CutLinks.Any(link => joined.Contains(entry.Key + link + f.Entry.Key, StringComparison.Ordinal))));
    }

    /// <summary>"Dinkelkörner" and "Zartweizen" are cooked whole, not baked as flour.</summary>
    private static bool IsWholeGrain(string text, int start, int end) =>
        WholeGrainRegex().IsMatch(text[end..]) || text[..start].EndsWith("zart", StringComparison.Ordinal);

    /// <summary>True when the word follows a "mit": added to the bake ("Strudel mit Dinkel"), unless "aus" names the dough again.</summary>
    private static bool IsAdded(int start, string part) =>
        AddedRegex().Matches(part).Any(added =>
            Fold(part[..added.Index]).Length <= start && start < Fold(part[..(added.Index + added.Length)]).Length);

    [GeneratedRegex(@"^[a-z]* (?:aus|von|vom) (?:[a-z]+ )?[a-z]*$", RegexOptions.CultureInvariant)]
    private static partial Regex MadeOfRegex();

    [GeneratedRegex(@"^s? ?(?:koern|korn|kern|reis|graupe|gruetze|risotto)", RegexOptions.CultureInvariant)]
    private static partial Regex WholeGrainRegex();

    [GeneratedRegex(@"(?<!\p{L})mit(?!\p{L})(?:(?!(?<!\p{L})aus(?!\p{L}))[^,():;])*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AddedRegex();
}
