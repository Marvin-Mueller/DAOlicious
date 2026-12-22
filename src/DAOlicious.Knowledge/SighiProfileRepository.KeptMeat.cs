using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Histamine of meat by what was done to it, in front of or behind its name ("getrocknetes
/// Rindfleisch", "Pouletbrust mariniert", "Rindfleisch aus der Dose"). The list rates dried,
/// smoked, marinated, canned and minced meat apart from the fresh cut, which the last word
/// alone would give.
/// </summary>
public sealed partial class SighiProfileRepository
{
    private static readonly (Regex Kept, string Key)[] KeptMeat =
    [
        (DriedMeat(), "getrocknetes fleisch"),
        (SmokedMeat(), "geräuchertes fleisch"),
        (MarinatedMeat(), "mariniertes fleisch"),
        (CuredMeat(), "rohschinken"), // the only entry for cured meat that names the curing
        (CannedMeat(), "fleischkonserven"),
        (MincedMeatWord(), MincedMeat),
    ];

    [GeneratedRegex(@"^(?:luft)?(?:getrocknet|gedörrt)(?:e[nmrs]?)?\s+(?<food>.+)$|^(?<food>.+?)\s+(?:luft)?(?:getrocknet|gedörrt)$", RegexOptions.CultureInvariant)]
    private static partial Regex DriedMeat();

    [GeneratedRegex(@"^(?:kalt|hei(?:ss|ß))?geräuchert(?:e[nmrs]?)?\s+(?<food>.+)$|^(?<food>.+?)\s+(?:kalt|hei(?:ss|ß))?geräuchert$", RegexOptions.CultureInvariant)]
    private static partial Regex SmokedMeat();

    [GeneratedRegex(@"^(?:mariniert|eingelegt)(?:e[nmrs]?)?\s+(?<food>.+)$|^(?<food>.+?)\s+(?:mariniert|eingelegt)$", RegexOptions.CultureInvariant)]
    private static partial Regex MarinatedMeat();

    [GeneratedRegex(@"^(?:gepökelt|gesalzen)(?:e[nmrs]?)?\s+(?<food>.+)$|^(?<food>.+?)\s+(?:gepökelt|gesalzen)$", RegexOptions.CultureInvariant)]
    private static partial Regex CuredMeat();

    [GeneratedRegex(@"^(?<food>.+?)\s+(?:im|in\s+(?:der|einer|dem)|aus(?:\s+(?:der|dem|einer|einem))?)\s+\S*(?:dosen?|büchsen?|konserven?|glas|gläsern)$", RegexOptions.CultureInvariant)]
    private static partial Regex CannedMeat();

    [GeneratedRegex(@"^(?:(?:fein|grob|frisch)\s+)?(?:gehackt|gemahlen)(?:e[nmrs]?)?\s+(?<food>.+)$|^(?<food>.+?)\s+(?:(?:fein|grob|frisch)\s+)?(?:gehackt|gemahlen)$", RegexOptions.CultureInvariant)]
    private static partial Regex MincedMeatWord();

    /// <summary>
    /// The worse of the meat's own entry and the one for how it is kept. null when the name says
    /// nothing about that, when the food is no rated meat, or when the list lacks the entry (demo
    /// excerpt). Ask only for a name that certainly contains meat.
    /// </summary>
    public HistamineProfile? HistamineOfKeptMeat(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        var name = Normalize(canonicalName);
        foreach (var (kept, key) in KeptMeat)
        {
            if (kept.Match(name) is { Success: true } line
                && _sighiIndex.TryGetValue(key, out var entry)
                && RatedMeat(line.Groups["food"].Value) is { } meat)
            {
                return MapHistamine(meat.ParsedClass < entry.ParsedClass ? meat : entry);
            }
        }

        return null;
    }

    private SighiEntryDto? RatedMeat(string food) =>
        (ListedKey(food) ?? StapleKey(food) ?? CompoundHeadKey(food)) is { } key
            && _sighiIndex.TryGetValue(key, out var entry) && entry.Category == SighiCategory.MeatEggs
                ? entry
                : null;
}
