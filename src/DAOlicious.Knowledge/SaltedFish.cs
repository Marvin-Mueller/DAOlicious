using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Fish kept in salt ("gesalzener Lachs", "Kabeljau gesalzen", "Salzhering"), which the histamine list
/// rates apart from fresh fish. The salt must belong to the fish: "Lachs mit gesalzener Butter" may be
/// fresh, and salt next to pepper is what the cook adds. "Leicht gesalzener Lachs" is bought that way
/// (so is "wenig gesalzener Lachs"), "Lachs, leicht gesalzen" is a step of the recipe.
/// Ingest only.
/// </summary>
internal static partial class SaltedFish
{
    /// <summary>Whether one of the foods in <paramref name="name"/> is salted fish.</summary>
    /// <param name="name">A name that certainly contains fish.</param>
    /// <param name="isFish">Tells whether a part of the name is fish.</param>
    public static bool IsNamedIn(string name, Func<string, bool> isFish)
    {
        var start = 0;
        foreach (var joint in JointRegex().EnumerateMatches(name))
        {
            if (IsSalted(name, start..joint.Index, isFish))
            {
                return true;
            }

            start = joint.Index + joint.Length;
        }

        return IsSalted(name, start..name.Length, isFish);
    }

    /// <summary>
    /// "Gepfefferter und gesalzener Lachs" says two things of one food, but a name is split at "und", and then the
    /// salt stands without the seasoning. At the start of a food the "und" goes. Behind other words ("Lachs mit
    /// gewürzter und gesalzener Butter") it must stay, or the fish in front is no longer rated by itself: there only
    /// the salt goes, and only from a fish.
    /// </summary>
    /// <param name="name">A name that is about to be split into its foods.</param>
    /// <param name="isFish">Tells whether a part of the name is fish.</param>
    public static string WithSeasoningJoined(string name, Func<string, bool> isFish) =>
        SeasonedThenSaltedRegex().Replace(
            SeasonedAndSaltedRegex().Replace(name, " "),
            m => SaysTheSameFood(m.Groups["first"].Value, m.Groups["second"].Value) && isFish(FirstFood(m.Groups["food"].Value))
                ? m.Groups["food"].Value
                : m.Value);

    /// <summary>
    /// A food cut out of a name, as the whole name reads it: the "mit Pfeffer gewürzt" that shows the salt of "Lachs
    /// gesalzen und mit Pfeffer gewürzt" to be the cook's is gone from "Lachs gesalzen und", so the salt goes too.
    /// </summary>
    /// <param name="food">The food that was cut out.</param>
    /// <param name="name">The name it stood in.</param>
    /// <param name="isFish">Tells whether a part of the name is fish.</param>
    public static string AsReadIn(string food, string name, Func<string, bool> isFish) =>
        SaltedRegex().IsMatch(food) && IsNamedIn(food, isFish) && !IsNamedIn(name, isFish)
            ? SaltedRegex().Replace(food, string.Empty).Trim()
            : food;

    /// <summary>Both words end alike; "mit gepfeffertem und gesalzenen Lachs" is common too.</summary>
    private static bool SaysTheSameFood(string first, string second) =>
        first.Equals(second, StringComparison.OrdinalIgnoreCase)
            || (first.Equals("em", StringComparison.OrdinalIgnoreCase) && second.Equals("en", StringComparison.OrdinalIgnoreCase));

    private static string FirstFood(string name) =>
        JointRegex().Match(name) is { Success: true } joint ? name[..joint.Index] : name;

    private static bool IsSalted(string name, Range range, Func<string, bool> isFish)
    {
        var part = name[range];
        if (StockRegex().IsMatch(part))
        {
            return false;
        }

        var salted = SaltedRegex().IsMatch(part)
            && !SeasonedRegex().IsMatch(part)
            && !SeasonedInFrontRegex().IsMatch(name[..range.Start.Value])
            && !SeasonedBehindRegex().IsMatch(name[range.End.Value..]);
        return (salted && isFish(part)) || SaltInNameRegex().Matches(part).Any(m => isFish(m.Groups["fish"].Value));
    }

    /// <summary>Where one food of a name ends and the next, or what it lies in, begins.</summary>
    [GeneratedRegex(@"\s*[,;+&/()\[\]]\s*|\s+-\s+|(?<!\S)(?:und|oder|mit|in|im|auf|zu|zum|zur|für|an|aus|sowie|samt|plus|ohne)(?!\S)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JointRegex();

    [GeneratedRegex(@"(?<!\S)(?<!nicht\s+)(?:gesalzene[nmrs]?|(?<!(?:leicht|mild|etwas|gut|wenig|kaum)\s+)gesalzen)(?!\S)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SaltedRegex();

    /// <summary>
    /// "Salzhering": what follows the salt must be the fish itself, so "Salzburger Forelle" and "Salzkartoffeln"
    /// drop out. "Salzkrustenfisch" is baked in salt, "Salzwasserfisch" lives in it.
    /// </summary>
    [GeneratedRegex(@"(?<!\S)salz-?(?!krust|wasser)(?<fish>\p{L}{3,})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SaltInNameRegex();

    [GeneratedRegex(@"(?<!\S)ge(?:pfeffert|würzt)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SeasonedRegex();

    [GeneratedRegex(@"(?<=(?:^|(?<!\S)(?:und|&)\s)\s*(?:(?:gut|leicht|frisch|fein|grob|kräftig|etwas)\s+)*ge(?:pfeffert|würzt)(?<ending>e[nmrs]?))\s+(?:und|&)\s+(?=gesalzen\k<ending>\s)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SeasonedAndSaltedRegex();

    /// <summary>The salt of "gepfeffertem und leicht gesalzenem Lachs", with the rest of the name as "food".</summary>
    [GeneratedRegex(@"(?<=(?<!\S)ge(?:pfeffert|würzt)(?<first>e[nmrs]?)\s{1,5}(?:und|&)\s{1,5})(?:(?:gut|leicht|mild|etwas|kräftig)\s+)?gesalzen(?<second>e[nmrs]?)\s+(?<food>.+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SeasonedThenSaltedRegex();

    /// <summary>"Gepfefferter und" in front of the salted fish; "gepfefferte Gurke und" seasons another food.</summary>
    [GeneratedRegex(@"(?<!\S)ge(?:pfeffert|würzt)(?:e[nmrs]?)?\s*(?:[,;&+/]|und)\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SeasonedInFrontRegex();

    /// <summary>"Und gepfeffert", "und mit Pfeffer gewürzt" behind it; "und gewürzte Gurken" is another food.
    /// "Und gebraten", "und in Mehl gewendet" are steps of the recipe too.</summary>
    [GeneratedRegex(@"^\s*(?:[,;&+/]|und)\s*(?:(?:gut|leicht|frisch|fein|grob|kräftig|etwas)\s+)*(?:(?:mit|in)\s+[^,;]+\s)?(?:ge(?:pfeffert|würzt|braten|backen|grillt|dünstet|dämpft|gart|wendet)|angebraten|mehliert|paniert|frittiert|pochiert|beträufelt|bestreut)(?!\S)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SeasonedBehindRegex();

    /// <summary>Stock goes by the broth entry.</summary>
    [GeneratedRegex(@"(?:brühe|bruehe|bouillon|fond|fumet|sud)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex StockRegex();
}
