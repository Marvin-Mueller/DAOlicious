using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Nachos and tortilla chips take the maize rating only when nothing in the line names a flavour:
/// the seasoning (cheese, tomato, chili) is what a histamine-intolerant person reacts to, and the
/// list has no entry for most of these words, so an unknown word counts as a flavour (sources.md NAC).
/// </summary>
public sealed partial class SighiProfileRepository
{
    private static readonly string[] MaizeSnacks =
    [
        "nacho", "nachos", "nachochip", "nachochips", "tortillachip", "tortillachips",
    ];

    private static readonly string[] UnflavouredWords =
    [
        "bio", "mais", "natur", "nature", "gesalzen", "gesalzene", "gesalzener", "ungesalzen", "ungesalzene",
        "salz", "meersalz", "glutenfrei", "glutenfreie", "tortilla", "chip", "chips",
    ];

    /// <summary>
    /// The start of what recipes add behind the food: "Nachos, Käse", "Nachos (BBQ)", "Nachos - Chili".
    /// The comma of an amount ("1,5 Pck.") is none.
    /// </summary>
    [GeneratedRegex(@"[(;:–]|,(?!\d)|\s-\s", RegexOptions.CultureInvariant)]
    private static partial Regex AdditionStart();

    /// <summary>Three letters or more, so that units ("g", "EL") are no flavour.</summary>
    [GeneratedRegex(@"\p{L}{3,}", RegexOptions.CultureInvariant)]
    private static partial Regex LongWord();

    /// <summary>
    /// The line is a maize snack whose flavour stands only in the raw text, where the parser drops it
    /// from the name ("200 g Nachos (Käse)" is "nachos").
    /// </summary>
    public bool IsSnackWithFlavourInText(string canonicalName, string? rawText)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        return CommonNameKey(canonicalName) is not null && NamesSnackFlavour(canonicalName, rawText);
    }

    /// <summary>The same question without the histamine list, for the allergens: a flavour often brings milk powder.</summary>
    public static bool NamesSnackFlavour(string canonicalName, string? rawText)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        if (string.IsNullOrEmpty(rawText)
            || !MaizeSnacks.Contains(LastWord(canonicalName), StringComparer.Ordinal))
        {
            return false;
        }

        var addition = AdditionStart().Match(rawText);
        return addition.Success
            && LongWord().Matches(Normalize(rawText[addition.Index..])).Any(w => !IsUnflavoured(w.Value));
    }

    private static bool IsUnflavoured(string word) => UnflavouredWords.Contains(word, StringComparer.Ordinal) || MaizeSnacks.Contains(word, StringComparer.Ordinal);

    /// <summary>"Tortilla Chips" and "Tortilla-Chips" count as the one word "tortillachips".</summary>
    private static string LastWord(string canonicalName) =>
        Normalize(canonicalName)
            .Replace("tortilla chip", "tortillachip", StringComparison.Ordinal)
            .Replace("tortilla-chip", "tortillachip", StringComparison.Ordinal)
            .Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries)
            .LastOrDefault() ?? string.Empty;
}
