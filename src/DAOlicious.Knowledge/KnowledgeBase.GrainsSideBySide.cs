using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Lines with two foods that hold gluten next to each other ("Nudeln mit Paniermehl", "Brötchen und Bier").</summary>
public sealed partial class KnowledgeBase
{
    /// <param name="Name">The food as the line spells it.</param>
    /// <param name="Added">true = it stands behind "mit" or "gefüllt", not behind "und".</param>
    private sealed record FoodAtPlace(string Name, bool Added);

    /// <summary>
    /// A gluten-free swap changes one food of the line. Another one that surely holds gluten keeps its own,
    /// so the swap must not claim to settle it: gluten-free crumbs leave the pasta of "Nudeln mit
    /// Paniermehl". Null when nothing is left that the swap settles.
    /// </summary>
    private Substitution? WithGrainOfTheFoodsBeside(Substitution swap, TraitEntry source, TraitMatch line, IReadOnlyList<FoodAtPlace> foods)
    {
        if (foods.Count < 2 || swap.Fixes is not { } fixes || !fixes.Traits.HasFlag(FoodTraits.Gluten))
        {
            return swap;
        }

        var matches = foods.Select(f => traits.Match(f.Name)).ToList();
        var own = matches.FindIndex(m => m.HeadEntries.Any(e => e.Key == source.Key));
        if (own < 0)
        {
            return swap;
        }

        var rest = FoodTraits.None;
        for (var i = 0; i < foods.Count; i++)
        {
            // "Mehl und Weizenmehl" is one swap: the second food takes the same.
            if (i == own || !matches[i].Contains.HasFlag(FoodTraits.Gluten)
                || matches[i].HeadEntries.Any(e => e.Alternatives.Any(a => a.ToDisplay == swap.ToDisplay)))
            {
                continue;
            }

            // The line knows what a word stands for ("Mehl für Kuchen und Spätzle"), the bare food does not.
            var keys = matches[i].Entries.Select(e => e.Key).ToHashSet(StringComparer.Ordinal);
            rest = line.EntriesInLine
                .Where(e => keys.Contains(e.Key) && e.Contains.HasFlag(FoodTraits.Gluten) && !BelongsTo(source, e, foods, own, i))
                .Aggregate(rest, (all, e) => all | e.Contains | e.MayContain);
        }

        var left = fixes with { Traits = fixes.Traits & ~(rest & GrainTraits) };
        return left.Histamine || left.Lactose || left.Traits != FoodTraits.None ? swap with { Fixes = left } : null;
    }

    /// <summary>Whether the word is no second food with gluten but says something of the one that is swapped.</summary>
    private static bool BelongsTo(TraitEntry source, TraitEntry word, IReadOnlyList<FoodAtPlace> foods, int own, int other)
    {
        if (word.Grain.HasFlag(GrainRole.Purpose))
        {
            return true;
        }

        var (first, last) = (Math.Min(own, other), Math.Max(own, other));
        var hasAdded = foods.Skip(first + 1).Take(last - first).Any(f => f.Added);
        return source switch
        {
            // What is added to a bake or a breading is told apart there (FixesOwnPart).
            { Coating: true } => hasAdded || (other < own && word.Grain.HasFlag(GrainRole.Breading)),
            { Bake: true } => hasAdded && own < other,
            { Grain: GrainRole.Flour } => hasAdded && word.Coating,
            _ => false,
        };
    }

    /// <summary>
    /// The parser leaves "(mit Paniermehl)" and ", gefüllt mit Couscous" out of the name, so a name that is one
    /// food is read again from the line. What stands there only as a choice or an example is no further food.
    /// </summary>
    private IReadOnlyList<FoodAtPlace> FoodsBeside(string canonicalName, string? rawText)
    {
        var foods = FoodsAtTheirPlace(canonicalName);
        return foods.Count < 2 && rawText is not null && SideBySide().IsMatch(rawText)
            ? FoodsAtTheirPlace(ChoiceOrExample().Replace(rawText, string.Empty))
            : foods;
    }

    [GeneratedRegex(@"(?<!\p{L})(?:oder|bzw|alternativ|statt|z\. ?B|zum Beispiel|etwa|wie)(?!\p{L})[^,;()]*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ChoiceOrExample();

    private IReadOnlyList<FoodAtPlace> FoodsAtTheirPlace(string name) =>
        IsKnownWhole(name)
            ? []
            : [.. (JoinedFoods.Parts(name) is { Count: > 0 } parts ? parts : [name])
                .SelectMany(p => SideBySide().Split(p).Select((food, i) => new FoodAtPlace(food.Trim(' ', ',', '(', ')'), i > 0)))
                .Where(f => f.Name.Length > 0)];
}
