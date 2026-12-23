using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Histamine of lines that leave something out and add something ("Tomate ohne Haut mit Reis").</summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// A food and everything that comes with it ("tomate ohne haut mit reis"): the strictest of all, because the
    /// name as a whole is rated by its last word only. An unknown one leaves the rating open unless another warns.
    /// For "mit oder ohne" an unknown addition changes nothing, since the plain food is on the table too.
    /// </summary>
    private HistamineProfile? HistamineWithAdded(HistamineProfile? whole, string food, IReadOnlyList<AddedFood> added)
    {
        var (inFront, isFrontOpen) = HistaminesIn(food);
        var additions = added.Select(a => (a.Optional, Foods: HistaminesIn(a.Name))).ToList();
        List<HistamineProfile> rated = [.. inFront, .. additions.SelectMany(a => a.Foods.Rated)];
        if (whole is not null && !additions.Exists(a => a.Optional))
        {
            rated.Add(whole);
        }

        // The whole name can stand for its only addition, never for one of several.
        var isOpen = isFrontOpen
            || additions.Exists(a => !a.Optional && a.Foods.IsOpen && (additions.Count > 1 || whole is null || a.Foods.Rated.Count > 0));
        return rated.Count == 0 || (isOpen && rated.All(h => h.Class == ToleranceClass.WellTolerated)) ? null : WorstWithNut(rated);
    }

    /// <summary>
    /// The ratings of every food a text joins ("tomaten mit reis", "tomaten auf reis", "tomaten + reis"), which as
    /// a whole is rated by its last word, and whether one of them is not rated. What only the last word says
    /// ("tomaten aus der dose") may be no food.
    /// </summary>
    private (List<HistamineProfile> Rated, bool IsOpen) HistaminesIn(string text)
    {
        var parts = TraitMatcher.FoodsJoinedIn(text);
        if (parts.Count < 2)
        {
            var single = HistamineOfFood(text);
            return (single is null ? [] : [single], single is null);
        }

        var whole = LookupOne(text, text).Histamine;
        var foods = parts.Select(HistamineOfFood).ToList();
        return ([.. foods.Append(whole).OfType<HistamineProfile>()], whole is null || foods.SkipLast(1).Contains(null));
    }

    /// <summary>
    /// The rating of one food. When only its last word says that it is well tolerated and a word in front of that is a
    /// food that warns ("spinat-mais"), it is open which of the two is meant.
    /// </summary>
    private HistamineProfile? HistamineOfFood(string name)
    {
        var histamine = LookupOne(name, name).Histamine;
        if (histamine is null || sighi.HistamineOf(name) is not null || sighi.HistamineOfAlias(name) is not null)
        {
            return histamine;
        }

        var stricter = name.Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).SkipLast(1)
            .Select(word => LookupOne(word, word).Histamine)
            .OfType<HistamineProfile>().Where(h => h.Class < histamine.Class).ToList();
        if (stricter.Count > 0)
        {
            histamine = histamine.Class == ToleranceClass.WellTolerated ? null : WorstWithNut([histamine, .. stricter]);
        }

        return histamine;
    }

    /// <summary>
    /// The histamine of what a line adds outside its name ("Reis mit oder ohne Butter, <b>mit Tomaten</b>"), which
    /// no lookup by name sees: the ratings that warn, and whether an unrated food leaves the line open.
    /// Behind an "ohne" a word no list knows ("mit der Gabel zerdrückt") mostly is no food and leaves it as it is.
    /// </summary>
    private (List<HistamineProfile> Warnings, bool IsOpen) HistamineOutsideName(string canonicalName, string? rawText)
    {
        List<HistamineProfile> warnings = [];
        var isOpen = false;
        if (rawText?.Contains("ohne", StringComparison.OrdinalIgnoreCase) is not true || neutral.IsNonFood(canonicalName))
        {
            return (warnings, isOpen);
        }

        // Such a name was never checked as a whole, so there an unknown word leaves it open.
        var isOptional = canonicalName.Contains(AddingWords.OptionalMark, StringComparison.Ordinal);
        foreach (var added in TraitMatcher.AddedOutsideName(canonicalName, AddingWords.Respell(rawText)))
        {
            var foods = HistaminesIn(added.Name);
            if (foods.Rated.Count == 0 && WordBehindFood().Replace(added.Name, string.Empty) is { Length: > 0 } food)
            {
                foods = HistaminesIn(food);
            }

            warnings.AddRange(foods.Rated.Where(h => h.Class != ToleranceClass.WellTolerated));
            isOpen |= foods.IsOpen && !added.Optional
                && (isOptional || traits.Match(added.Name, added.Name).Entries.Any(e => e.States));
        }

        return (warnings, isOpen);
    }

    private IntoleranceProfile? WithHistamineOutsideName(IntoleranceProfile? profile, string canonicalName, string rawText)
    {
        var (warnings, _) = HistamineOutsideName(canonicalName, rawText);
        return warnings.Count == 0 ? profile : (profile ?? new(warnings[0], new(LactoseLoad.None))) with
        {
            Histamine = WorstWithNut([.. warnings, .. profile is null ? [] : new[] { profile.Histamine }]),
        };
    }

    /// <summary>"mit Butter bestrichen": what was done with the food hides its rating by the last word.</summary>
    [GeneratedRegex(@"\s+\p{Ll}+(?:t|en)$", RegexOptions.CultureInvariant)]
    private static partial Regex WordBehindFood();
}
