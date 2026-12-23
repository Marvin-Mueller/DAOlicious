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
            : WorstWithNut(rated);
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
        foods = foods.ConvertAll(f => f with { Name = SaltedFish.AsReadIn(f.Name, canonicalName, IsFish) });
        var texts = foods.ConvertAll(f => f.Added || written.Length < 2 ? f.Name : written[0]);
        var unrated = foods.Zip(texts, (f, text) => IsUnrated(f.Name, text)).ToList();

        // The rating as one food goes by the last one, and may know what its bare name does not ("Mandeln mit Haut").
        return new(
            [.. foods.Zip(texts, (f, text) => Lookup(f.Name, text).Histamine)],
            unrated.SkipLast(1).Contains(true) || (unrated[^1] && whole is null));
    }

    private bool IsUnrated(string food, string text) =>
        SingleGap(food, text, text) is KnowledgeGap.Histamine or KnowledgeGap.Unknown;

    [GeneratedRegex(@"(?<!\S)mit(?!\S)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WithWord();
}
