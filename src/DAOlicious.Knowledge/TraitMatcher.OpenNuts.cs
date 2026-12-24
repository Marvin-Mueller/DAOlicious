using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>What nuts that name no kind ("Nüsse", "Nussmischung") leave open.</summary>
public sealed partial class TraitMatcher
{
    /// <summary>Only cashew and pistachio bring these, so they stay open just as long as one of the two does.</summary>
    private const FoodTraits CashewFodmaps = FoodTraits.Fructans | FoodTraits.Gos;

    /// <summary>
    /// What one match may contain. A nut word that names no kind right after a named nut
    /// ("Cashew-Nüsse", "Macadamia Nüsse", "Haselnuss-Krokant") is that nut, not any nut:
    /// it does not add the other kinds as "depends on the product". Fructans and GOS of open nuts
    /// are left to <see cref="WithOpenNutFodmaps"/>, which knows the nuts the whole line rules out.
    /// </summary>
    private static FoodTraits MayOf((TraitEntry Entry, int End) match, List<(TraitEntry Entry, int End)> all, string text)
    {
        var may = match.Entry.MayContain;
        return !NamesNoNut(match.Entry)
            ? may
            : may & ~CashewFodmaps & ~(IsAfterNamedNut(match, all, text) ? TreeNutKinds.All : FoodTraits.None);
    }

    /// <summary>
    /// "Nüsse ohne Cashewkerne" may still be pistachios, "Nüsse ohne Cashewkerne und Pistazien" are neither, and
    /// "Nussmischung ohne Zwiebeln" says nothing about its nuts. "Nuss-Nougat" and "Nusskrokant" are nougat and
    /// croquant, whose own entry decides.
    /// </summary>
    private static (FoodTraits Contains, FoodTraits May) WithOpenNutFodmaps(
        (FoodTraits Contains, FoodTraits May) line, List<(TraitEntry Entry, int End)> counted, string text)
    {
        if ((line.May & (FoodTraits.Cashew | FoodTraits.Pistachio)) == FoodTraits.None)
        {
            return line;
        }

        var open = counted.Where(f => NamesNoNut(f.Entry) && !IsAfterNamedNut(f, counted, text) && !NamesASweetWithoutFodmaps(f, counted, text))
            .Aggregate(FoodTraits.None, (all, f) => all | (f.Entry.MayContain & CashewFodmaps));
        return (line.Contains, line.May | (open & ~line.Contains));
    }

    internal static bool NamesNoNut(TraitEntry entry) =>
        entry.Contains.HasFlag(FoodTraits.TreeNuts) && (entry.Contains & TreeNutKinds.All) == FoodTraits.None;

    private static bool NamesASweetWithoutFodmaps((TraitEntry Entry, int End) match, List<(TraitEntry Entry, int End)> all, string text)
    {
        var next = match.End < text.Length && text[match.End] == ' ' ? match.End + 1 : match.End;
        return all.Any(other => other.End - other.Entry.Key.Length == next
            && NamesNoNut(other.Entry) && (other.Entry.MayContain & CashewFodmaps) == FoodTraits.None);
    }

    private static bool IsAfterNamedNut((TraitEntry Entry, int End) match, List<(TraitEntry Entry, int End)> all, string text)
    {
        var start = match.End - match.Entry.Key.Length;
        return all.Any(other =>
            (other.Entry.Contains & TreeNutKinds.All) != FoodTraits.None
            && (other.End == start || (other.End == start - 1 && text[other.End] == ' ')));
    }
}
