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
        MustardGreens().IsMatch(food) && !HasMustardNextToGreens(food, string.Empty);

    /// <summary>
    /// The parser drops part of a line from the name, and the mustard may stand there: "Senfkohlsauce (mit Senf)" is
    /// rated by the mustard, whatever else the name was rated by.
    /// </summary>
    private HistamineProfile? WithMustardInLine(HistamineProfile? histamine, string canonicalName, string? rawText) =>
        MustardGreens().IsMatch(canonicalName) && SauceWord().IsMatch(canonicalName)
            && HasMustardNextToGreens(canonicalName, rawText ?? string.Empty)
            && sighi.HistamineOf("senf") is { } mustard
                ? histamine is null ? mustard : Worst([histamine, mustard])
                : histamine;

    /// <summary>
    /// The traits leave out what a food is bought for with all that follows, so "zum Braten" goes first: in
    /// "Senfkohlsauce zum Braten und Senf" the mustard behind it is a food of the line.
    /// </summary>
    private bool HasMustardNextToGreens(string name, string line) =>
        traits.Match(MustardGreens().Replace(name, " "), Purpose().Replace(MustardGreens().Replace(line, " "), " "))
            .Contains.HasFlag(FoodTraits.Mustard);

    [GeneratedRegex(@"(?<!\p{L})zu[mr]\s+\p{L}+(?=\s+(?:und|sowie|plus|mit)\s)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Purpose();

    [GeneratedRegex(@"(?:sauce|so(?:ß|ss)e|dressing|vinaigrette|marinade|dip|creme)[ns]?(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SauceWord();

    /// <summary>
    /// Only the joined word names the leaf: "Senf-Spinat-Sauce" is mustard with spinach, "Senfkohlrabi-Sauce"
    /// mustard with kohlrabi, "Senfblätterteig" mustard in puff pastry.
    /// </summary>
    [GeneratedRegex(@"(?<!\p{L})senf(?:kohl(?!rab|rou|r(?:ü|ue)b)|spinat|bl(?:a|ä|ae)tt(?!salat|spinat|erteig)(?:er)?)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MustardGreens();
}
