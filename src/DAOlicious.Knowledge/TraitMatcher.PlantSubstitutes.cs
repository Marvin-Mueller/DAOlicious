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
public sealed record PlantSubstitute(
    FoodTraits Replaces, FoodTraits MayContain, IReadOnlyList<string>? Keys, IReadOnlyList<string> NotKeys);

/// <summary>
/// "Veganer Rahm" holds no milk, but it is made of soy, oats, almonds or something else, and the
/// name does not say which. Without this a qualifier that only removes traits would turn the line
/// Green for someone who avoids soy, gluten or nuts.
/// </summary>
public sealed partial class TraitMatcher
{
    /// <summary>
    /// What the line may hold because a qualifier replaced the animal food of this match. A curated plant
    /// product on the line ("Pflanzenkäse") and a named plant already say what is in it.
    /// </summary>
    private FoodTraits PlantSubstituteMayOf(
        TraitEntry entry, List<(TraitEntry Entry, int End)> found, string text, List<int> segments, FoodTraits removed, FoodTraits along)
    {
        var rule = _plantSubstitutes.FirstOrDefault(r => Fits(r, entry));
        if (rule is null
            || (rule.Replaces & removed & (entry.Contains | entry.MayContain)) == FoodTraits.None
            || found.Any(f => f.Entry.States && f.Entry.Key.StartsWith("pflanzen", StringComparison.Ordinal))
            || found.Any(f => f.Entry == entry && NamesPlant(text, f.End - entry.Key.Length, segments)))
        {
            return FoodTraits.None;
        }

        // A gluten-free substitute is not made of spelt or wheat protein either.
        return (rule.MayContain & removed) != FoodTraits.None ? rule.MayContain & ~along : rule.MayContain;
    }

    private static bool Fits(PlantSubstitute rule, TraitEntry entry) =>
        rule.Keys is { } keys
            ? keys.Contains(entry.Key, StringComparer.Ordinal)
            : (rule.Replaces & entry.Contains) != FoodTraits.None && !rule.NotKeys.Contains(entry.Key, StringComparer.Ordinal);

    /// <summary>
    /// True when the line names the plant the substitute is made of: right before the food
    /// ("Soja-Joghurt", "Cashew Mozzarella") or as its base ("auf Haferbasis", "aus Soja"). Only within
    /// the food's own part of the line: in "Mandeln, Joghurt" and "Joghurt mit Mandeln" the almonds
    /// are an ingredient of their own.
    /// </summary>
    private static bool NamesPlant(string text, int start, List<int> segments)
    {
        var from = segments.Where(s => s <= start).DefaultIfEmpty(0).Max();
        var to = Math.Min(segments.Where(s => s > start).DefaultIfEmpty(text.Length).Min(), text.Length);
        return PlantBeforeRegex().IsMatch(text[from..start]) || PlantBaseRegex().IsMatch(text[from..to]);
    }

    private const string Plant =
        "(?:soja|tofu|seitan|hafer|dinkel|reis|mandel|cashew|haselnuss|kokos|erbsen|kichererbsen|lupinen|hanf|sonnenblumen|jackfruit)";

    [GeneratedRegex($"(?:^| ){Plant}(?:n|nuss|kern|protein)? ?$", RegexOptions.CultureInvariant)]
    private static partial Regex PlantBeforeRegex();

    [GeneratedRegex($"(?:^| )(?:aus {Plant}|auf (?:der )?basis von {Plant}|{Plant}(?:n|nuss|kern|protein)? ?basis)", RegexOptions.CultureInvariant)]
    private static partial Regex PlantBaseRegex();
}
