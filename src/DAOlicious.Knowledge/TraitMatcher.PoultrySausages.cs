using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Sausages that are beef or pork by their name, made of poultry instead ("Poulet-Cervelat").</summary>
public sealed partial class TraitMatcher
{
    /// <summary>
    /// A cervelat or merguez is mammal meat for sure, a poultry one only by its casing or fat [WURST],
    /// so its mammal meat then depends on the product. Every such sausage the line names must be of
    /// poultry: in "Cervelat oder Poulet-Cervelat" the first one stays what it is. The bare
    /// canonical name says less than the line it comes from, so it counts only without one.
    /// </summary>
    private static List<(TraitEntry Entry, int End)> WithPoultrySausages(
        List<(TraitEntry Entry, int End)> found, string text, string canonical, string raw)
    {
        var lineStart = Fold(raw).Length == 0 ? 0 : text.Length - Fold(raw).Length;
        var segments = SegmentStarts(text, [.. BetweenFoodsRegex().Split(canonical), .. BetweenFoodsRegex().Split(raw)]);
        var sausages = found.FindAll(f => IsMammalSausage(f.Entry));
        var inLine = sausages.FindAll(f => f.End > lineStart);
        return inLine.Count > 0 && inLine.TrueForAll(s => found.Exists(f => IsPoultryOf(f, s, text, segments)))
            ? found.ConvertAll(f => IsMammalSausage(f.Entry) ? (AsPoultry(f.Entry), f.End) : f)
            : found;
    }

    /// <summary>Not "Kalbswienerli": that name has its mammal in it, whatever poultry is next to it.</summary>
    private static bool IsMammalSausage(TraitEntry entry) =>
        entry.Sausage && entry.MeatForm && (entry.Contains & MeatKinds.All) == FoodTraits.MammalMeat;

    private static TraitEntry AsPoultry(TraitEntry entry) => entry with
    {
        Contains = entry.Contains & ~FoodTraits.MammalMeat,
        MayContain = entry.MayContain | FoodTraits.MammalMeat | FoodTraits.Pork,
    };

    private static bool IsPoultryOf(
        (TraitEntry Entry, int End) animal, (TraitEntry Entry, int End) sausage, string text, List<int> segments)
    {
        if (!animal.Entry.Species || (animal.Entry.Contains & (FoodTraits.Meat | MeatKinds.All)) != FoodTraits.Meat)
        {
            return false;
        }

        var animalStart = animal.End - animal.Entry.Key.Length;
        var sausageStart = sausage.End - sausage.Entry.Key.Length;
        return !segments.Exists(s => s > Math.Min(animalStart, sausageStart) && s <= Math.Max(animalStart, sausageStart))
            && (animal.End <= sausageStart
                ? InFrontOfSausageRegex().IsMatch(text[animal.End..sausageStart])
                : sausage.End <= animalStart && BehindSausageRegex().IsMatch(text[sausage.End..animalStart]));
    }

    /// <summary>"Cervelat<b>/</b>Poulet" and "Cervelat<b> - </b>Poulet" are two foods, "Poulet<b>-</b>Cervelat" is one.</summary>
    [GeneratedRegex(@"/|\s\p{Pd}|\p{Pd}\s", RegexOptions.CultureInvariant)]
    private static partial Regex BetweenFoodsRegex();

    /// <summary>"Hühn<b>er</b>cervelat", "Poulet<b>fleisch-</b>Cervelat".</summary>
    [GeneratedRegex(@"\A[a-z]{0,3}(?:fleisch)? ?\z", RegexOptions.CultureInvariant)]
    private static partial Regex InFrontOfSausageRegex();

    /// <summary>"Cervelat<b>s (</b>Poulet)", "Cervelat<b>wurst vom </b>Geflügel", "Cervelat<b> aus Schweizer </b>Poulet", never "Cervelat mit Poulet".</summary>
    [GeneratedRegex(@"\A(?: ?wurst| ?wuerste| ?wuerstchen)?[a-z]{0,2} (?:(?:vom|von|aus) (?:[a-z]+ )?)?\z", RegexOptions.CultureInvariant)]
    private static partial Regex BehindSausageRegex();
}
