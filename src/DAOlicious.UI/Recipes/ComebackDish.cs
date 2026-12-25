using System.Text.Json.Serialization;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// A dish somebody missed and the household is bringing back (docs/features/bring-back.md). The
/// recipe itself is always the current version; this keeps the dish's name, the versions
/// before it and what each of them lacked.
/// </summary>
/// <param name="Dish">The missed dish as named by the person ("Lasagne").</param>
/// <param name="Earlier">The versions before the current one, oldest first; null when it is the first.</param>
/// <param name="LikeBefore">Day the household said it tastes like it used to; null while versions still improve.</param>
public sealed record ComebackDish(string Dish, IReadOnlyList<ComebackVersion>? Earlier = null, DateOnly? LikeBefore = null)
{
    /// <summary>At most this many earlier versions keep their text; the oldest go first.</summary>
    public const int MaxEarlier = 6;

    /// <summary>Longest dish name taken (<c>bring_back.py</c> caps the same).</summary>
    public const int MaxDishLength = 120;

    /// <summary>Number of the version the recipe holds now, from 1.</summary>
    [JsonIgnore]
    public int Current => (Earlier is { Count: > 0 } earlier ? earlier[^1].Number : 0) + 1;

    /// <summary>
    /// The dish once <paramref name="replaced"/>, the text cooked so far, gives way to a new version.
    /// What was missing stays with the version it was said about: it is dropped when that one is no
    /// longer the current one (0: the number is not known).
    /// </summary>
    public ComebackDish Next(ComebackVersion replaced)
    {
        ArgumentNullException.ThrowIfNull(replaced);
        var cooked = replaced.Number is 0 || replaced.Number == Current ? replaced : replaced with { Missing = null, Note = null };
        return this with { Earlier = [.. (Earlier ?? []).TakeLast(MaxEarlier - 1), cooked with { Number = Current }], LikeBefore = null };
    }

    /// <summary>The dish name trimmed to one line of at most <see cref="MaxDishLength"/> characters; null when empty.</summary>
    public static string? CleanDish(string? text) => ComebackVersion.Clean(text, MaxDishLength);
}

/// <summary>One earlier version: its text as cooked, and what it lacked.</summary>
/// <param name="Number">Version number, from 1.</param>
/// <param name="On">Day the next version replaced it.</param>
/// <param name="Missing">What was missing (<see cref="ComebackMissing.All"/>).</param>
/// <param name="Note">What was missing in the person's own words; null when nothing was written.</param>
public sealed record ComebackVersion(
    int Number,
    DateOnly On,
    string Title,
    IReadOnlyList<string> Ingredients,
    IReadOnlyList<string> Instructions,
    int? PrepTimeMinutes = null,
    int? CookTimeMinutes = null,
    int? TotalTimeMinutes = null,
    int? Servings = null,
    IReadOnlyList<string>? Missing = null,
    string? Note = null)
{
    /// <summary>Longest own words about what was missing (<c>bring_back.py</c> caps the same).</summary>
    public const int MaxNoteLength = 300;

    /// <summary>Text on one line, trimmed and capped; null when nothing is left.</summary>
    public static string? Clean(string? text, int max)
    {
        var line = string.Join(' ', (text ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return line.Length switch
        {
            0 => null,
            var length when length <= max => line,
            _ => line[..max].TrimEnd(),
        };
    }
}

/// <summary>What a version can lack: the keys the ingest knows (<c>bring_back.MISSING</c>).</summary>
public static class ComebackMissing
{
    /// <summary>All keys in the order they are offered.</summary>
    public static readonly IReadOnlyList<string> All = ["flavour", "seasoning", "acidity", "creaminess", "texture", "colour"];

    /// <summary>The known keys among <paramref name="keys"/>, each once, in the offered order.</summary>
    public static IReadOnlyList<string> Clean(IEnumerable<string>? keys)
    {
        var chosen = (keys ?? []).ToHashSet(StringComparer.Ordinal);
        return [.. All.Where(chosen.Contains)];
    }
}
