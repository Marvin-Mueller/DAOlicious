using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// One recipe line that names several foods joined by "und" or "&amp;" ("Salz und Pfeffer",
/// "Fett und Paniermehl"). The line stays one line (line indices, translations and
/// substitutes hang on it), but the knowledge base rates every food it names: the worst
/// histamine and lactose load of the parts, and a gap when one part is unknown.
/// </summary>
public static partial class JoinedFoods
{
    [GeneratedRegex(@"\s+(?:und|&)\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Joiner();

    /// <summary>A leading amount of a later part ("2 schnitzel") is no part of the name.</summary>
    [GeneratedRegex(@"^[\d.,/½¼¾⅓⅔]+\s*", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingAmount();

    /// <summary>
    /// The foods of a joined canonical name, or an empty list when the name is one food.
    /// A suspended compound ("salz- und pfeffermischung") is one product and stays whole.
    /// </summary>
    public static IReadOnlyList<string> Parts(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        var pieces = Joiner().Split(canonicalName.Trim());
        if (pieces.Length < 2 || pieces[..^1].Any(p => p.EndsWith('-', StringComparison.Ordinal)))
        {
            return [];
        }

        var parts = pieces.Select(p => LeadingAmount().Replace(p, string.Empty).Trim()).ToList();
        return parts.All(p => p.Any(char.IsLetter)) ? parts : [];
    }
}
