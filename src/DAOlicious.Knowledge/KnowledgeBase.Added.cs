using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Histamine of lines that leave something out and add something ("Tomate ohne Haut mit Reis").</summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// A food and everything that comes with it ("tomate ohne haut mit reis"): the strictest of all, because the
    /// name as a whole is rated by its last word only, and whether a food that is certainly in it is not rated.
    /// For "mit oder ohne" an unknown addition changes nothing, since the plain food is on the table too.
    /// </summary>
    private (HistamineProfile? Histamine, bool IsOpen) HistamineWithAdded(
        string canonicalName, FoodTraits contains, string food, IReadOnlyList<AddedFood> added)
    {
        var whole = HistamineOfWholeName(canonicalName, contains);
        var (inFront, isFrontOpen) = HistaminesIn(food);
        var additions = added.Select(a => (a.Optional, Foods: HistaminesIn(a.Name))).ToList();
        List<HistamineProfile> rated = [.. inFront, .. additions.SelectMany(a => a.Foods.Rated)];
        if (whole is not null && !additions.Exists(a => a.Optional))
        {
            rated.Add(whole);
        }

        // Only a name the list knows as a whole stands for its addition: "lachs ohne haut mit blubber" is rated as the salmon.
        var isOpen = isFrontOpen
            || (!IsListedAsWhole(TraitMatcher.WithoutExclusions(canonicalName)) && additions.Exists(a => !a.Optional && a.Foods.IsOpen));
        var isUnknown = rated.Count == 0 || (isOpen && rated.All(h => h.Class == ToleranceClass.WellTolerated));
        return (isUnknown ? null : WorstWithNut(rated), isOpen);
    }

    /// <summary>
    /// Whether a food the name certainly holds is unrated next to one that warns ("brot mit oder ohne salz mit
    /// blubber"): the unrated one may be the stricter of the two, so the milder warning must not hide it.
    /// </summary>
    private bool HidesUnratedFood(string canonicalName, HistamineProfile histamine, FoodTraits contains) =>
        histamine.Class != ToleranceClass.Avoid
        && TraitMatcher.AddedApart(canonicalName) is { } parts
        && HistamineWithAdded(canonicalName, contains, parts.Food, parts.Added).IsOpen;

    /// <summary>
    /// The ratings of every food a text joins ("tomaten mit reis", "tomaten auf reis", "tomaten + reis"), which as
    /// a whole is rated by its last word, and whether one of them is not rated. A pack ("tomaten aus der dose") is no food.
    /// </summary>
    private (List<HistamineProfile> Rated, bool IsOpen) HistaminesIn(string text)
    {
        text = FoodInMedium.Parts(text) is [var packed] ? packed : text;
        var (whole, isWholeOpen) = HistamineOfFood(text);
        var parts = TraitMatcher.FoodsJoinedIn(text);
        if (parts.Count < 2)
        {
            return (whole is null ? [] : [whole], isWholeOpen);
        }

        var foods = parts.Select(HistamineOfFood).ToList();
        return ([.. foods.Select(f => f.Histamine).Append(whole).OfType<HistamineProfile>()],
            !IsListedAsWhole(text) && foods.Exists(f => f.IsOpen));
    }

    private bool IsListedAsWhole(string name) => (sighi.HistamineOf(name) ?? sighi.HistamineOfAlias(name)) is not null;

    /// <summary>
    /// The rating of one food. What was done with it stands behind it and hides the food from a lookup by the last
    /// word ("tomaten belegt"). Only words known to leave the histamine alone settle it then: behind any other
    /// ("tomaten fermentiert") the food still warns, but the line stays open.
    /// </summary>
    private (HistamineProfile? Histamine, bool IsOpen) HistamineOfFood(string name)
    {
        if (HistamineOfPlainFood(name) is { } histamine)
        {
            return (histamine, false);
        }

        var plain = HarmlessWordsBehindFood().Replace(name, string.Empty);
        return plain != name && HistamineOfPlainFood(plain) is { } settled
            ? (settled, false)
            : (WordBehindFood().Replace(plain, string.Empty) is { } food && food != plain ? HistamineOfPlainFood(food) : null, true);
    }

    /// <summary>
    /// A name of two foods ("spinat-mais") is looked up by one of them, so a word that alone is
    /// rated stricter counts too, unless the list knows the name itself.
    /// </summary>
    private HistamineProfile? HistamineOfPlainFood(string name)
    {
        var histamine = LookupOne(name, name).Histamine;
        return histamine is null || IsListedAsWhole(name)
            ? histamine
            : WorstWithNut([histamine, .. name.Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries)
                .Select(word => LookupOne(word, word).Histamine)
                .OfType<HistamineProfile>().Where(h => h.Class < histamine.Class)]);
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
            var (rated, isUnrated) = HistaminesIn(added.Name);
            warnings.AddRange(rated.Where(h => h.Class != ToleranceClass.WellTolerated));
            isOpen |= isUnrated && !added.Optional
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

    /// <summary>
    /// Serving, cutting and cooking words that make a food no worse. An allow list on purpose: a word it lacks
    /// ("gereift", "vom Vortag") costs an honest "not checked".
    /// </summary>
    [GeneratedRegex(@"(?:\s+(?:belegt|bestreut|bestrichen|betr(?:ä|ae)ufelt|(?:ü|ue)berbacken|(?:ü|ue)bergossen|gef(?:ü|ue)llt|gew(?:ü|ue)rzt|verfeinert|serviert|garniert"
        + @"|dekoriert|angerichtet|vermischt|gemischt|vermengt|verr(?:ü|ue)hrt|umwickelt|abgeschmeckt|gekocht|gegart|gebraten|gebacken|ger(?:ö|oe)stet|ged(?:ü|ue)nstet"
        + @"|ged(?:ä|ae)mpft|gerieben|geraspelt|gehobelt|gehackt|gemahlen|geschnitten|gew(?:ü|ue)rfelt|gesch(?:ä|ae)lt|zerdr(?:ü|ue)ckt|p(?:ü|ue)riert"
        + "|fein|grob|frisch|roh|wahlweise|optional))+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HarmlessWordsBehindFood();

    /// <summary>What else stands behind a food ("mit Tomaten fermentiert", "obendrauf", "vom Vortag") and hides its rating by the last word.</summary>
    [GeneratedRegex(@"\s+(?:\p{Ll}+(?:t|en)|obendrauf|natur|(?:als|vom)\s+\p{L}+)$", RegexOptions.CultureInvariant)]
    private static partial Regex WordBehindFood();
}
