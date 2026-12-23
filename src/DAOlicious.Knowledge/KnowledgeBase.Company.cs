using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// "Tomaten mit Basilikum" holds both foods, but the histamine lists go by the last word of a name.
/// The line carries the strictest of them, like a line joined by "und" (<see cref="JoinedFoods"/>).
/// </summary>
public sealed partial class KnowledgeBase
{
    /// <param name="Ratings">The rating of every food of the name, null = nobody rated it.</param>
    /// <param name="IsOpen">true = at least one of them has none, so "well tolerated" would hide it.</param>
    private sealed record FoodsAtMit(IReadOnlyList<HistamineProfile?> Ratings, bool IsOpen);

    /// <summary>
    /// The histamine of a name with "mit": never milder than <paramref name="whole"/>, the rating of the
    /// name as one food. Null when a food has no rating and the others are well tolerated.
    /// </summary>
    private HistamineProfile? HistamineWithCompany(HistamineProfile? whole, string canonicalName, string? rawText)
    {
        if (RatedAtMit(whole, canonicalName, rawText) is not { } foods)
        {
            return whole;
        }

        var rated = foods.Ratings.Append(whole).OfType<HistamineProfile>().ToList();
        return rated.Count == 0 || (foods.IsOpen && rated.TrueForAll(h => h.Class == ToleranceClass.WellTolerated))
            ? null
            : Worst(rated);
    }

    /// <summary>True when a food next to a "mit" has no histamine rating, also when another one warns.</summary>
    private bool HasUnratedFoodAtMit(TraitMatch match, string canonicalName, string? rawText) =>
        WithWord().IsMatch(canonicalName)
            && RatedAtMit(HistamineOfSausageOrDish(match, canonicalName, rawText), canonicalName, rawText) is { IsOpen: true };

    /// <summary>The foods in front of and behind every "mit"; null for a name without one or one the lists know.</summary>
    private FoodsAtMit? RatedAtMit(HistamineProfile? whole, string canonicalName, string? rawText)
    {
        if (!WithWord().IsMatch(canonicalName) || IsKnownWhole(canonicalName)
            || SplitAtItsWords(canonicalName).ToList() is not { Count: > 0 } foods)
        {
            return null;
        }

        // What the line says of the food in front ("Thunfisch (Dose) mit Mais") stands before its "mit".
        var written = Mit().Split(rawText ?? string.Empty, 2);
        var named = foods
            .SelectMany(f => WithItsPreparation(SaltedFish.AsReadIn(f.Name, canonicalName, IsFish))
                .Select(name => (Name: name, Text: f.Added || written.Length < 2 ? name : written[0])))
            .ToList();
        return new(
            named.ConvertAll(f => Lookup(f.Name, f.Text).Histamine),
            named.Exists(f => IsUnrated(f.Name, f.Text)));
    }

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
    private IReadOnlyList<string> WithPreparationsAtTheirFood(IReadOnlyList<string> parts)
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

    private bool IsUnrated(string food, string text) =>
        SingleGap(food, text, text) is KnowledgeGap.Histamine or KnowledgeGap.Unknown;

    [GeneratedRegex(@"(?<!\S)mit(?!\S)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WithWord();
}
