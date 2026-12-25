using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Histamine of powders, pastes and cubes without an entry of their own.</summary>
public sealed partial class KnowledgeBase
{
    private HistamineProfile? HistamineOfPowderOrHead(string canonicalName, FoodTraits contains) =>
        sighi.FoodOfPowder(canonicalName) is { } food
            ? HistamineOfName(food, contains)
            : sighi.HistamineOfCompoundHead(canonicalName) ?? sighi.HistamineOfCommonName(canonicalName);

    /// <summary>
    /// The lookup rates a "Tomaten-Paprika-Paste" by its last food, and the tomato in front may be the stricter one:
    /// the worst of all foods in the name counts. When nobody rated the last food, only the worst class of the others
    /// stands, because a milder one would look like the rating of the whole paste.
    /// </summary>
    private HistamineProfile? WithOtherFoodsOfPowder(string name, HistamineProfile? byLastFood)
    {
        var foods = FoodsOfPowder(name);
        if (foods.Last is null || (foods.Front.Count == 0 && foods.Last.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            // A powder that is its own last food would be looked up forever.
            return byLastFood;
        }

        var front = foods.Front.Select(f => LookupOne(f, f).Histamine).ToList();

        // Not always what the lookup rated: it goes by the fish of "Lachs-Speck-Paste", and "Ei" is too short for it. Its
        // rating closes the question about the paste only when nobody has to ask about the food in front.
        var last = LookupOne(foods.Last, foods.Last).Histamine;
        byLastFood ??= front.Count == 0 || front.Contains(null) ? null : last;
        var others = front.Append(last).OfType<HistamineProfile>().ToList();
        return others.Count == 0 || (byLastFood is null && others.TrueForAll(h => h.Class != ToleranceClass.Avoid))
            ? byLastFood
            : Worst(byLastFood is null ? others : [.. others, byLastFood]);
    }

    /// <summary>
    /// True when the warning of a powder comes from the foods in front and nobody rated the last one: without the walnuts,
    /// the "blubber" of "Walnuss-Blubber-Paste" is still unknown. The powder may stand anywhere in the name
    /// ("Speck-Käse-Würfel gekocht mit Reis"). Salt has no rating either, but nobody has to ask about it.
    /// </summary>
    private bool HasUnratedLastFoodOfPowder(string name) =>
        !IsKnownWhole(name) && PlaceWord().Split(TraitMatcher.WithoutExclusions(name))
            .SelectMany(place => SighiProfileRepository.PowderEnds(place).Select(end => place[..end]))
            .Any(powder => FoodsOfPowder(powder) is { Front.Count: > 0, Last: { } last } && IsUnrated(new(last, last)));

    /// <summary>
    /// The foods of a line for its swaps, with each powder as the foods it is made of: without the walnuts, the tomato of
    /// "Walnuss-Tomaten-Paste" is still in it.
    /// </summary>
    private List<LineFood> SplitPowders(List<LineFood> foods) =>
        [.. foods.SelectMany(food =>
        {
            var name = TraitMatcher.WithoutExclusions(food.Name);
            var end = SighiProfileRepository.PowderEnds(name) is [.., var last] ? last : 0;
            return FoodsOfPowder(name[..end]) is { Front.Count: > 0, Last: { } lastFood } powder
                ? powder.Front.Append(lastFood).Append(name[end..].Trim()).Where(f => f.Length > 0).Select(f => new LineFood(f, f))
                : [food];
        })];

    /// <summary>
    /// The foods of a powder. The bacon of "Vegane Speck-Zwiebel-Würfel" is another food nobody rated: in front it does not
    /// count, at the end it keeps the "vegan". None when the powder is only what a nut is bought for ("Pistazien für
    /// Tomaten-Paprika-Paste").
    /// </summary>
    private PowderFoods FoodsOfPowder(string name)
    {
        if (NutForms.NutBeforePurpose(name) is not null)
        {
            return new([], null);
        }

        var plant = PlantWord().Match(name);
        var foods = sighi.FoodsOfPowder(PlantWord().Replace(name, string.Empty), IsOwnFood);
        if (!plant.Success || foods.Last is null)
        {
            return foods;
        }

        if (foods.Front.Count == 0)
        {
            return new([], null);
        }

        var replaced = DietRules.Excludes(plant.Groups["egg"].Success ? Diet.Vegetarian : Diet.Vegan) & ~FoodTraits.AnimalRennet;
        return foods with
        {
            Front = [.. foods.Front.Where(f => !IsReplaced(f))],
            Last = IsReplaced(foods.Last) ? $"{plant.Value.Trim()} {foods.Last}" : foods.Last,
        };

        bool IsReplaced(string food)
        {
            return (traits.Match(food).Contains & replaced) != FoodTraits.None;
        }
    }

    /// <summary>
    /// The other lists have an entry for the whole word: "Wein-Trauben" are grapes, no wine. An entry for its first food
    /// alone is none, else "Senf-Ei" would be a plural of "Senf". A shape of a nut ("Pistazien-Kern") is the nut,
    /// and the sauce of a fish ("Fisch-Soße") goes by the fish.
    /// </summary>
    private bool IsOwnFood(string first, string joined)
    {
        var folded = TraitMatcher.Fold(joined);
        return !IsVarietyInOneWordOnly(folded) && (allergenFree.HasEntry(joined)
            || NutForms.RatedName(joined)?.Length <= first.Length
            || (SauceWord().Match(joined, first.Length) is { Success: true } sauce && sauce.Index == first.Length && IsFish(first))
            || traits.Match(joined).Entries.Any(e => e.Key.Length > TraitMatcher.Fold(first).Length
                && folded.StartsWith(e.Key, StringComparison.Ordinal) && folded[e.Key.Length..] is "" or "e" or "n" or "en" or "s" or "se" or "er"));
    }

    /// <summary>"Tomatenpaprika" is a pepper and "Tomatenbasilikum" a basil, but "Tomaten-Paprika-Paste" is made of both.</summary>
    private static bool IsVarietyInOneWordOnly(string folded) => folded is "tomatenpaprika" or "tomatenbasilikum";

    [GeneratedRegex(@"(?<!\p{L})(?:vegan|pflanzlich|(?<egg>vegetarisch))(?:e[mnrs]?)?(?:[\s-]+|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PlantWord();

    [GeneratedRegex(@"[\s,(]+(?:mit|ohne|und|oder|aus|in|im|auf|von|vom|" + AddingWords.OptionalMark + @")(?=[\s,)]|$)|[,()]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PlaceWord();
}
