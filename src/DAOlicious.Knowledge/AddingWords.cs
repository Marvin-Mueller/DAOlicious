using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// "Müsli ohne Zucker <b>inkl.</b> Nüsse": behind an "ohne" these words add a food just as "mit" does,
/// so they are read as "mit" and everything that ends an exclusion there holds for them too. In front of
/// an "ohne" they stay as written. Every way to write "mit oder ohne" becomes "mit/ohne": the food behind it
/// depends on the product, and without the "oder" the line is not read as two foods to choose from.
/// </summary>
internal static partial class AddingWords
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    /// <summary>What every "mit oder ohne" is written as.</summary>
    public const string OptionalMark = "mit/ohne";

    /// <summary>"auf veganer Basis" says how the food is made and adds none.</summary>
    private const string OnBasis =
        @"auf\s+(?:\p{L}+\s+)?(?:\p{L}+-?frei|vegan|vegetarisch|pflanzlich)e[rn]?\s+(?:basis|art|weise)";

    /// <summary>The words themselves, as a pattern.</summary>
    public const string Pattern =
        @"(?:in[kc]l(?:usive)?|einschl(?:ie(?:ß|ss)lich)?|zzgl|zuz(?:ü|ue)glich|plus|(?:mit)?samt|nebst|dazu|auf)(?![\p{L}-])\.?";

    /// <summary>"plus etwas für die Form" is more of the same food.</summary>
    private const string MoreOfIt = @"\s*(?:etwas|mehr)(?:\s+mehr)?\s+(?:f(?:ü|ue)r|zu[mr])(?:\s+\p{L}+){1,2}\s*(?:[,()]|\z)";

    /// <summary>The text with every adding word behind an "ohne" as "mit".</summary>
    public static string Respell(string text)
    {
        var respelled = WithOrWithout().Replace(text, OptionalMark + " ");
        return Without().Match(respelled) is { Success: true } without
            ? respelled[..without.Index] + Adding().Replace(respelled[without.Index..], "mit")
            : respelled;
    }

    [GeneratedRegex(@"(?<!\p{L})(?:mit\s*(?:/|&|(?:oder|und|bzw\.?)(?!\p{L}))\s*ohne|ohne\s*(?:/|&|(?:oder|und|bzw\.?)(?!\p{L}))\s*mit)\s+", Options)]
    private static partial Regex WithOrWithout();

    [GeneratedRegex(@"(?<!\p{L})ohne(?!\p{L})", Options)]
    private static partial Regex Without();

    /// <summary>A food has to follow: "Müsli ohne Zucker Plus" is a brand.</summary>
    [GeneratedRegex(
        @"(?<![\p{L}-])(?!" + OnBasis + @")" + Pattern + @":?(?=\s*[\p{L}\d])(?!" + MoreOfIt + ")",
        Options)]
    private static partial Regex Adding();
}
