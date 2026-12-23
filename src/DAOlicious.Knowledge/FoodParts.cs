using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// "Forellen mit Kopf", "Kartoffeln mit Schale": a part the food grew with is no second food that somebody has to
/// rate. Left out on purpose: "Kerne", "Wurzeln" and "Blätter", which are also added as foods. Ingest only.
/// </summary>
internal static partial class FoodParts
{
    /// <summary>Whether the text behind a "mit" names nothing but such a part.</summary>
    public static bool IsOnly(string text) => Part().IsMatch(text);

    /// <summary>The name without the parts it says the food still has ("kartoffeln mit schale" → "kartoffeln").</summary>
    public static string Without(string name) => WithPart().Replace(name, string.Empty);

    private const string Parts = "(?:kopf|köpfen|schalen?|knochen|steine?n?|schwanz|schwänzen|haut|gräten?|stiel(?:en)?|rinde|schwarte|fettrand|strunk)";

    [GeneratedRegex($"^{Parts}$", RegexOptions.CultureInvariant)]
    private static partial Regex Part();

    [GeneratedRegex($@"(?<=\S)\s+mit\s+{Parts}(?!\S)", RegexOptions.CultureInvariant)]
    private static partial Regex WithPart();
}
