using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Fish kept in salt ("gesalzener Lachs", "Kabeljau gesalzen", "Salzhering"), which the histamine list
/// rates apart from fresh fish. The salt must belong to the fish: "Lachs mit gesalzener Butter" may be
/// fresh, and salt next to pepper or "leicht gesalzen" behind the fish is what the cook adds.
/// Ingest only.
/// </summary>
internal static partial class SaltedFish
{
    /// <summary>Whether one of the foods in <paramref name="name"/> is salted fish.</summary>
    /// <param name="name">A name that certainly contains fish.</param>
    /// <param name="isFish">Tells whether a part of the name is fish.</param>
    public static bool IsNamedIn(string name, Func<string, bool> isFish)
    {
        var parts = JointRegex().Split(name);
        for (var i = 0; i < parts.Length; i++)
        {
            var part = parts[i];
            var seasoned = SeasonedRegex().IsMatch(part) || (i + 1 < parts.Length && SeasonedRegex().IsMatch(parts[i + 1]));
            if (((!seasoned && SaltedRegex().IsMatch(part)) || SaltInNameRegex().IsMatch(part)) && !StockRegex().IsMatch(part) && isFish(part))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Where one food of a name ends and the next, or what it lies in, begins.</summary>
    [GeneratedRegex(@"\s*[,;+&/()\[\]]\s*|\s+-\s+|(?<!\S)(?:und|oder|mit|in|im|auf|zu|zum|zur|für|an|aus|sowie|samt|plus|ohne)(?!\S)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JointRegex();

    [GeneratedRegex(@"(?<!\S)(?:gesalzene[nmrs]?|(?<!(?:leicht|mild|etwas|gut)\s+)gesalzen)(?!\S)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SaltedRegex();

    /// <summary>"Salzkrustenfisch" is baked in salt, not kept in it.</summary>
    [GeneratedRegex(@"(?<!\S)salz(?!krust)\p{L}{3,}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SaltInNameRegex();

    [GeneratedRegex(@"(?<!\S)ge(?:pfeffert|würzt)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SeasonedRegex();

    /// <summary>Stock goes by the broth entry.</summary>
    [GeneratedRegex(@"(?:brühe|bruehe|bouillon|fond|fumet|sud)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex StockRegex();
}
