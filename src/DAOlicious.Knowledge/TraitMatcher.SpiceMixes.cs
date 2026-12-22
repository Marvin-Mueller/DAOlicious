using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Spice mixes named after the dish or meat they season ("Gyrosgewürz", "Hähnchengewürz"):
/// the first part of the word says what the mix is for, not what is in it.
/// </summary>
public sealed partial class TraitMatcher
{
    private const string Spice = "gewuerz";

    /// <summary>
    /// What may follow <see cref="Spice"/> to the end of the word. An allowlist: "Hackfleischgewürzt"
    /// (seasoned mince) is meat.
    /// </summary>
    private static readonly string[] SpiceTails = ["", "e", "mischung", "mischungen", "salz", "zubereitung"];

    /// <summary>
    /// Word parts that say what is in a seasoning, not what it is for: broth seasonings
    /// ("Rinderbrühgewürz") hold meat extract or fat, bacon and ham ones may hold the meat itself.
    /// Gravy ones ("Bratensaftgewürz") may hold meat extract too.
    /// Lard and soup ("Schmalzgewürz", "Hühnersuppengewürz") can mean either, so the meat stays.
    /// </summary>
    private static readonly string[] MeatyContents =
        ["brueh", "bouillon", "fond", "extrakt", "supp", "speck", "bacon", "pancetta", "schinken", "schmalz", "fett", "talg",
         "bratensaft", "bratensauce", "bratensosse"];

    /// <summary>
    /// Takes meat, and only meat, from the first part of a spice mix: other traits stay, because a
    /// mix can carry them ("Frikadellengewürz" with breadcrumbs), so a doubt never turns green.
    /// Such mixes usually hold paprika [SPX], so nightshades depend on the product.
    /// </summary>
    private static (TraitEntry Entry, int End) WithoutMeatOfSpiceMix((TraitEntry Entry, int End) match, string text, string? joined)
    {
        const FoodTraits meat = FoodTraits.Meat | MeatKinds.All;
        var (entry, end) = match;
        return ((entry.Contains | entry.MayContain) & meat) != FoodTraits.None && NamesSpiceMix(text, joined, end)
            ? (entry with
            {
                Contains = entry.Contains & ~meat,
                MayContain = (entry.MayContain & ~meat) | FoodTraits.Nightshades,
                Alternatives = [],
                Species = false,
                Cut = false,
                ByTitle = false,
            }, end)
            : match;
    }

    /// <summary>
    /// True when the word a match ends in at <paramref name="end"/> is a spice mix: in one word
    /// ("Gyrosgewürz") or with a hyphen ("Gyros-Gewürz"). Folding turns the hyphen into a space, so
    /// <paramref name="joined"/>, the line folded with its hyphens dropped, tells it from a list
    /// ("Hackfleisch, Gewürze"), where the meat is real.
    /// </summary>
    private static bool NamesSpiceMix(string text, string? joined, int end)
    {
        var wordEnd = WordEnd(text, end);
        var word = text[(text.AsSpan(0, end).LastIndexOf(' ') + 1)..wordEnd];
        if (MeatyContents.Any(part => word.Contains(part, StringComparison.Ordinal)))
        {
            return false;
        }

        if (EndsAsSpiceMix(text[end..wordEnd]))
        {
            return true;
        }

        if (joined is null || wordEnd == text.Length)
        {
            return false;
        }

        var next = text[(wordEnd + 1)..WordEnd(text, wordEnd + 1)];
        return next.StartsWith(Spice, StringComparison.Ordinal)
            && EndsAsSpiceMix(next)
            && Occurrences(joined, word + next, TraitMatchMode.Suffix)
                .Concat(Occurrences(joined, word + next, TraitMatchMode.Word)).Any();
    }

    private static bool EndsAsSpiceMix(string rest)
    {
        var spice = rest.LastIndexOf(Spice, StringComparison.Ordinal);
        return spice >= 0 && SpiceTails.Contains(rest[(spice + Spice.Length)..], StringComparer.Ordinal);
    }

    private static int WordEnd(string text, int from)
    {
        var space = text.IndexOf(' ', from, StringComparison.Ordinal);
        return space < 0 ? text.Length : space;
    }
}
