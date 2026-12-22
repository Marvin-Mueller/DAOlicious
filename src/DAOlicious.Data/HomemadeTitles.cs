using System.Text.RegularExpressions;

namespace DAOlicious.Data;

/// <summary>
/// Whether a recipe is an ingredient by its title: "Unsere Gemüsebouillon" and "Pesto selber
/// machen" are one, "Pasta mit Pesto", "Spaghetti al Pesto" and
/// "Erdnussbutter" (for Butter) are not. Plain words on
/// stored titles; a missed recipe can still be linked on its own page, a wrong one would be
/// offered in the middle of a substitute sheet, so only whole words at the end count.
/// </summary>
public static partial class HomemadeTitles
{
    /// <summary>True when <paramref name="title"/> names <paramref name="ingredient"/> itself.</summary>
    public static bool Names(string? title, string? ingredient)
    {
        var name = StoredHomemadeLink.Key(ingredient);
        var main = Tail().Replace(StoredHomemadeLink.Key(Rest().Split(title ?? "", 2)[0]), "").TrimEnd();
        return name.Length > 0 && (main == name
            || main.EndsWith(' ' + name, StringComparison.Ordinal) || main.EndsWith('-' + name, StringComparison.Ordinal));
    }

    /// <summary>Where the dish's name ends and what goes with it begins.</summary>
    [GeneratedRegex(@"[,(:|]|\s(?:mit|ohne|aus|auf|an|in|im|f\u00FCr|und|nach|zu|zum|zur|von|vom|with|without|from|for|and|of|con|sin|para|y|de|del|di|della|au|aux|al|alla|allo|alle|[\u00E0a]\sla|\u00E0)\s|\sall[\u0027\u2019]|\s[&\u2013-]\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Rest();

    /// <summary>How people call the homemade one, after the name; on the upper-case key.</summary>
    [GeneratedRegex(@"\s+(?:(?:SELBER|SELBST)[ -]?(?:GEMACHTE?S?|MACHEN)|HAUSGEMACHT|GRUNDREZEPT|REZEPT|HOMEMADE|RECIPE|CASER[OA])$", RegexOptions.CultureInvariant)]
    private static partial Regex Tail();
}
