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
        if (name.Length == 0)
        {
            return false;
        }

        // The whole title too: the ingredient may hold a connector itself ("Cr\u00E8me de Cassis").
        // "Leche de coco" is no milk: after "de" or "von" the name goes on.
        var whole = title ?? "";
        var end = Rest().Matches(whole).FirstOrDefault(m => !NameGoesOn().IsMatch(m.Value))?.Index ?? whole.Length;
        return IsName(whole, name) || IsName(whole[..end], name);
    }

    /// <summary>True when <paramref name="title"/> ends with the name and nothing before it connects to it.</summary>
    private static bool IsName(string title, string name)
    {
        var bare = Tail().Replace(StoredHomemadeLink.Key(title), "").TrimEnd(' ', ',');
        return bare == name || ((bare.EndsWith(' ' + name, StringComparison.Ordinal) || bare.EndsWith('-' + name, StringComparison.Ordinal))
            && !Rest().IsMatch(bare[..^name.Length]));
    }

    /// <summary>Where the dish's name ends and what goes with it begins.</summary>
    [GeneratedRegex(@"[,(:|]|\s(?:mit|ohne|aus|auf|an|in|im|f\u00FCr|und|nach|zu|zum|zur|von|vom|with|without|from|for|and|of|con|sin|para|y|de|del|di|della|au|aux|al|alla|allo|alle|[\u00E0a]\sla|\u00E0)\s|\sall[\u0027\u2019]|\s[&\u2013-]\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Rest();

    /// <summary>The connectors of <see cref="Rest"/> that narrow the name down to another food.</summary>
    [GeneratedRegex(@"^\s(?:von|vom|of|de|del|di|della)\s$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NameGoesOn();

    /// <summary>How people call the homemade one, after the name; on the upper-case key.</summary>
    [GeneratedRegex(@"\s+(?:(?:SELBER|SELBST)[ -]?(?:GEMACHTE?S?|MACHEN)|HAUSGEMACHT|GRUNDREZEPT|REZEPT|HOMEMADE|RECIPE|CASER[OA])$", RegexOptions.CultureInvariant)]
    private static partial Regex Tail();
}
