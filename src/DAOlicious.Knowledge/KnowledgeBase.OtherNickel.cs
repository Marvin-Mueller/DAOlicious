using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>What a low-nickel swap leaves in a line that names a second food rich in nickel ("Hirse mit Kakao").</summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// A swap takes the nickel of its own food only: rice for the millet leaves the lentils of "Hirse mit
    /// <b>Linsen</b>". No other food is a word with the same swap ("<b>Zartbitter</b>schokolade"), nuts the line
    /// leaves out, the cocoa content of a chocolate, and a word that only describes the food ("Soba (<b>Buchweizen</b>)").
    /// </summary>
    private TraitAlternative LeavingOtherNickel(TraitEntry source, TraitAlternative swap, TraitMatch line, string text)
    {
        if (!swap.FixesTraits.HasFlag(FoodTraits.Nickel))
        {
            return swap;
        }

        var others = line.EntriesInLine
            .Where(e => e.Key != source.Key && e.Contains.HasFlag(FoodTraits.Nickel) && !e.Grain.HasFlag(GrainRole.Purpose)
                && e.Alternatives.All(a => a.ToDisplay != swap.ToDisplay) && !IsLeftOut(e, line))
            .ToList();
        if (others.Count == 0)
        {
            return swap;
        }

        var isChocolate = swap.ToCanonical == "weisse schokolade";
        var rest = isChocolate ? CocoaContentRegex().Replace(text, " ") : text;
        if (rest != text)
        {
            var remaining = traits.Match(rest).EntriesInLine;
            _ = others.RemoveAll(e => !remaining.Contains(e));
        }

        var parts = PartSeparatorRegex().Split(rest).Select(p => traits.Match(p).EntriesInLine).ToList();
        return others.TrueForAll(e => (IsSameFood(e, source) || (isChocolate && e.Key == "kakao")) && parts.Exists(p => p.Contains(e))
                && parts.TrueForAll(p => !p.Contains(e) || p.Any(own => own.Key == source.Key)))
            ? swap
            : swap with { FixesTraits = swap.FixesTraits & ~FoodTraits.Nickel };
    }

    /// <summary>The nuts of "nussfreie Schokolade" and "Nusskuchen ohne Nüsse": named, but not in the line.</summary>
    private static bool IsLeftOut(TraitEntry entry, TraitMatch line)
    {
        var named = entry.Contains & (FoodTraits.TreeNuts | FoodTraits.Peanut | FoodTraits.Soy);
        return named != FoodTraits.None && (named & line.Contains) == FoodTraits.None;
    }

    /// <summary>Whether two words can name one food: its raw material, a form of it, that the grain is whole, or the can that goes with the food.</summary>
    private static bool IsSameFood(TraitEntry other, TraitEntry source) =>
        other.Key.StartsWith(source.Key, StringComparison.Ordinal)
        || source.Key.StartsWith(other.Key, StringComparison.Ordinal)
        || (other.Contains & source.Contains).HasFlag(FoodTraits.Buckwheat)
        || other.Key is "dose" or "dosen" or "konserve"
        || (other.Key is "soja" or "sojabohne" && source.Contains.HasFlag(FoodTraits.Soy))
        || (other.Key == "vollkorn" && IsNickelGrain(source))
        || (source.Key == "vollkorn" && IsNickelGrain(other));

    private static bool IsNickelGrain(TraitEntry entry) =>
        entry.Contains.HasFlag(FoodTraits.Buckwheat)
        || entry.Key.StartsWith("hafer", StringComparison.Ordinal)
        || entry.Key.StartsWith("hirse", StringComparison.Ordinal);

    /// <summary>"70 % Kakao", "Kakaoanteil", but not "20 % Kakaopulver".</summary>
    [GeneratedRegex(@"\d+\s*(?:%|prozent)[\s(]*kakao(?:masse|anteil|gehalt)?\b|\bkakao-?(?:anteil|gehalt)\w*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CocoaContentRegex();

    /// <summary>
    /// What stands between two foods. A comma does not when it is inside brackets ("Sojasauce (Wasser,
    /// Sojabohnen)") or a description follows ("Soba, aus Buchweizen", "Buchweizenmehl, Vollkorn").
    /// </summary>
    [GeneratedRegex(@"\b(?:mit|und|sowie|samt|plus|oder|in|auf)\b|[+&/]|\s[-\u2013]\s|[,;](?![^()]*\))(?!\s*(?:aus\b|vollkorn\s*(?:$|[,;])))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PartSeparatorRegex();
}
