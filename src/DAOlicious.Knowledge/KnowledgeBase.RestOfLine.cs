using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// What the line says behind its name or in a bracket and the canonical name no longer holds: the wine of
/// "Rinderragout (Rotwein)", the aging of "Rindersteak, dry aged". Both raise the histamine of the food.
/// </summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// The name is rated by its food, so the alcohol that only the rest of the line names counts next to it. A food
    /// that holds alcohol by itself ("Vanilleextrakt") keeps its own rating.
    /// </summary>
    private HistamineProfile? WithAlcoholInLine(HistamineProfile? histamine, TraitMatch match, string canonicalName, string? line) =>
        histamine is not null && match.Contains.HasFlag(FoodTraits.Alcohol)
            && traits.Match(canonicalName) is var named && !(named.Contains | named.MayContain).HasFlag(FoodTraits.Alcohol)
            && NamesADrink(match, line)
            && sighi.HistamineOf("alkohol") is { } alcohol
                ? Worst([histamine, alcohol])
                : histamine;

    /// <summary>
    /// Whether the line holds a drink or something made with it. The trait alone is too wide for that: it also sees the
    /// beer in "Bierhefe", in "1 Bierglas" and in "für Bierteig".
    /// </summary>
    private bool NamesADrink(TraitMatch match, string? line) =>
        match.Entries.Any(e => e.Contains.HasFlag(FoodTraits.Alcohol) && e.Key.Contains(' ', StringComparison.Ordinal))
        || LineWord().Matches(line ?? string.Empty).Any(word =>
            !OnlyNamedAfterADrink().IsMatch(word.Value)
            && !NotInTheLine().IsMatch(line![..word.Index])
            && traits.Match(word.Value).Contains.HasFlag(FoodTraits.Alcohol));

    [GeneratedRegex(@"\p{L}+(?:-\p{L}+)*", RegexOptions.CultureInvariant)]
    private static partial Regex LineWord();

    [GeneratedRegex("(?:hefe(?:n|flocken)?|gl(?:a|ä)s(?:er|ern|chen)?|flaschen?|krug|becher)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OnlyNamedAfterADrink();

    [GeneratedRegex(@"(?<!\p{L})(?:kein(?:e[nmrs]?)?|nicht(?:\s+(?:in|mit))?|ohne|für|pass(?:t|end)(?:\s+\p{L}+)?\s+zu[mr]?)\s+(?:(?:d(?:er|ie|as|en|em)|eine?[mnr]?)\s+)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NotInTheLine();

    /// <summary>
    /// "Rindersteak, dry aged", "Rinderragout (aus der Dose)": the lists rate kept meat apart from the fresh cut, which
    /// the name alone would give. A state they have no entry for changes nothing here, see <see cref="LeavesMeatStateOpen"/>.
    /// </summary>
    private HistamineProfile? WithMeatStateInLine(HistamineProfile? histamine, string canonicalName, string? line) =>
        histamine is null or { Class: ToleranceClass.Avoid }
            ? histamine
            : Worst([.. RatedMeatsIn(WithPlainHyphens(canonicalName)).SelectMany(meat => MeatStates.In(WithPlainHyphens(line ?? string.Empty), meat, OnlyDescribes, Named).Select(s => HistamineOfState(meat, s.State)))
                .OfType<HistamineProfile>().Append(histamine)]);

    /// <summary>
    /// The rating of the fresh cut stands, but the histamine stays open when the line says of the meat that it was kept
    /// in a way the lists do not rate ("vom Vortag") or the app does not understand ("irisch, dry aged"). The worst
    /// class is certain anyway.
    /// </summary>
    private bool LeavesMeatStateOpen(HistamineProfile? histamine, string canonicalName, string line)
    {
        if (histamine is null or { Class: ToleranceClass.Avoid })
        {
            return false;
        }

        canonicalName = WithPlainHyphens(canonicalName);
        line = WithPlainHyphens(line);
        var inName = sighi.HistamineOfKeptMeat(canonicalName) is not null && line.IndexOf(canonicalName, StringComparison.OrdinalIgnoreCase) is >= 0 and var start
            ? [start..(start + canonicalName.Length)] : Array.Empty<Range>();
        return RatedMeatsIn(canonicalName).Any(meat =>
        {
            var states = MeatStates.In(line, meat, OnlyDescribes, Named);
            return states.Any(s => HistamineOfState(meat, s.State) is null)
                || MeatStates.LeavesOpen(line, meat, [.. states.Select(s => s.At), .. inName], Named)
                || IsOfAnotherAnimal(meat, histamine, line)
                || IsBoughtKept(meat, histamine, line)
                || IsWrappedInAKeptProduct(meat, line)
                || IsLeftUnclear(meat, line);
        });
    }

    /// <summary>Web pages write "T\u2011Bone" so that it does not wrap. One sign for one, so places in the line stay the same.</summary>
    private static string WithPlainHyphens(string text) => TypographicHyphen().Replace(text, "-");

    [GeneratedRegex(@"(?<=[\p{L}\d])[\u2010\u2011\u2013\u2014\u2212](?=\p{L})", RegexOptions.CultureInvariant)]
    private static partial Regex TypographicHyphen();

    /// <summary>The meats of a name that also says what they come with ("rindersteak mit knochen", "rinderragout und reis", "schweinelende – aus der dose"). "Dosen-Rinderragout" arrives as "-rinderragout".</summary>
    private IEnumerable<string> RatedMeatsIn(string canonicalName) =>
        WhatTheMeatComesWith().Split(LeftOut().Replace(canonicalName.TrimStart('-'), string.Empty)).Where(IsRatedMeat).DefaultIfEmpty(canonicalName).Where(IsRatedMeat);

    [GeneratedRegex(@"\s+ohne\s.*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LeftOut();

    [GeneratedRegex(@"\s+(?:mit|und|oder|sowie|samt|nebst|plus|in|im)\s+|\s*[+&/]\s*|\s+[–—-](?:\s+|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WhatTheMeatComesWith();

    private bool IsRatedMeat(string canonicalName) =>
        traits.Match(canonicalName).Contains.HasFlag(FoodTraits.Meat) && sighi.IsRatedMeat(OrganicApart(canonicalName));

    private HistamineProfile? HistamineOfState(string meat, string state) =>
        sighi.HistamineOfKeptMeat($"{OrganicApart(meat)} {state}");

    private static string OrganicApart(string meat) => meat.Replace("bio-", "bio ", StringComparison.OrdinalIgnoreCase);

    private MeatStates.Named Named(string word) =>
        (!OnlyDescribes(word) && !neutral.IsNonFood(word) && GapOf(word, word) != KnowledgeGap.Unknown) switch
        {
            false => MeatStates.Named.Nothing,
            true when traits.Match(word).Contains.HasFlag(FoodTraits.Meat) => MeatStates.Named.OtherMeat,
            _ => MeatStates.Named.OtherFood,
        };
}
