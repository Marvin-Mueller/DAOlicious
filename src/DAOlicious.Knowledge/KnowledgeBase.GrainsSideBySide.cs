using System.Collections.Frozen;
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
        if (foods.Count == 0 || swap.Fixes is not { } fixes || !fixes.Traits.HasFlag(FoodTraits.Gluten))
        {
            return swap;
        }

        var matches = foods.Select(f => traits.Match(f.Name)).ToList();

        // -1: the food of the swap stood only in a choice, so the swap leaves every food that remains.
        var own = matches.FindIndex(m => m.HeadEntries.Any(e => e.Key == source.Key));
        var rest = FoodTraits.None;
        for (var i = 0; i < foods.Count; i++)
        {
            // "Mehl und Weizenmehl" is one swap: the second food takes the same.
            if (i == own || !matches[i].Contains.HasFlag(FoodTraits.Gluten)
                || matches[i].HeadEntries.Any(e => e.Alternatives.Any(a => a.ToDisplay == swap.ToDisplay))
                || IsGrainOfTheProduct(source, foods, matches, own, i))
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

    /// <summary>
    /// "Nudeln mit Hartweizengrieß", "Sojasauce (mit Weizen)": the grain the product is made of goes with
    /// it. Crumbs and finished foods stay foods of their own, and so does what comes on top ("mit Dinkelmehl
    /// bestäubt", "mit 50 g Weizenmehl") and plain "Mehl", which names no grain of the product.
    /// </summary>
    private static bool IsGrainOfTheProduct(
        TraitEntry source, IReadOnlyList<FoodAtPlace> foods, List<TraitMatch> matches, int own, int other)
    {
        var family = source.AlternativesOf ?? source.Key;
        return own >= 0 && own < other && !source.Bake && source.Grain is GrainRole.None or GrainRole.Flour && !CookedGrains.Contains(family)
            && foods.Skip(own + 1).Take(other - own).Any(f => f.Added)
            && Enumerable.Range(own + 1, other - own).All(i => DoughIngredient().IsMatch(foods[i].Name) || IsGrain(i));

        bool IsGrain(int i)
        {
            var grains = matches[i].Entries.Where(e => e.Contains.HasFlag(FoodTraits.Gluten)).ToList();
            var isBaked = source.Grain == GrainRole.None && !Pasta.Contains(family);
            return grains.Count > 0 && !ComesOnTop().IsMatch(foods[i].Name)
                && (isBaked || !Kernels().IsMatch(foods[i].Name))
                && grains.TrueForAll(e =>
                    e.Grain == GrainRole.Cereal
                    // Another flour, semolina or whole grain next to flour is a food of its own ("Mehl mit Grünkern").
                    || (source.Grain == GrainRole.None
                        && (e.Key == "griess" || (e.Grain == GrainRole.Flour && !IsCrumbs(e)) || (e.Grain == GrainRole.Whole && isBaked))));
        }
    }

    /// <summary>Grain that is cooked as it is; another grain next to it is no part of it.</summary>
    private static readonly FrozenSet<string> CookedGrains = FrozenSet.Create(StringComparer.Ordinal, "couscous", "bulgur", "griess");

    /// <summary>Flakes and kernels are baked into a bread, but stand next to pasta and flour.</summary>
    [GeneratedRegex("flocken|körn", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Kernels();

    /// <summary>Nobody makes pasta of a grain that is mostly cooked whole, so "Nudeln mit Grünkern" are two foods.</summary>
    private static readonly FrozenSet<string> Pasta =
        FrozenSet.Create(StringComparer.Ordinal, "nudel", "sobanudel", "teigwaren", "pasta", "spaghetti", "penne");

    private static bool IsCrumbs(TraitEntry entry) =>
        entry.Grain == GrainRole.Flour && (entry.AlternativesOf == "paniermehl" || CrumbWord().IsMatch(entry.Key));

    [GeneratedRegex("paniermehl|weckmehl|panko|broe?sel|broe?smeli|brosmen", RegexOptions.CultureInvariant)]
    private static partial Regex CrumbWord();

    [GeneratedRegex(@"^(?:ei(?:ern)?|eigelb|salz|wasser|hefe|milch|malz|sauerteig|(?:oliven)?öl)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DoughIngredient();

    [GeneratedRegex(@"(?<!\p{L})(?:mehl(?!\p{L})|bestäub|bestreu|bemehl|gemischt|vermisch|vermeng|gewendet|gewälzt|gebunden)|\d\s*(?:g|kg|ml|dl|el|tl|tassen?|prisen?)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ComesOnTop();

    /// <summary>Whether the word is no second food with gluten but says something of the one that is swapped.</summary>
    private static bool BelongsTo(TraitEntry source, TraitEntry word, IReadOnlyList<FoodAtPlace> foods, int own, int other)
    {
        if (word.Grain.HasFlag(GrainRole.Purpose))
        {
            return true;
        }

        if (own < 0)
        {
            return false;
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
    /// food is read again from the line. What stands there only as a choice, an example, a tool or as what the
    /// food is made into is no further food. None for a line with one food.
    /// </summary>
    private IReadOnlyList<FoodAtPlace> FoodsBeside(string canonicalName, string? rawText)
    {
        var foods = FoodsAtTheirPlace(canonicalName);
        if (foods.Count >= 2 || rawText is null)
        {
            return foods.Count >= 2 ? foods : [];
        }

        var line = JoinedAside().Replace(rawText, " und ");
        if (line.Length == rawText.Length && !SideBySide().IsMatch(line))
        {
            return [];
        }

        // One food is enough when a choice was cut: "Nudeln (nicht mit Paniermehl)" needs no other crumbs.
        var rest = NoFurtherFood().Replace(line, string.Empty);
        foods = FoodsAtTheirPlace(rest);
        return foods.Count >= 2 || rest.Length < line.Length ? foods : [];
    }

    /// <summary>"Nudeln (und Paniermehl)"</summary>
    [GeneratedRegex(@"\s*[,(]\s*(?:und|&)\s+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JoinedAside();

    // "etwa" and "wie" open an example only in front of a noun ("wie Spaghetti"), not in "etwa 50 g" or "wie gewohnt".
    // Examples may be a list, so they go on behind a comma until "mit" or "und" adds a food.
    [GeneratedRegex("""
        (?<!\p{L})(?:
            (?:oder|bzw|alternativ|wahlweise|statt|nicht\s+mit)(?!\p{L})[^,;()]*
          | (?:z\.\s?B|zum\sBeispiel|beispielsweise|(?:wie|etwa)(?=\s+(?-i:\p{Lu})))(?!\p{L})(?:(?!,\s*(?:mit|und|gefüllt|belegt)\s)[^;()])*
          | (?:mit|auf|in)\s+(?:(?:der|dem|den|einem|einer)\s+|Hilfe\s+)?(?:(?!mit\s|und\s)\p{L}+\s+){0,2}?
            \p{L}*(?:messer|holz|hölzer|maschine|schneider|schere|säge|form|blech|ausstecher|reibe|mühle|pinsel|hobel|brett|sieb|presse|gabel|eisen|toaster|backautomat)n?(?!\p{L})
          | \p{L}*toaste(?:t\p{L}*|n)(?!\p{L})
          | zu[mr]?\s+(?:(?!mit\s|und\s)\p{L}+e[mnr]\s+){0,2}(?!(?:mit|und)\s)\p{L}+
        )
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex NoFurtherFood();

    private IReadOnlyList<FoodAtPlace> FoodsAtTheirPlace(string name) =>
        IsKnownWhole(name)
            ? []
            : [.. (JoinedFoods.Parts(name) is { Count: > 0 } parts ? parts : [name])
                .SelectMany(p => SideBySide().Split(p).Select((food, i) => new FoodAtPlace(food.Trim(' ', ',', '(', ')'), i > 0)))
                .Where(f => f.Name.Length > 0)];
}
