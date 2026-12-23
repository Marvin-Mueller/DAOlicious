using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// "Fish seasoning", "salmon rub" and "épices pour poisson" are spice mixes without fish, like "Fischgewürz", whose
/// spelling they get. Whole words only: "trout rubbed with butter" and "fish spiced with cumin" are the fish. The shop
/// shelf and the icon read them through the twin of this rule, <c>fold_fish_spice</c> in spellings.py. Ingest only.
/// </summary>
internal static partial class ForeignFishSpices
{
    public static string Respell(string text) => Name().Replace(text, "Fischgewürz");

    [GeneratedRegex(
        @"(?<!\p{L})(?:(?:fish|salmon|trout|cod)[\s-](?:seasonings?|spices?|rubs?)|seasonings?\sfor\sfish"
        + @"|(?:[ée]pices\s(?:à|a|pour)|assaisonnement\s(?:à|a|pour))\spoissons?)(?!\p{L})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Name();
}
