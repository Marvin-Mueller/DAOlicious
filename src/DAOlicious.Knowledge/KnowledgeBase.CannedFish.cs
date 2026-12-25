using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

public sealed partial class KnowledgeBase
{
    /// <summary>
    /// "1 Dose Forelle", "Lachs (Büchse)": the name alone would give the fresh fish. The can says nothing about a plant
    /// "salmon", and a stock made from fish keeps its own entry.
    /// </summary>
    private HistamineProfile? WithCannedFishInLine(HistamineProfile? histamine, TraitMatch match, string? line) =>
        histamine is not { Class: ToleranceClass.Avoid } && match.Contains.HasFlag(FoodTraits.Fish)
            && CannedFish.In(line, NamedInCan) is { } fish && sighi.HistamineOfFish($"{fish} aus der dose") is { Class: ToleranceClass.Avoid } canned
                ? canned
                : histamine;

    private CannedFish.Named NamedInCan(string word) => word switch
    {
        _ when FishCut().IsMatch(word) => CannedFish.Named.Cut,
        _ when IsFish(word) && !FishOil().IsMatch(word) => CannedFish.Named.Fish,
        _ when Named(word) == MeatStates.Named.Nothing => CannedFish.Named.Nothing,
        _ => CannedFish.Named.OtherFood,
    };

    /// <summary>"Filets vom Lachs"</summary>
    [GeneratedRegex("^(?:filets?|filetst(?:ü|ue)cke?n?|st(?:ü|ue)cke?n?|tranchen?)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FishCut();

    /// <summary>"1 Dose Fischölkapseln": the oil of a fish holds none of its flesh.</summary>
    [GeneratedRegex("(?:fisch|leber)-?(?:ö|oe)l", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FishOil();
}
