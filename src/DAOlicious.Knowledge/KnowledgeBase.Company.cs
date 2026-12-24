using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// "Tomaten mit Basilikum" holds both foods, but the histamine lists go by the last word of a name.
/// The line carries the strictest of them, like a line joined by "und" (<see cref="JoinedFoods"/>).
/// </summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// The histamine of a name with "mit": never milder than <paramref name="whole"/>, the rating of the
    /// name as one food. Null when a food has no rating and the others are well tolerated.
    /// </summary>
    private HistamineProfile? HistamineWithCompany(HistamineProfile? whole, string canonicalName, string? rawText)
    {
        if (FoodsAtMit(canonicalName, rawText) is not { Count: > 0 } foods)
        {
            return whole;
        }

        var rated = foods.Select(f => Lookup(f.Name, f.Text).Histamine).Append(whole).OfType<HistamineProfile>().ToList();
        return rated.Count == 0 || (rated.TrueForAll(h => h.Class == ToleranceClass.WellTolerated) && foods.Any(IsUnrated))
            ? null
            : Worst(rated);
    }

    /// <summary>
    /// "Rinderragout (Rotwein)": the name is rated by its food, so the wine that only the rest of the line names counts
    /// next to it. A food that holds alcohol by itself ("Vanilleextrakt") keeps its own rating.
    /// </summary>
    private HistamineProfile? WithAlcoholInLine(HistamineProfile? histamine, TraitMatch match, string canonicalName) =>
        histamine is not null && match.Contains.HasFlag(FoodTraits.Alcohol)
            && !traits.Match(canonicalName).Contains.HasFlag(FoodTraits.Alcohol)
            && sighi.HistamineOf("alkohol") is { } alcohol
                ? Worst([histamine, alcohol])
                : histamine;

    /// <summary>
    /// The strictest class with the mechanisms of all foods. Buying fresh forgives "uncertain" only when it helps every
    /// food of it: fresh meat makes the almonds on it no better. The other classes are never forgiven, so there the
    /// mark only says what to buy fresh, and one food is enough.
    /// </summary>
    private static HistamineProfile Worst(IReadOnlyList<HistamineProfile> foods)
    {
        var worst = foods.Min(h => h.Class);
        return new(
            worst,
            foods.Aggregate(HistamineMechanisms.None, (m, h) => m | h.Mechanisms),
            worst == ToleranceClass.Uncertain
                ? foods.Where(h => h.Class == worst).All(h => h.FreshnessDependent)
                : foods.Any(h => h.FreshnessDependent));
    }

    /// <summary>True when a food next to a "mit" has no histamine rating, also when another one warns.</summary>
    private bool HasUnratedFoodAtMit(string canonicalName, string? rawText) =>
        FoodsAtMit(canonicalName, rawText).Any(IsUnrated);

    /// <summary>
    /// The foods in front of and behind every "mit"; none for a name without one or one the lists know. One that also
    /// leaves something out ("tomate ohne haut mit reis") is rated by <see cref="HistamineWithAdded"/>.
    /// </summary>
    private IReadOnlyList<LineFood> FoodsAtMit(string canonicalName, string? rawText)
    {
        if (!WithWord().IsMatch(canonicalName) || IsKnownWhole(canonicalName)
            || TraitMatcher.AddedApart(AddingWords.Respell(canonicalName)) is not null
            || SplitAtItsWords(canonicalName).ToList() is not { Count: > 0 } foods)
        {
            return [];
        }

        // What the line says of the food in front ("Thunfisch (Dose) mit Mais") stands before its "mit".
        var written = Mit().Split(rawText ?? string.Empty, 2);
        var last = foods[^1];
        var stateAtTheEnd = PreparationWords.Split(last.Name).Words;

        // "kartoffeln mit lachs geräuchert": the lists rate the smoked salmon, so nobody has to rate smoked potatoes.
        // "Randen mit rotwein mariniert" is said of the beetroot, whatever the lists know of the wine.
        var isStateRated = stateAtTheEnd.Any(PreparationWords.IsSmokedOrDried) && !WithItsPreparation(last.Name).Any(f => IsUnrated(new(f, f)));
        return [.. foods.Where(f => !f.Added || !FoodParts.IsOnly(f.Name)).SelectMany(FoodsOfPlace)];

        IEnumerable<LineFood> FoodsOfPlace(FoodAtPlace place)
        {
            var choices = ChoicesOf(place.Name);

            // Text that names both choices would let one answer for the other.
            var hasOwnText = !place.Added && choices.Count == 1 && written.Length == 2;
            return choices
                .Select(choice => SaltedFish.AsReadIn(choice, canonicalName, IsFish))
                .SelectMany(choice => WithItsPreparation(choice).Union(place == last ? [] : WithStateBehind(choice, stateAtTheEnd)
                    .Where(f => !isStateRated || !IsUnrated(new(f, f)))))
                .Select(name => new LineFood(name, hasOwnText ? written[0] : name));
        }
    }

    /// <summary>
    /// "lachs oder jackfruit" next to a "mit": the last word, or the fish, would answer for both, so each is rated on
    /// its own. "Frische oder getrocknete tomaten" are two states of one food, which stays whole.
    /// </summary>
    private IReadOnlyList<string> ChoicesOf(string food)
    {
        if (!food.Contains(Or, StringComparison.Ordinal) || IsKnownWhole(food))
        {
            return [food];
        }

        var choices = food.Split(Or, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (choices.Length < 2 || !Array.Exists(choices, OnlyDescribes))
        {
            return choices.Length < 2 ? [food] : FoodInMedium.Alternatives(choices);
        }

        // "lachs frisch oder geräuchert" and "lachs mariniert oder tk" keep their states, "basilikum weisse oder grüne"
        // would hide its food behind them.
        return choices.Skip(1).All(OnlyDescribes) && PreparationWords.Split(food).Words.Count == 0
            ? [string.Join(' ', choices[0].Split(' ').Reverse().SkipWhile(w => OnlyDescribes(w) && !PreparationWords.Describes(w)).Reverse())]
            : [food];
    }

    private bool OnlyDescribes(string text) =>
        text.Split(' ').All(word => PreparationWords.Describes(word) || allergenFree.AddsNothing(word, string.Empty));

    /// <summary>
    /// "rindfleisch mit rosmarin getrocknet": it is open whether the state at the end is said of the seasoning or of
    /// the food in front, so that one is rated with it too. In "poulet in scheiben mit butter getrocknet" it is said of
    /// the poultry, not of its slices.
    /// </summary>
    private IEnumerable<string> WithStateBehind(string food, IReadOnlyList<string> state) =>
        state.Count == 0 ? [] : WithItsPreparation($"{FoodInMedium.InFrontOfMedium(food)} {string.Join(' ', state)}");

    /// <summary>
    /// The food of a text that ends in what was done to it ("mehl gesiebt" → "mehl"), none when it names no food
    /// ("verquirlt").
    /// </summary>
    private IReadOnlyList<string> WithItsPreparation(string text)
    {
        var (food, words) = PreparationWords.Split(text);
        return words.Count == 0 ? [text] : Prepared(food, words);
    }

    /// <summary>
    /// A state that makes another food of it is rated next to the food itself, because the lists may know only one
    /// of them: "tomaten eingelegt" has no rating, but the tomatoes still warn. Any other word counts only where
    /// the lists know it ("rindfleisch gehackt").
    /// </summary>
    private IReadOnlyList<string> Prepared(string food, IReadOnlyList<string> words)
    {
        if (words.Any(PreparationWords.ChangesTheFood))
        {
            var changed = $"{food} {string.Join(' ', words.Where(PreparationWords.ChangesTheFood))}".Trim();
            return food.Length > 0 ? [food, changed] : [changed];
        }

        var whole = $"{food} {string.Join(' ', words)}";
        return food.Length == 0 ? [] : [SingleGap(whole, whole, whole) == SingleGap(food, food, food) ? whole : food];
    }

    /// <summary>
    /// "ei und verquirlt mit milch" → "ei" and "milch": a part that opens with a preparation says it of the food in
    /// front ("lachs und mariniert mit dill" → "lachs", "lachs mariniert" and "dill").
    /// </summary>
    private List<string> WithPreparationsAtTheirFood(IReadOnlyList<string> parts)
    {
        var foods = new List<string>();
        foreach (var part in parts)
        {
            if (foods is [.., var food] && WithWord().Match(part) is { Success: true } mit
                && PreparationWords.Split(part[..mit.Index]) is { Food.Length: 0, Words: { Count: > 0 } words })
            {
                foods.RemoveAt(foods.Count - 1);
                foods.AddRange(Prepared(food, words));
                foods.Add(part[(mit.Index + mit.Length)..].Trim());
            }
            else
            {
                foods.Add(part);
            }
        }

        return foods;
    }

    private bool IsUnrated(LineFood food) =>
        SingleGap(food.Name, food.Text, food.Text) is KnowledgeGap.Histamine or KnowledgeGap.Unknown;

    [GeneratedRegex(@"(?<!\S)mit(?!\S)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WithWord();
}
