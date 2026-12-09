using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// The meat species a recipe title names ("Hähnchen-Curry", "Rindsgulasch"), so a generic cut
/// or mince in its lines ("Brustfilet", "Hackfleisch") is settled at ingest instead of staying
/// "may be pork, may be mammal meat" (<see cref="MeatKinds.Settle"/>).
/// </summary>
public sealed partial class TraitMatcher
{
    /// <summary>
    /// The kinds of meat (<see cref="MeatKinds.All"/>) of the one species the title names:
    /// <see cref="FoodTraits.None"/> for poultry, <see cref="FoodTraits.MammalMeat"/> for beef,
    /// lamb or game, both kinds for pork. Null when the title names no species, several
    /// species ("Hähnchen im Speckmantel") or is meat-free ("Vegetarisches Geschnetzeltes").
    /// </summary>
    public FoodTraits? SpeciesOfTitle(string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        var text = Fold(title);
        if (_qualifiers.Any(q => q.Removes.HasFlag(FoodTraits.Meat) && Occurrences(text, q.Key, q.Mode).Any()))
        {
            return null;
        }

        var kinds = FindLongestMatches(text)
            .Select(f => f.Entry)
            .Where(e => e.Contains.HasFlag(FoodTraits.Meat) && (e.Species || e.Contains.HasFlag(FoodTraits.Pork)))
            .Select(e => e.Contains & MeatKinds.All)
            .Distinct()
            .ToList();
        return kinds.Count == 1 ? kinds[0] : null;
    }

    /// <summary>
    /// True when the line is meat that names no species and leaves its kind open, and every
    /// meat word in it is a bare cut or an entry marked <c>byTitle</c> ("Brustfilet",
    /// "Hackfleisch"). Sausages, gelatine and mixed mince stay as they are: their species is
    /// not the dish's.
    /// </summary>
    public bool SettlesByTitle(string canonicalName, string rawText)
    {
        var match = Match(canonicalName, rawText);
        if (!match.Contains.HasFlag(FoodTraits.Meat)
            || (match.Contains & MeatKinds.All) != FoodTraits.None
            || (match.MayContain & MeatKinds.All) == FoodTraits.None)
        {
            return false;
        }

        var meat = match.Entries.Where(e => e.Contains.HasFlag(FoodTraits.Meat)).ToList();
        return meat.Count > 0 && meat.All(e => e.Cut || e.ByTitle);
    }
}
