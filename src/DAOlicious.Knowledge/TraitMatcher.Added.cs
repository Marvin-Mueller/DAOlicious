using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>A food that a line adds behind its "ohne".</summary>
/// <param name="Name">The food as written.</param>
/// <param name="Optional">"mit oder ohne": it depends on the product whether the food is in it.</param>
public readonly record struct AddedFood(string Name, bool Optional);

/// <summary>What a line with an "ohne" or a "mit oder ohne" adds to its food.</summary>
public sealed partial class TraitMatcher
{
    /// <summary>
    /// A name taken apart at its "ohne" or "mit oder ohne": the food in front and everything a "mit"
    /// adds to it ("reis mit oder ohne salz mit tomaten": the salt and the tomatoes). null for any other name.
    /// </summary>
    public static (string Food, IReadOnlyList<AddedFood> Added)? AddedApart(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var (content, start, _) = FromFirstExclusion(name);
        var food = content[..start].Trim(' ', ',', '(');
        List<AddedFood> added = [.. AdditionRegex().Matches(content, start)
            .Select(m => new AddedFood(DanglingWordRegex().Replace(m.Groups["food"].Value, string.Empty).Trim(), m.Groups["optional"].Success))
            .Where(a => a.Name.Length > 0)];
        return food.Length > 0 && added.Count > 0 ? (food, added) : null;
    }

    /// <summary>
    /// The foods a recipe line adds outside its name, which ends at the first comma or bracket
    /// ("Reis mit oder ohne Butter, mit Tomaten", "Reis (mit Tomaten) mit oder ohne Butter"). Without a "mit" a food counts only behind a "mit oder
    /// ohne": "ohne Ei, Milch" goes on with what is left out.
    /// </summary>
    internal static IEnumerable<AddedFood> AddedOutsideName(string name, string line)
    {
        var (content, _, hasOptional) = FromFirstExclusion(line);
        return AdditionRegex().Matches(content)
            .Select(m => (Text: m.Groups["food"].Value, Optional: m.Groups["optional"].Success))
            .Concat(hasOptional ? BareAdditionRegex().Matches(content).Select(m => (Text: m.Groups["food"].Value, Optional: true)) : [])
            .SelectMany(a => ListWordRegex.Split(a.Text).Select(food => new AddedFood(food.Trim(), a.Optional)))
            .Where(a => a.Name.Length > 0 && !IsInName(name, a.Name));
    }

    /// <summary>Whether a name already says a food, as whole words.</summary>
    internal static bool IsInName(string name, string food) =>
        $" {Fold(name)} ".Contains($" {Fold(food)} ", StringComparison.Ordinal);

    /// <summary>The foods a text joins with a word or sign: "tomaten mit reis", "tomaten auf reis", "tomaten + reis".</summary>
    internal static IReadOnlyList<string> FoodsJoinedIn(string text) =>
        [.. JoiningWordRegex().Split(text).SelectMany(part => ListWordRegex.Split(part)).Select(part => part.Trim(' ', ',', '(', ')')).Where(part => part.Length > 0)];

    /// <summary>"Laktosefreie Suppe mit oder ohne Sahne": the word in front holds for the soup, not for the cream.</summary>
    private static List<(TraitEntry Entry, int End)> WithoutLactoseInFront(
        List<(TraitEntry Entry, int End)> found, List<(int Start, int End)> optional) =>
        found.ConvertAll(f => f.Entry.Lactose is null || IsAdded(f, optional) ? f : (f.Entry with { Lactose = LactoseLoad.None }, f.End));

    /// <summary>The text without its asides, and where its first "ohne" or "mit oder ohne" stood (its end when it has none).</summary>
    private static (string Content, int Start, bool HasOptional) FromFirstExclusion(string text)
    {
        var split = SplitAsides(text);
        var optional = OptionalRegex().Match(split.Content);
        var end = split.Content.Length;
        return (split.Content, Math.Min(optional.Success ? optional.Index : end, split.ExcludedAt ?? end), optional.Success);
    }

    [GeneratedRegex(@"(?<!\p{L})mit(?<optional>/ohne)?(?!\p{L})(?<food>[^,()]*?)(?=" + With + @"|[,()]|\z)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AdditionRegex();

    [GeneratedRegex(@"(?<![\p{L}-])(?:(?!" + AddingWords.OnNoFood + ")" + AddingWords.Pattern + @"|(?:aus|in|im)(?![\p{L}-])(?!" + FoodInMedium.PackWords + "|" + AddingWords.Shape + "))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JoiningWordRegex();

    /// <summary>A food behind a comma or bracket that no "mit" introduces.</summary>
    [GeneratedRegex(@"[,(](?!\s*(?:und\s+)?mit(?!\p{L}))(?<food>[^,()]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BareAdditionRegex();

    /// <summary>"mit oder ohne Butter und mit Tomaten": the "und" belongs to no food.</summary>
    [GeneratedRegex(@"\s(?:und|sowie|aber|daf(?:ü|ue)r)\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DanglingWordRegex();
}
