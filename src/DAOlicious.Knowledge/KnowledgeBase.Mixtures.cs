using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>Lines that carry the name of a vegetable group although they say which vegetable it is.</summary>
public sealed partial class KnowledgeBase
{
    private const string Vegetables = "gemuese";

    /// <summary>
    /// The name traits and allergens are read from. "Gemüse allgemein" is also the histamine list's
    /// entry for every vegetable without one of its own, so a line such as "2 Zucchini" can carry it:
    /// there the vegetable the line names answers, not the mixture nobody named. The group name stays
    /// when the line says "Gemüse" or names nothing we know, because a warning too many is honest.
    /// </summary>
    private string TraitNameOf(string canonicalName, string? rawText) =>
        !string.IsNullOrWhiteSpace(rawText)
            && TraitMatcher.Fold(canonicalName).Contains(Vegetables, StringComparison.Ordinal) // cheap: spares most lines a second match
            && traits.Match(canonicalName).Entries.Any(e => e.Mixture)
            && !TraitMatcher.Fold(rawText).Split(' ').Any(MeansAnyVegetable)
            && allergenFree.WithoutFillers(MainPart(rawText)) is var food
            && IsKnownFood(food)
                ? food
                : canonicalName;

    /// <summary>"Saisongemüse" and "Gemüsemischung" name no vegetable, "Gemüsezwiebel" does.</summary>
    private bool MeansAnyVegetable(string word)
    {
        var at = word.LastIndexOf(Vegetables, StringComparison.Ordinal);
        return at >= 0 && !IsKnownFood(word[(at + Vegetables.Length)..]);
    }

    private bool IsKnownFood(string name) =>
        allergenFree.Contains(name) || traits.Match(name).Entries.Any(e => e.States && !e.Mixture);

    /// <summary>The line without brackets and up to its first comma: what follows only describes the food.</summary>
    private static string MainPart(string rawText) => Brackets().Replace(rawText, " ").Split(',', ';')[0];

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex Brackets();
}
