using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Histamine of sauces nobody lists that certainly hold mustard ("Honig-Senf-Sauce").</summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// They are rated like mustard. Mustard greens have its allergen but are a leaf vegetable, so a sauce of
    /// them ("Senfkohlsauce") stays open, unless other mustard is in it.
    /// </summary>
    private HistamineProfile? HistamineOfMustardSauce(string food, FoodTraits contains) =>
        contains.HasFlag(FoodTraits.Mustard) && SauceWord().IsMatch(food) && !HoldsOnlyMustardGreens(food)
            ? sighi.HistamineOf("senf")
            : null;

    private bool HoldsOnlyMustardGreens(string food) =>
        MustardGreens().IsMatch(food)
        && !traits.Match(MustardGreens().Replace(food, " ")).Contains.HasFlag(FoodTraits.Mustard);

    [GeneratedRegex(@"(?:sauce|so(?:ß|ss)e|dressing|vinaigrette|marinade|dip|creme)[ns]?(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SauceWord();

    [GeneratedRegex(@"(?<!\p{L})senf-?(?:kohl|spinat|bl(?:a|ä|ae)tt(?:er)?)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MustardGreens();
}
