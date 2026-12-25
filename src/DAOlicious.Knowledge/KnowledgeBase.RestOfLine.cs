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
            : Worst([.. RatedMeatsIn(canonicalName).SelectMany(meat => MeatStates.In(line, meat, OnlyDescribes, Named).Select(s => HistamineOfState(meat, s.State)))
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

        var inName = sighi.HistamineOfKeptMeat(canonicalName) is not null && line.IndexOf(canonicalName, StringComparison.OrdinalIgnoreCase) is >= 0 and var start
            ? [start..(start + canonicalName.Length)] : Array.Empty<Range>();
        return RatedMeatsIn(canonicalName).Any(meat =>
        {
            var states = MeatStates.In(line, meat, OnlyDescribes, Named);
            return states.Any(s => HistamineOfState(meat, s.State) is null)
                || MeatStates.LeavesOpen(line, meat, [.. states.Select(s => s.At), .. inName], Named)
                || IsOfAnotherAnimal(meat, line)
                || IsBoughtKept(meat, histamine, line);
        });
    }

    /// <summary>"Hüftsteak (Schwein)", "Flank Steak, Lamm": the cut alone is rated as beef, which the line contradicts.</summary>
    private bool IsOfAnotherAnimal(string meat, string line) =>
        SighiProfileRepository.IsBeefCut(OrganicApart(meat))
        && (LineWord().Matches(line).Any(w => NamesOtherThanBeef(AnimalWord().Match(WithoutFleisch().Replace(w.Value, string.Empty))) || ForeignAnimal().IsMatch(w.Value))
            || LineWord().Matches(MeatStates.BracketBehindMeat(line, meat))
                .Any(w => NamesOtherThanBeef(AnimalInFront().Match(w.Value)) && traits.Match(w.Value).Contains.HasFlag(FoodTraits.Meat)));

    private static bool NamesOtherThanBeef(Match animal) => animal.Success && StemOf(animal.Groups["animal"].Value) != "rind";

    /// <summary>
    /// "Schweinerücken (Kasseler)", "Rinderschulter (Sauerbraten)": the bracket names what was made of the cut. Such a product
    /// is rated worse than the fresh meat, or the lists do not know its histamine. "(mit Speck)" is rated as company,
    /// and the bacon of "Rindersteak (Räucherspeck)" is no product of the beef.
    /// </summary>
    private bool IsBoughtKept(string meat, HistamineProfile histamine, string line)
    {
        var bracket = MeatStates.BracketBehindMeat(line, meat);
        var isPork = traits.Match(meat).Contains.HasFlag(FoodTraits.Pork);
        return !Mit().IsMatch(bracket) && LineWord().Matches(bracket).Any(w =>
            Named(w.Value) == MeatStates.Named.OtherMeat
            && (isPork || !traits.Match(w.Value).Contains.HasFlag(FoodTraits.Pork))
            && !AnimalWord().IsMatch(w.Value)
            && !MeatStates.IsFreshCut(w.Value)
            && !NotInTheLine().IsMatch(bracket[..w.Index])
            && (Lookup(w.Value, w.Value).Histamine is not { } own || own.Class < histamine.Class));
    }

    [GeneratedRegex("fleisch(?:es)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WithoutFleisch();

    /// <summary>"Schweinehüfte", "Lammkeule".</summary>
    [GeneratedRegex("^" + Animals, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AnimalInFront();

    [GeneratedRegex("^(?:pork|veal|lamb|mutton|venison|ib(?:é|e)rico|duroc)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ForeignAnimal();

    /// <summary>The meats of a name that also says what they come with ("rindersteak mit knochen", "rinderragout und reis"). "Dosen-Rinderragout" arrives as "-rinderragout".</summary>
    private IEnumerable<string> RatedMeatsIn(string canonicalName) =>
        WhatTheMeatComesWith().Split(LeftOut().Replace(canonicalName.TrimStart('-'), string.Empty)).Where(IsRatedMeat).DefaultIfEmpty(canonicalName).Where(IsRatedMeat);

    [GeneratedRegex(@"\s+ohne\s.*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LeftOut();

    [GeneratedRegex(@"\s+(?:mit|und|oder|sowie|samt|nebst|plus|in|im)\s+|\s*[+&/]\s*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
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
