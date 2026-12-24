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

    /// <summary>
    /// Whether the text behind a "mit" says how much fat or protein the food itself holds ("Sahne (mit 30 % Fett)", "Mehl
    /// (mit hohem Eiweissgehalt)"). Left out on purpose: cocoa and alcohol, which are added to a food too.
    /// </summary>
    public static bool IsContent(string text) => Content().IsMatch(text);

    /// <summary>The name without the parts it says the food still has ("kartoffeln mit schale" → "kartoffeln").</summary>
    public static string Without(string name) => WithPart().Replace(name, string.Empty);

    private const string Parts = "(?:kopf|köpfen|schalen?|knochen|steine?n?|schwanz|schwänzen|haut|gräten?|stiel(?:en)?|rinde|schwarte|fettrand|strunk)";

    [GeneratedRegex($"^{Parts}$", RegexOptions.CultureInvariant)]
    private static partial Regex Part();

    [GeneratedRegex(@"^(?:(?:mind(?:estens|\.)?|max(?:imal|\.)?|ca\.?|circa|etwa|nur|(?:hoh|gering|niedrig|reduziert)em)\s+)*"
        + @"(?:(?:\d+(?:[.,]\d+)?\s*-\s*)?\d+(?:[.,]\d+)?\s*%\s*(?:(?:milch)?fett(?:\s+(?:i\.?\s*(?:d\.?\s*)?tr?\.?|absolut))?|(?:fett|eiwei(?:ss|ß)|protein)-?(?:gehalt|anteil))"
        + @"|(?:fett|eiwei(?:ss|ß)|protein)-?(?:gehalt|anteil))$", RegexOptions.CultureInvariant)]
    private static partial Regex Content();

    [GeneratedRegex($@"(?<=\S)\s+mit\s+{Parts}(?!\S)", RegexOptions.CultureInvariant)]
    private static partial Regex WithPart();
}
