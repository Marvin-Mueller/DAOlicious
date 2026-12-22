using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Where an exclusion ends: "Müsli ohne Nüsse mit Mandeln" leaves the other nuts out and holds
/// almonds, so what a later "mit" names is in the food.
/// </summary>
public sealed partial class TraitMatcher
{
    private const string With = @"(?<![\p{L}])mit(?![\p{L}])";

    /// <summary>"ohne …" up to the next comma, parenthesis or "mit" ("und mit", "dafür mit").</summary>
    private const string ExclusionPattern =
        @"(?<![\p{L}])(?<word>ohne)(?![\p{L}])(?<rest>[^,()]*?)(?=" + With + @"|[,()]|\z)";

    /// <summary>
    /// The name without what it leaves out ("tomatensauce ohne zucker" → "tomatensauce"), for lists
    /// that rate a name by its last word: that word must not be the excluded food.
    /// </summary>
    public static string WithoutExclusions(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (!ExclusionRegex().IsMatch(name))
        {
            return name;
        }

        var rest = string.Join(' ', ExclusionRegex().Replace(name, " ").Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return rest.Length > 0 ? rest : name;
    }

    /// <summary>
    /// What stays excluded once the foods named after the "mit" are taken into account. A nut or
    /// meat that names no kind also brings back what it may be: "ohne Fleisch mit Wurst" may be pork.
    /// "ohne Mandeln mit Nüssen" still holds no almonds, because only that kind was excluded.
    /// </summary>
    private FoodTraits WithoutAddedBack(FoodTraits excluded, string text)
    {
        if (excluded == FoodTraits.None || !AddedRegex().IsMatch(text))
        {
            return excluded;
        }

        const FoodTraits groups = FoodTraits.TreeNuts | FoodTraits.Meat;
        var added = string.Join(", ", AddedRegex().Matches(text).Select(m => m.Groups["added"].Value));
        return FindInText(SplitAsides(PlantCreams.Respell(added)).Content).Aggregate(excluded, (left, f) =>
            left & ~((f.Entry.Contains & excluded & groups) != FoodTraits.None
                ? f.Entry.Contains | f.Entry.MayContain
                : f.Entry.Contains));
    }

    [GeneratedRegex(ExclusionPattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ExclusionRegex();

    /// <summary>Everything behind the first "mit" after an "ohne", to the end of the line.</summary>
    [GeneratedRegex(@"(?<![\p{L}])ohne(?![\p{L}]).*?" + With + "(?<added>.*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex AddedRegex();
}
