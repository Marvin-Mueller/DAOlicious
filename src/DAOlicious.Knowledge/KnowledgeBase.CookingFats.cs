using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// "Frittieröl (Rapsöl)": the plant oil the line names settles what a cooking fat of no known kind may hold.
/// </summary>
public sealed partial class KnowledgeBase
{
    private TraitMatch WithNamedOil(TraitMatch match, string? line) =>
        match.MayContain != FoodTraits.None
            && match.Entries.Any(e => CookingFat().IsMatch(e.Key))
            && CookingFatWithItsKind().Matches(NamesInOneWord.Respell(line ?? string.Empty)) is { Count: 1 } kinds
            && Choices().Split(kinds[0].Groups["kind"].Value).All(IsOneCheckedOil)
                ? match with
                {
                    MayContain = match.MayContain & match.Entries.Where(e => !CookingFat().IsMatch(e.Key))
                        .Aggregate(FoodTraits.None, (all, e) => all | e.MayContain),
                }
                : match;

    /// <summary>"Pflanzenöl" or "Öl" names no plant and "nicht" none that is in it.</summary>
    private bool IsOneCheckedOil(string text) =>
        OilOfOnePlant().IsMatch(text) && !NoKindOfOil().IsMatch(text) && allergenFree.Contains(text.Trim());

    [GeneratedRegex("^(?:brat|back|koch|fritt?ier|fritt?eusen)(?:fette?|oele?)$", RegexOptions.CultureInvariant)]
    private static partial Regex CookingFat();

    /// <summary>In a bracket, or behind a comma with "z. B.": a bare comma starts the next food.</summary>
    [GeneratedRegex("""
        (?<!\p{L})(?:brat|back|koch|fritt?ier|fritt?eusen)(?:fett|öl)e?\s*
        (?:\(\s*(?:(?:z\.\s?b\.|zb|zum[ ]beispiel|wie|etwa|am[ ]besten)\s+)?(?<kind>[^()]+)\)|,\s*(?:z\.\s?b\.|zb|zum[ ]beispiel|wie|etwa|am[ ]besten)\s+(?<kind>[^(),;]+))
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex CookingFatWithItsKind();

    [GeneratedRegex(@",|/|(?<!\p{L})(?:oder|und|bzw\.?)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Choices();

    [GeneratedRegex(@"\p{L}(?:öl|fett)\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OilOfOnePlant();

    [GeneratedRegex(@"(?<!\p{L})(?:(?:pflanzen|speise|brat|back|koch|fritt?ier|fritt?eusen)(?:öl|fett)|nicht|kein\p{L}*|ohne)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NoKindOfOil();
}
