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
        var needsDough = found.Exists(IsFlourOrDough);
        return found.ConvertAll(f =>
        {
            var role = RoleInLine(f);
            if (role == f.Entry.Grain)
            {
                return f;
            }

            // The recipe needs the flour or the dough, so a swap for the pasta it is made into is none for the
            // line. Butter for the bread has no swap for gluten itself, so there the bread keeps its own.
            IReadOnlyList<TraitAlternative> alternatives = role == GrainRole.Purpose && needsDough
                ? [.. f.Entry.Alternatives.Where(a => !a.FixesTraits.HasFlag(FoodTraits.Gluten))]
                : f.Entry.Alternatives;
            return (f.Entry with { Grain = role, Alternatives = alternatives }, f.End);
        });

        GrainRole RoleInLine((TraitEntry Entry, int End) f)
        {
            var start = f.End - f.Entry.Key.Length;
            var (part, offset) = PartAt(start, canonical, raw);
            var at = start - offset;
            if (PurposeSpans(part, raw).Any(span => span.Start <= at && at < (IsAfterDough(span.Start, offset) ? span.End : span.NounEnd))
                || DescribesFlour(f, found, text, joined))
            {
                return GrainRole.Purpose;
            }

            if (!f.Entry.Grain.HasFlag(GrainRole.Whole))
            {
                return f.Entry.Grain == GrainRole.Flour && IsFlourOfFilling() ? GrainRole.Whole : f.Entry.Grain;
            }

            if (SaysWhatFlourIsMadeOf(start, at, part, offset))
            {
                return GrainRole.Flour;
            }

            // "Dinkelmehl", "Dinkel-Mürbeteig": the grain is part of that word and has its role.
            var (product, _) = found.Find(p => p.Entry.Grain is GrainRole.Flour or GrainRole.Dough
                && HeadStart(p) >= f.End && JoinsOnly(text[f.End..HeadStart(p)]));
            return product is { Grain: GrainRole.Flour } && IsFlourOfFilling()
                ? GrainRole.Whole
                : product?.Grain
                    ?? (hasBake && (IsWholeGrain(text, start, f.End) || IsFilling(at, part, offset, found)) ? GrainRole.Whole : f.Entry.Grain);

            bool IsFlourOfFilling()
            {
                return hasBake && !SaysWhatFlourIsMadeOf(start, at, part, offset) && IsFillingMadeFrom(at, part, offset, found);
            }
        }

        // "Paniermehl aus Dinkel", "Paniermehl (Dinkel)": no food of its own next to the crumbs.
        bool SaysWhatFlourIsMadeOf(int start, int at, string part, int offset)
        {
            return found.Exists(p => p.Entry.Grain == GrainRole.Flour && p.End >= offset && p.End <= start
                && ((MadeOfRegex().IsMatch(text[p.End..start]) && !text[p.End..start].Contains(" und ", StringComparison.Ordinal))
                    || NoteRegex().Matches(part).Any(note => Fold(part[..note.Index]).Length == p.End - offset
                        && at < Fold(part[..(note.Index + note.Length)]).Length)));
        }

        // Behind flour or a dough the whole purpose is about it ("Mehl für Kuchen und Spätzle"); behind another food
        // words after the first noun may belong to that food ("Schnitzel für 4 Personen paniert").
        bool IsAfterDough(int purposeStart, int offset)
        {
            return found.Exists(p => IsFlourOrDough(p) && p.End > offset && p.End - offset <= purposeStart);
        }
    }

    private static bool IsFlourOrDough((TraitEntry Entry, int End) match) =>
        match.Entry.Grain == GrainRole.Flour || (match.Entry.Grain == GrainRole.Dough && !match.Entry.Bake);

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
    /// True when the word follows a "mit", "gefüllt" or "Füllung": added to the bake ("Strudel mit Spinat, Dinkel
    /// und Feta"), unless the line goes back to the dough before it ("Strudel mit Äpfeln, Teig aus Dinkel").
    /// </summary>
    private static bool IsFilling(int start, string part, int offset, List<(TraitEntry Entry, int End)> found)
    {
        return FillingWordRegex().Match(part) is { Success: true } added
            && Fold(part[..added.Index]).Length <= start
            && !DoughLabelRegex().IsMatch(Fold(part)[..start])
            && !MadeFromRegex().Matches(part, added.Index).Any(IsDoughMadeFrom);

        bool IsDoughMadeFrom(Match from)
        {
            return IsWithin(start, part, from)
                && NamesOnlyGrain(Fold(part)[Fold(part[..(from.Index + "aus".Length)]).Length..start])
                && CannotBeOfGrain(part[..from.Index], offset, found);
        }

        // "aus der Dose und Dinkel" tells where the food in front comes from, the grain is another food.
        bool NamesOnlyGrain(string between)
        {
            var words = between[..(between.LastIndexOf(' ', StringComparison.Ordinal) + 1)].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return words.Index().All(w => GrainNoteRegex().IsMatch(w.Item)
                || IsGrain(w.Item)
                || (w.Item is "und" or "oder" && w.Index > 0 && IsGrain(words[w.Index - 1])));
        }

        bool IsGrain(string word)
        {
            return found.Exists(f => f.Entry.Grain.HasFlag(GrainRole.Dough) && word.Contains(f.Entry.Key, StringComparison.Ordinal));
        }
    }

    /// <summary>
    /// "Strudel mit Bratlingen aus <b>Dinkelmehl</b>". Flour right behind "mit" is the dough's ("Kuchen mit
    /// Dinkelmehl"), so only an "aus" behind a food that can be made of it tells.
    /// </summary>
    private static bool IsFillingMadeFrom(int start, string part, int offset, List<(TraitEntry Entry, int End)> found)
    {
        return FillingWordRegex().Match(part) is { Success: true } added
            && MadeFromRegex().Matches(part, added.Index).Any(from =>
                IsWithin(start, part, from) && !CannotBeOfGrain(part[..from.Index], offset, found));
    }

    private static bool IsWithin(int start, string part, Match words) =>
        Fold(part[..words.Index]).Length <= start && start < Fold(part[..(words.Index + words.Length)]).Length;

    /// <summary>
    /// Patties and a "Füllung" can be made of spelt, apples and quark cannot, so there "aus" is said of the bake.
    /// A word nobody knows counts as the first kind: no swap is better than one that leaves the gluten.
    /// </summary>
    private static bool CannotBeOfGrain(string before, int offset, List<(TraitEntry Entry, int End)> found)
    {
        var word = LastWordRegex().Match(before).Value;
        var folded = Fold(word);
        var end = offset + Fold(before).TrimEnd().Length;
        return DoughPartRegex().IsMatch(folded)
            || (!AlsoOfGrainRegex().IsMatch(folded)
                && (PlainFoodRegex().IsMatch(folded) || AllergenFreeFoods.Embedded.Contains(word) || found.Exists(IsPlainFood)));

        bool IsPlainFood((TraitEntry Entry, int End) f)
        {
            var ending = end - f.End;
            return ending >= 0 && ending < folded.Length && FoodEndings.Contains(folded[^ending..], StringComparer.Ordinal)
                && f.Entry is { MeatForm: false, Bake: false }
                && (f.Entry.Contains | f.Entry.MayContain) is var traits
                && traits != FoodTraits.None && !traits.HasFlag(FoodTraits.Gluten);
        }
    }

    private static readonly string[] FoodEndings = ["", "n", "s", "e", "en", "er", "es"];

    [GeneratedRegex(@"^[a-z]* (?:[a-z]+ ){0,2}(?:aus|von|vom) (?:[a-z]+ ){0,2}[a-z]*$", RegexOptions.CultureInvariant)]
    private static partial Regex MadeOfRegex();

    [GeneratedRegex(@"^s? ?(?:koern|korn|kern|reis|graupe|gruetze|risotto)", RegexOptions.CultureInvariant)]
    private static partial Regex WholeGrainRegex();

    [GeneratedRegex(@"(?<!\p{L})(?:mit|gef(?:ü|ue)llt|[\p{L}-]*(?:f(?:ü|ue)llung(?:en)?|bel(?:a|ä)ge?))(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FillingWordRegex();

    [GeneratedRegex(@"(?<!\p{L})aus(?!\p{L})[^,():;]*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MadeFromRegex();

    /// <summary>What a bake is made of around its filling.</summary>
    [GeneratedRegex("(?:teig|boden|boeden|huelle|kruste|streusel|mantel)[ens]{0,2}$", RegexOptions.CultureInvariant)]
    private static partial Regex DoughPartRegex();

    /// <summary>Mixtures and foods too general for an entry that ends a longer name.</summary>
    [GeneratedRegex("(?:gemuese|obst|fruecht|kraeuter|beere|zwetschge)[ens]{0,2}$", RegexOptions.CultureInvariant)]
    private static partial Regex PlainFoodRegex();

    /// <summary>What is also sold made of grain under the same name ("Kochsahne aus Dinkel", "Schnitzel aus Weizen").</summary>
    [GeneratedRegex("""
        milch|drink|sahne|rahm|creme|sauce|sosse|schnitzel|geschnetzelt|gulasch|filet|soja|tofu|tempeh
        |flocke|korn|koern|keim|spross|griess|gruetze|brei|chip|crunch|kleie|staerke|protein|pulver|sirup|malz
        """, RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex AlsoOfGrainRegex();

    /// <summary>"Teig: Dinkel"</summary>
    [GeneratedRegex("(?:teig|boden) (?:[a-z]+em |bio )?$", RegexOptions.CultureInvariant)]
    private static partial Regex DoughLabelRegex();

    /// <summary>"aus <b>feinem</b> Dinkel"</summary>
    [GeneratedRegex("^(?:[a-z]*em|bio|vollkorn|voll|ur)$", RegexOptions.CultureInvariant)]
    private static partial Regex GrainNoteRegex();

    [GeneratedRegex(@"\p{L}[\p{L}-]*(?=\P{L}*$)", RegexOptions.CultureInvariant)]
    private static partial Regex LastWordRegex();
}
