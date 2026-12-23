using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>"Müsli mit oder ohne Nüsse": the foods of which only the product tells whether they are in it.</summary>
public sealed partial class TraitMatcher
{
    /// <summary>Where the foods of a "mit oder ohne" stand in the folded text that starts at <paramref name="offset"/>.</summary>
    private static List<(int Start, int End)> OptionalFoods(AsideSplit part, int offset) =>
        [.. OptionalRegex().Matches(part.Content).SelectMany(m => FoodsIn(m.Groups["food"], part, offset))];

    /// <summary>What a "mit" adds behind an optional food of the same text; the line starts at <paramref name="lineStart"/>, behind the name.</summary>
    private static List<(int Start, int End)> BehindOptional(
        List<(int Start, int End)> added, List<(int Start, int End)> optional, int lineStart) =>
        added.FindAll(food => !optional.Contains(food)
            && optional.Exists(o => o.Start < food.Start && (o.Start >= lineStart) == (food.Start >= lineStart)));

    private static FoodTraits Unless(bool isOutOfReach, FoodTraits qualified) => isOutOfReach ? FoodTraits.None : qualified;

    private static int? OptionalAt(AsideSplit part) =>
        OptionalRegex().Match(part.Content) is { Success: true } optional ? optional.Index : null;

    /// <summary>
    /// What an optional food contains is only possible. Bones say how a cut is sold ("Hähnchenbrust mit oder ohne
    /// Knochen"), so next to meat or fish they are no meat of their own.
    /// </summary>
    private static List<(TraitEntry Entry, int End)> OnlyPossible(
        List<(TraitEntry Entry, int End)> found, List<(int Start, int End)> optional, string text)
    {
        const FoodTraits cuts = FoodTraits.Meat | FoodTraits.Fish;
        var isCut = optional.Count > 0
            && found.Exists(f => !IsAdded(f, optional) && ((f.Entry.Contains | f.Entry.MayContain) & cuts) != FoodTraits.None);
        return optional.Count == 0 ? found : found.ConvertAll(f =>
        {
            if (!IsAdded(f, optional))
            {
                return f;
            }

            var isBones = isCut && optional.Exists(span => IsAdded(f, [span]) && text[span.Start..span.End] == "knochen");
            var (_, may) = isBones ? default : TreeNutKinds.Normalize(FoodTraits.None, f.Entry.Contains | f.Entry.MayContain);
            return (f.Entry with { Contains = FoodTraits.None, MayContain = may }, f.End);
        });
    }

    /// <summary>
    /// The qualifiers that stand alone behind the comma or bracket after an optional food ("Suppe mit oder ohne
    /// Sahne, laktosefrei") hold for it too. Any other word there ("vegane Wurst") makes them another food's, and
    /// behind a choice or several optional foods nobody can tell which one is meant.
    /// </summary>
    private (FoodTraits Removes, FoodTraits Along, bool LactoseFree) QualifiersBehindOptional(AsideSplit part)
    {
        if (OptionalRegex().Matches(part.Content) is not [var only] || HasAlternativeMarker(Fold(only.Groups["food"].Value)))
        {
            return default;
        }

        var behind = part.Content[(only.Index + only.Length)..];
        return behind.TrimStart() is [',' or '(', ..]
            ? QualifiersIn(string.Join(' ', behind.Split([',', '(', ')']).Select(Fold).TakeWhile(IsOnlyQualifiers)))
            : default;
    }

    private bool IsOnlyQualifiers(string folded) =>
        folded.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .All(word => word == "und" || _qualifiers.Any(q => Occurrences(word, q.Key, q.Mode).Any()));

    private static (FoodTraits Removes, FoodTraits Along, bool LactoseFree) Both(
        (FoodTraits Removes, FoodTraits Along, bool LactoseFree) a, (FoodTraits Removes, FoodTraits Along, bool LactoseFree) b) =>
        (a.Removes | b.Removes, a.Along | b.Along, a.LactoseFree || b.LactoseFree);

    [GeneratedRegex(@"(?<![\p{L}])mit/ohne(?![\p{L}])(?<food>[^,()]*?)(?=" + With + @"|[,()]|\z)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OptionalRegex();
}
