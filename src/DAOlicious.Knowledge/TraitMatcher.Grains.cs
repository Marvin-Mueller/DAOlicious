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
        var hasFlour = found.Exists(f => f.Entry.Grain == GrainRole.Flour);
        return found.ConvertAll(f =>
        {
            var role = RoleInLine(f);
            if (role == f.Entry.Grain)
            {
                return f;
            }

            // The recipe needs the flour, so a swap for the pasta it is made into is none for the line.
            // Butter for the bread has no swap for gluten itself, so there the bread keeps its own.
            var alternatives = role == GrainRole.Purpose && hasFlour ? [] : f.Entry.Alternatives;
            return (f.Entry with { Grain = role, Alternatives = alternatives }, f.End);
        });

        GrainRole RoleInLine((TraitEntry Entry, int End) f)
        {
            var start = f.End - f.Entry.Key.Length;
            var (part, offset) = PartAt(start, canonical, raw);
            var at = start - offset;
            if (PurposeSpans(part, raw).Any(span => span.Start <= at && at < (IsAfterFlour(span.Start, offset) ? span.End : span.NounEnd))
                || DescribesFlour(f, found, text, joined))
            {
                return GrainRole.Purpose;
            }

            if (!f.Entry.Grain.HasFlag(GrainRole.Whole))
            {
                return f.Entry.Grain;
            }

            if (SaysWhatFlourIsMadeOf(start, at, part, offset))
            {
                return GrainRole.Flour;
            }

            // "Dinkelmehl", "Dinkel-Mürbeteig": the grain is part of that word and has its role.
            var (product, _) = found.Find(p => p.Entry.Grain is GrainRole.Flour or GrainRole.Dough
                && HeadStart(p) >= f.End && JoinsOnly(text[f.End..HeadStart(p)]));
            return product?.Grain
                ?? (hasBake && (IsWholeGrain(text, start, f.End) || IsFilling(at, part)) ? GrainRole.Whole : f.Entry.Grain);
        }

        // "Paniermehl aus Dinkel", "Paniermehl (Dinkel)": no food of its own next to the crumbs.
        bool SaysWhatFlourIsMadeOf(int start, int at, string part, int offset)
        {
            return found.Exists(p => p.Entry.Grain == GrainRole.Flour && p.End >= offset && p.End <= start
                && ((MadeOfRegex().IsMatch(text[p.End..start]) && !text[p.End..start].Contains(" und ", StringComparison.Ordinal))
                    || NoteRegex().Matches(part).Any(note => Fold(part[..note.Index]).Length == p.End - offset
                        && at < Fold(part[..(note.Index + note.Length)]).Length)));
        }

        // Behind flour the whole purpose is about it ("Mehl für Kuchen und Spätzle"); behind another food
        // words after the first noun may belong to that food ("Schnitzel für 4 Personen paniert").
        bool IsAfterFlour(int purposeStart, int offset)
        {
            return found.Exists(p => p.Entry.Grain == GrainRole.Flour && p.End > offset && p.End - offset <= purposeStart);
        }
    }

    /// <summary>What a bracket says of the word in front of it, unless it adds or offers another food.</summary>
    [GeneratedRegex(@"\s*\((?!\s*(?:\+|(?:mit|und|oder|plus|sowie|dazu|gef(?:ü|ue)llt)(?!\p{L})))[^()]*\)?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NoteRegex();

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

    /// <summary>
    /// True when the word follows a "mit" or "gefüllt": added to the bake ("Strudel mit Spinat, Dinkel und Feta"),
    /// unless "aus" names the dough again.
    /// </summary>
    private static bool IsFilling(int start, string part) =>
        FillingWordRegex().Match(part) is { Success: true } added
        && Fold(part[..added.Index]).Length <= start
        && !MadeFromRegex().Matches(part, added.Index).Any(from =>
            Fold(part[..from.Index]).Length <= start && start < Fold(part[..(from.Index + from.Length)]).Length);

    [GeneratedRegex(@"^[a-z]* (?:[a-z]+ ){0,2}(?:aus|von|vom) (?:[a-z]+ ){0,2}[a-z]*$", RegexOptions.CultureInvariant)]
    private static partial Regex MadeOfRegex();

    [GeneratedRegex(@"^s? ?(?:koern|korn|kern|reis|graupe|gruetze|risotto)", RegexOptions.CultureInvariant)]
    private static partial Regex WholeGrainRegex();

    [GeneratedRegex(@"(?<!\p{L})(?:mit|gef(?:ü|ue)llt)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FillingWordRegex();

    [GeneratedRegex(@"(?<!\p{L})aus(?!\p{L})[^,():;]*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MadeFromRegex();
}
