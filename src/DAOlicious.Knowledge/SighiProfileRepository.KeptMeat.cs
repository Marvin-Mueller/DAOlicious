using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Histamine of meat by what was done to it, wherever its name says so ("getrocknetes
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
        (AgedMeat(), "dry aged fleisch"),
        (CannedMeat(), "fleischkonserven"),
        (MincedMeatWord(), MincedMeat),
    ];

    [GeneratedRegex(@"(?<!\S)(?:luft-?)?(?:getrocknet|gedörrt)(?:e[nmrs]?)?(?!\S)", RegexOptions.CultureInvariant)]
    private static partial Regex DriedMeat();

    [GeneratedRegex(@"(?<!\S)(?:kalt|hei(?:ss|ß))?(?:geräuchert)(?:e[nmrs]?)?(?!\S)", RegexOptions.CultureInvariant)]
    private static partial Regex SmokedMeat();

    [GeneratedRegex(@"(?<!\S)(?:mariniert|eingelegt)(?:e[nmrs]?)?(?!\S)", RegexOptions.CultureInvariant)]
    private static partial Regex MarinatedMeat();

    /// <summary>"Rindfleisch gesalzen" is seasoned in the pan, "gesalzenes Rindfleisch" is cured.</summary>
    [GeneratedRegex(@"(?<!\S)(?:gepökelt(?:e[nmrs]?)?|gesalzene[nmrs]?)(?!\S)", RegexOptions.CultureInvariant)]
    private static partial Regex CuredMeat();

    /// <summary>"Dry-Aged-Rindersteak", "gut abgehangenes Rindfleisch": the list rates long aged meat apart from fresh.</summary>
    [GeneratedRegex(@"(?<!\S)(?:(?:dry|wet)[ -]?aged(?:-|(?!\S))|(?:(?:trocken|nass)?gereift|abgehangen)(?:e[nmrs]?)?(?!\S))", RegexOptions.CultureInvariant)]
    private static partial Regex AgedMeat();

    [GeneratedRegex($@"\s+(?:im|in|aus|von|vom){FoodInMedium.OfThePack}\S*(?:dosen?|büchsen?|konserven?|glas|gläsern)(?!\S)", RegexOptions.CultureInvariant)]
    private static partial Regex CannedMeat();

    [GeneratedRegex(@"(?<!\S)(?:fein|grob|frisch)?(?:gehackt|gemahlen)(?:e[nmrs]?)?(?!\S)", RegexOptions.CultureInvariant)]
    private static partial Regex MincedMeatWord();

    /// <summary>
    /// The worst of the meat's own entry and the ones for how it is kept. null when the name says
    /// nothing about that, when the food is no rated meat, or when the list lacks the entries (demo
    /// excerpt). Null also for meat in a medium ("Rindfleisch in Rotwein") and next to a food in a
    /// pack ("Kichererbsen im Glas + Rindfleisch"), whose foods are rated one by one. Ask only for a
    /// name that certainly contains meat.
    /// </summary>
    public HistamineProfile? HistamineOfKeptMeat(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);

        // "Nudeln mit mariniertem Rindfleisch": the last food carries the name, so only what is said of it counts.
        var name = Normalize(canonicalName).Split(" mit ")[^1];
        var food = name;
        var entries = new List<SighiEntryDto>();
        foreach (var (kept, key) in KeptMeat)
        {
            var without = kept.Replace(food, string.Empty).Trim();
            if (without != food && _sighiIndex.TryGetValue(key, out var entry))
            {
                entries.Add(entry);
            }

            food = without;
        }

        return entries.Count > 0
            && !FoodInMedium.NamesMedium(CannedMeat().Replace(name, string.Empty))
            && PackIsOfTheMeat(name)
            && RatedMeat(FoodInMedium.WithoutTrailing(food)) is { } meat
                ? MapHistamine(entries.Append(meat).MinBy(e => e.ParsedClass)!)
                : null;
    }

    /// <summary>
    /// A pack belongs to the food in front of it, so the meat must stand there and no second food may
    /// follow. Whatever joins the two ("+", "/", "sowie") need not be known for that.
    /// </summary>
    private bool PackIsOfTheMeat(string name)
    {
        if (CannedMeat().Match(name) is not { Success: true } pack)
        {
            return true;
        }

        var behind = LeftOutBehindPack().Replace(name[pack.Index..], string.Empty);
        return FoodInMedium.WithoutTrailing(WithoutKept(behind)).Trim().Length == 0
            && RatedMeat(FoodInMedium.WithoutTrailing(WithoutKept(name[..pack.Index]))) is not null;
    }

    /// <summary>"gehacktes", "geräuchert": says how a meat is kept and names no food.</summary>
    internal static bool SaysOnlyHowMeatIsKept(string words)
    {
        ArgumentNullException.ThrowIfNull(words);
        return WithoutKept(words).Trim().Length == 0;
    }

    private static string WithoutKept(string name) =>
        KeptMeat.Aggregate(name, (rest, k) => k.Kept.Replace(rest, string.Empty)).TrimEnd();

    /// <summary>"Rindfleisch im Glas ohne Zucker"; behind a sign or a second joiner a food may follow again.</summary>
    [GeneratedRegex(@"\s+ohne(?:\s+(?!(?:plus|sowie|samt|nebst|mitsamt|dazu)\s)[\p{L}\d-]+)+$", RegexOptions.CultureInvariant)]
    private static partial Regex LeftOutBehindPack();

    /// <summary>Whether the list rates the food as meat; lard and gelatine come from an animal and are none.</summary>
    internal bool IsRatedMeat(string canonicalName) => RatedMeat(FoodInMedium.WithoutTrailing(WithoutKept(Normalize(canonicalName)))) is not null;

    /// <summary>The meat's own entry; the last word carries a longer name ("zartes Rindfleisch"), or the whole does ("Flank Steak").</summary>
    private SighiEntryDto? RatedMeat(string food)
    {
        var words = food.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length > 0
            && (KeyOf(string.Join(' ', words)) ?? KeyOf(words[^1]) ?? MeatCutKey(string.Concat(words)) ?? BeefKey(words)) is { } key
            && _sighiIndex.TryGetValue(key, out var entry) && entry.Category == SighiCategory.MeatEggs
                ? entry
                : null;

        string? KeyOf(string name)
        {
            return ListedKey(name) ?? StapleKey(name) ?? CompoundHeadKey(name);
        }

        // Only next to how it was kept ("Dry Aged Beef"): as a known food of its own it would hide the bacon of "Beef Bacon".
        static string? BeefKey(string[] words)
        {
            return words is ["beef"] ? FreshBeef : null;
        }
    }
}
