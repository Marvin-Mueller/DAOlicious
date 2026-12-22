using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// What a plant substitute may be made of ("plantSubstitutes" in traits.json).
/// </summary>
/// <param name="Replaces">The animal traits of the entry that the qualifier takes away.</param>
/// <param name="MayContain">What the substitute may hold instead.</param>
/// <param name="Keys">Only these entries, also when they only may hold the replaced trait; null = any that surely holds it.</param>
/// <param name="NotKeys">Entries whose substitute is no such product.</param>
/// <param name="Binders">The part of <paramref name="MayContain"/> a named plant leaves open: a soy sausage may be bound with egg.</param>
/// <param name="Flavoured">true = a plant in front of the food is its flavour ("Mandel-Eis"), only "aus" or "-basis" names the base.</param>
public sealed record PlantSubstitute(
    FoodTraits Replaces, FoodTraits MayContain, IReadOnlyList<string>? Keys, IReadOnlyList<string> NotKeys,
    FoodTraits Binders, bool Flavoured);

/// <summary>
/// "Veganer Rahm" holds no milk, but it is made of soy, oats, almonds or something else, and the
/// name does not say which. Without this a qualifier that only removes traits would turn the line
/// Green for someone who avoids soy, gluten or nuts.
/// </summary>
public sealed partial class TraitMatcher
{
    /// <summary>
    /// What the line may hold because a qualifier replaced the animal food of this match. Each
    /// replaced trait takes the first rule that fits: a St. Galler Bratwurst holds meat and milk, and
    /// "vegetarisch" replaces only the meat. A curated plant product on the line ("Pflanzenkäse")
    /// already says what stands in for the milk.
    /// </summary>
    private FoodTraits PlantSubstituteMayOf(
        TraitEntry entry, List<(TraitEntry Entry, int End)> found, string text, List<int> segments, FoodTraits removed)
    {
        // In "Soja-Schnitzel" the soy already took the meat off the cut; it is a meat substitute all the same.
        var replaced = entry.Cut ? entry with { Contains = entry.Contains | FoodTraits.Meat } : entry;
        var open = removed & (replaced.Contains | replaced.MayContain);
        if (found.Any(f => f.Entry.States && f.Entry.Key.StartsWith("pflanzen", StringComparison.Ordinal)))
        {
            open &= ~FoodTraits.Milk;
        }

        var may = FoodTraits.None;
        foreach (var rule in _plantSubstitutes.Where(r => Fits(r, replaced)))
        {
            if ((rule.Replaces & open) == FoodTraits.None)
            {
                continue;
            }

            open &= ~rule.Replaces;
            may |= found.Any(f => f.Entry == entry && NamesPlant(text, f, segments, rule)) ? rule.Binders : rule.MayContain;
        }

        return may;
    }

    private static bool Fits(PlantSubstitute rule, TraitEntry entry) =>
        rule.Keys is { } keys
            ? keys.Contains(entry.Key, StringComparer.Ordinal)
            : (rule.Replaces & entry.Contains) != FoodTraits.None && !rule.NotKeys.Contains(entry.Key, StringComparer.Ordinal);

    /// <summary>
    /// True when the line names the plant the substitute is made of: right before the food
    /// ("Soja-Joghurt", "Cashew Mozzarella") or as its base ("auf Haferbasis", "aus Soja"). Only within
    /// the food's own part of the line: in "Mandeln, Joghurt" and "Joghurt mit Mandeln" the almonds
    /// are an ingredient of their own. In front of a bake or batter the plant is the flour
    /// ("Dinkel-Pfannkuchen") and says nothing about the milk.
    /// </summary>
    private static bool NamesPlant(string text, (TraitEntry Entry, int End) match, List<int> segments, PlantSubstitute rule)
    {
        var start = match.End - match.Entry.Key.Length;
        var from = segments.Where(s => s <= start).DefaultIfEmpty(0).Max();
        var to = Math.Min(segments.Where(s => s > start).DefaultIfEmpty(text.Length).Min(), text.Length);
        return (!rule.Flavoured && !match.Entry.Contains.HasFlag(FoodTraits.Gluten) && PlantBeforeRegex().IsMatch(text[from..start]))
            || PlantBaseRegex().IsMatch(text[from..to]);
    }

    /// <summary>Plants in front of the food; hazelnut and coconut are left out, they are usually its flavour.</summary>
    private const string PlantInFront =
        "(?:soja|tofu|seitan|hafer|dinkel|reis|mandel|cashew|erbsen|kichererbsen|lupinen|hanf|sonnenblumen|jackfruit)";

    private const string Plant =
        "(?:soja|tofu|seitan|hafer|dinkel|reis|mandel|cashew|haselnuss|kokos|erbsen|kichererbsen|lupinen|hanf|sonnenblumen|jackfruit)";

    [GeneratedRegex($"(?:^| ){PlantInFront}(?:n|nuss|kern|protein)? ?$", RegexOptions.CultureInvariant)]
    private static partial Regex PlantBeforeRegex();

    [GeneratedRegex($"(?:^| )(?:aus {Plant}|auf (?:der )?basis von {Plant}|{Plant}(?:n|nuss|kern|protein)? ?basis)", RegexOptions.CultureInvariant)]
    private static partial Regex PlantBaseRegex();
}
