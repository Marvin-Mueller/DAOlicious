using System.Text;
using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Finished bakes and dishes named as the purpose of a line, not as its ingredient (<see cref="TraitEntry.Bake"/>).</summary>
public sealed partial class TraitMatcher
{
    /// <summary>
    /// "Butter für den Kuchen" is butter, also where the parser kept the purpose in the name
    /// ("butter für einen kuchen"), and a "Kuchen-Glasur" is a glaze. Only the bake itself is
    /// dropped, not the filling it names, so nothing known before is lost.
    /// </summary>
    private static bool IsPurposeBake((TraitEntry Entry, int End) match, string text, string canonical, string raw)
    {
        if (!match.Entry.Bake)
        {
            return false;
        }

        // The text is the canonical name followed by the written line; each is read on its own.
        var start = match.End - match.Entry.Key.Length;
        var nameLength = Fold(canonical).Length;
        var (part, offset) = start < nameLength ? (canonical, 0) : (raw, nameLength == 0 ? 0 : nameLength + 1);
        return PurposeSpans(part).Any(span => span.Start <= start - offset && start - offset < span.End)
            || NamesTopping(match, text, Fold(JoinHyphens(part)));
    }

    /// <summary>
    /// Where the folded line says what the food is for: from "für" to the next comma, colon or
    /// bracket, whatever stands in between ("für den Teig und zwei vegane Kuchen"). For a mix or a
    /// dough the purpose says what the product is ("Backmischung für Schokokuchen"), so there it
    /// counts, and so it does when the line names nothing else ("Für die Gäste Kuchen").
    /// </summary>
    private static IEnumerable<(int Start, int End)> PurposeSpans(string line)
    {
        var named = new StringBuilder();
        var end = 0;
        foreach (Match purpose in PurposeRegex().Matches(line))
        {
            _ = named.Append(line, end, purpose.Index - end);
            end = purpose.Index + purpose.Length;
            var food = named.ToString();
            if ((Fold(food).Length > 0 || Fold(line[end..]).Length > 0) && !MixRegex().IsMatch(food))
            {
                yield return (Fold(line[..purpose.Index]).Length, Fold(line[..end]).Length);
            }
        }
    }

    /// <summary>What a hyphen makes of a bake ("Torten-<b>Guss</b>"): something put on it or used for it.</summary>
    private static readonly string[] Toppings = ["guss", "glasur", "deko", "ueberzug", "gewuerz", "aroma", "fett", "form"];

    private static bool NamesTopping((TraitEntry Entry, int End) match, string text, string joined)
    {
        var next = match.End + 1;
        return next < text.Length
            && text[match.End] == ' '
            && Toppings.Any(t => text.AsSpan(next).StartsWith(t, StringComparison.Ordinal)
                && joined.Contains(match.Entry.Key + t, StringComparison.Ordinal));
    }

    /// <summary>
    /// What a bake may hold beyond its entry. A gluten-free one may be made with gluten-free wheat
    /// starch, which a wheat allergy still reacts to. A "…schnecke" is a bun only when its first part
    /// is one of <see cref="BunParts"/>; any other may be a snail nobody listed.
    /// </summary>
    private static FoodTraits BakeMayOf((TraitEntry Entry, int End) match, string text, FoodTraits removed)
    {
        var (entry, end) = match;
        if (!entry.Bake)
        {
            return FoodTraits.None;
        }

        var starch = removed.HasFlag(FoodTraits.Gluten) ? entry.Contains & FoodTraits.Wheat : FoodTraits.None;
        var isSnailWord = entry.Mode == TraitMatchMode.Suffix && entry.Key.StartsWith("schnecke", StringComparison.Ordinal);
        return isSnailWord && !BunParts.Any(part => text.AsSpan(0, end - entry.Key.Length).EndsWith(part, StringComparison.Ordinal))
            ? starch | FoodTraits.Molluscs
            : starch;
    }

    private static readonly string[] BunParts =
    [
        "zimt", "kardamom", "vanille", "mohn", "nuss", "mandel", "marzipan", "pistazien", "kokos", "rosinen", "apfel",
        "kirsch", "beer", "zitronen", "schoko", "schokoladen", "schoggi", "nougat", "karamell", "zucker", "butter",
        "pudding", "quark", "topfen", "hefe", "teig", "plunder", "pizza", "kaese", "schinken", "speck", "spinat",
        "pesto", "tomaten", "zwiebel", "lauch", "kraeuter", "kuerbis",
    ];

    [GeneratedRegex(@"(?<!\p{L})f(?:ü|ue)rs?(?!\p{L})[^,():;]*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PurposeRegex();

    /// <summary>A baking mix or a dough. "Gewürz-Mischung" and "Nuss-Mischung" are none, a bare "Mischung" may be.</summary>
    [GeneratedRegex(@"(?:(?<![\p{L}-])|(?:back|fertig|teig|kuchen)-?)mischung(?:en)?(?!\p{L})|(?:back|fertig)-?mix(?!\p{L})|teig(?!\p{L})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MixRegex();
}
