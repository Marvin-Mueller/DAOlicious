using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// The meat species a recipe title ("Hähnchen-Curry", "Rindsgulasch") or, failing that, the
/// portal's own categories ("Geflügel") name, so a generic cut or mince in its lines ("Brustfilet", "Hackfleisch") is settled at ingest instead of staying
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
        var kinds = KindsNamedIn(title);
        return kinds?.Count == 1 ? kinds[0] : null;
    }

    /// <summary>
    /// The species of the recipe: the title's (<see cref="SpeciesOfTitle"/>), or, when the title
    /// names no meat species at all, the one species the portal's own categories and keywords
    /// name as a whole ("Geflügel", "Schwein"; compounds such as "Geflügelfond" count for
    /// nothing, see <see cref="SpeciesOfCategory"/>). Null when neither names exactly one, when the title names
    /// several, or when any of them is meat-free ("Vegetarisch").
    /// </summary>
    public FoodTraits? SpeciesOfRecipe(string title, IEnumerable<string>? categories)
    {
        ArgumentNullException.ThrowIfNull(title);
        var inTitle = KindsNamedIn(title);
        if (inTitle is null || inTitle.Count > 0)
        {
            return inTitle?.Count == 1 ? inTitle[0] : null;
        }

        var inCategories = new HashSet<FoodTraits>();
        foreach (var category in categories ?? [])
        {
            if (KindsNamedIn(category ?? string.Empty) is null)
            {
                return null;
            }

            if (SpeciesOfCategory(category ?? string.Empty) is { } kinds)
            {
                _ = inCategories.Add(kinds);
            }
        }

        return inCategories.Count == 1 ? inCategories.Single() : null;
    }

    /// <summary>
    /// The kinds of meat of a category that as a whole is a species name ("Geflügel",
    /// "Rindfleisch", "Schwein"). Null for anything else: categories and keywords are free
    /// text, and a compound ("Geflügelfond", "Rinderbrühe", "Geflügelwurst",
    /// "Schweinefleischfrei") says nothing about the dish's meat.
    /// </summary>
    private FoodTraits? SpeciesOfCategory(string category)
    {
        var stem = Fold(category).Trim();
        if (stem.EndsWith("fleisch", StringComparison.Ordinal) && stem.Length > "fleisch".Length)
        {
            stem = stem[..^"fleisch".Length].TrimEnd();
        }

        if (stem.Length == 0 || stem.Contains(' ', StringComparison.Ordinal))
        {
            return null;
        }

        var matches = FindLongestMatches(stem);
        if (matches is not [var (entry, end)] || end != stem.Length || entry.Key.Length != stem.Length)
        {
            return null;
        }

        var isSpecies = entry.Contains.HasFlag(FoodTraits.Meat)
            && NamesSpecies(entry)
            && (entry.MayContain & MeatKinds.All) == FoodTraits.None
            && !entry.Cut;

        // A root species word only: "Geflügelschinken" or "Rinderfilet" carry a shorter
        // species key at their start and are products or cuts, not the species.
        var isRoot = !Entries.Any(e => e != entry
            && e.Key.Length < entry.Key.Length
            && entry.Key.StartsWith(e.Key, StringComparison.Ordinal)
            && e.Contains.HasFlag(FoodTraits.Meat)
            && NamesSpecies(e));
        return isSpecies && isRoot ? entry.Contains & MeatKinds.All : null;
    }

    /// <summary>
    /// True when the entry says which animal the dish is. Pork does, unless it is only the ham or
    /// casing of something else (<see cref="TraitEntry.Sausage"/>): saltimbocca is veal.
    /// </summary>
    private static bool NamesSpecies(TraitEntry entry) =>
        entry.Species || (entry.Contains.HasFlag(FoodTraits.Pork) && !entry.Sausage);

    /// <summary>
    /// The distinct kinds of meat (<see cref="MeatKinds.All"/>) of the species a text names;
    /// empty when it names none, null when it is meat-free ("Vegetarisches …").
    /// </summary>
    private List<FoodTraits>? KindsNamedIn(string text)
    {
        var folded = Fold(text);
        return _qualifiers.Any(q => q.Removes.HasFlag(FoodTraits.Meat) && Occurrences(folded, q.Key, q.Mode).Any())
            ? null
            : [.. FindInText(text)
                .Select(f => f.Entry)
                .Where(e => e.Contains.HasFlag(FoodTraits.Meat) && NamesSpecies(e))
                .Select(e => e.Contains & MeatKinds.All)
                .Distinct()];
    }

    /// <summary>
    /// True when the line is meat that names no species and leaves its kind open, and every
    /// meat word in it is a bare cut or an entry marked <c>byTitle</c> ("Brustfilet",
    /// "Hackfleisch"). Sausages, dishes with ham in them, gelatine and mixed mince stay as they are: their species is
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
        return meat.Count > 0 && meat.All(e => (e.Cut || e.ByTitle) && !e.Sausage);
    }

    /// <summary>
    /// What one match may contain. A nut word that names no kind right after a named nut
    /// ("Cashew-Nüsse", "Macadamia Nüsse", "Haselnuss-Krokant") is that nut, not any nut:
    /// it does not add the other kinds as "depends on the product".
    /// </summary>
    private static FoodTraits MayOf((TraitEntry Entry, int End) match, List<(TraitEntry Entry, int End)> all, string text)
    {
        var may = match.Entry.MayContain;
        var namesNoKind = match.Entry.Contains.HasFlag(FoodTraits.TreeNuts) && (match.Entry.Contains & TreeNutKinds.All) == FoodTraits.None;
        if (!namesNoKind)
        {
            return may;
        }

        var start = match.End - match.Entry.Key.Length;
        var afterNamedNut = all.Any(other =>
            (other.Entry.Contains & TreeNutKinds.All) != FoodTraits.None
            && (other.End == start || (other.End == start - 1 && text[other.End] == ' ')));
        return afterNamedNut ? may & ~TreeNutKinds.All : may;
    }
}
