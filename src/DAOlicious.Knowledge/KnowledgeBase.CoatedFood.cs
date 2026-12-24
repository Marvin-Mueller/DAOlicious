using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Which food of a recipe line wears the coating, for a line whose shown name has lost the word "paniert".
/// "Schnitzel, paniert" is shown as "Schnitzel" and "Reis, Schnitzel paniert" as "Reis": only the first may
/// become "… mit glutenfreier Panade". In doubt the answer is no, and the swap keeps its plain name.
/// </summary>
public sealed partial class KnowledgeBase
{
    private static bool CoatsShownFood(string raw, string shown)
    {
        var coated = AnyBreadedWord().Match(raw);
        var firstEnd = raw.IndexOfAny([',', '(', ';']);
        if (!coated.Success || firstEnd < 0 || firstEnd > coated.Index)
        {
            return false;
        }

        // "Pommes, dazu panierte Schnitzel": with an ending the word belongs to the food behind it.
        var behind = raw[(coated.Index + coated.Length)..];
        if (coated.Groups["ending"].Success ? FoodBehind().IsMatch(behind) : NounBehind().IsMatch(behind))
        {
            return false;
        }

        var first = raw[..firstEnd];
        var elsewhere = raw.IndexOf(shown, firstEnd, StringComparison.OrdinalIgnoreCase) >= 0
            && !first.Contains(shown, StringComparison.OrdinalIgnoreCase);
        return !elsewhere && !JoiningWord().IsMatch(first) && !AddedFood().IsMatch(first)
            && OnlySaysHow(raw[firstEnd..coated.Index], writtenInLowerCase: !first.Any(char.IsUpper));
    }

    /// <summary>
    /// Whether the words between the food and "paniert" name no second food. A noun counts as one unless it stands in
    /// brackets of its own ("(Schwein)") or behind a word that ties it to the first food ("vom Schwein", "in Sesam").
    /// Without capitals a noun cannot be told from a state, so then nothing may stand there.
    /// </summary>
    private static bool OnlySaysHow(string between, bool writtenInLowerCase)
    {
        var rest = Tied().Replace(OwnBracket().Replace(between, " "), " ");
        return !AddedFood().IsMatch(rest) && !(writtenInLowerCase ? AnyWord() : Noun()).IsMatch(rest);
    }

    /// <summary>Also "vorpaniert" and "mehlpaniert"; not "unpaniert".</summary>
    [GeneratedRegex(@"(?<!\p{L})(?!un(?:ge)?paniert)\p{L}*paniert(?<ending>e[mnrs]?)?(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AnyBreadedWord();

    [GeneratedRegex(@"^\s+(?!(?:und|oder)\s)\p{L}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FoodBehind();

    [GeneratedRegex(@"^\s+\p{Lu}\p{Ll}", RegexOptions.CultureInvariant)]
    private static partial Regex NounBehind();

    /// <summary>Words that bring a second food into the line.</summary>
    [GeneratedRegex(@"(?<!\p{L})(?:mit|auf|an|zu|dazu|daneben|neben|nebst|samt|sowie|plus)(?!\p{L})|[+&;]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AddedFood();

    [GeneratedRegex(@"\((?!\s*(?:mit|auf|an|zu|dazu|neben|nebst|samt|sowie|plus|und|oder)\s)[^()]*\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OwnBracket();

    [GeneratedRegex(@"(?<!\p{L})(?:(?:[Vv]o[mn]|[Aa]us|[Ii]n|[Ff]ür)\s(?:\p{Ll}+\s)?\p{Lu}[\p{L}-]+(?:\s(?:und|oder)\s\p{Lu}[\p{L}-]+)?|[Zz]um\s\p{Lu}\p{Ll}+en|[Nn]ach\s(?:\p{Lu}\p{Ll}+er\sArt|Belieben))(?!\p{L})", RegexOptions.CultureInvariant)]
    private static partial Regex Tied();

    /// <summary>A capital with small letters behind it: "TK" and "XL" are no food.</summary>
    [GeneratedRegex(@"\p{Lu}[\p{L}-]*\p{Ll}", RegexOptions.CultureInvariant)]
    private static partial Regex Noun();

    [GeneratedRegex(@"\p{L}", RegexOptions.CultureInvariant)]
    private static partial Regex AnyWord();
}
