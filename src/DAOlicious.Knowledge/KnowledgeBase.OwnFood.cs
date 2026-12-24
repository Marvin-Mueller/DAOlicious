using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Lines where a free-from word speaks of one food only, see TraitMatcher.OwnFood.cs.</summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// A food of a joined line without the lactose the line takes out of it: the name leaves the bracket of
    /// "Milch (laktosefrei) und Parmesan" out.
    /// </summary>
    private static (TraitMatch Match, HistamineProfile? Histamine, LactoseLoad? Lactose) WithLactoseInLine(
        (TraitMatch Match, HistamineProfile? Histamine, LactoseLoad? Lactose) food, TraitMatch line)
    {
        return IsLactoseFreeInLine(food.Match, line) ? food with { Lactose = LactoseLoad.None } : food;
    }

    /// <summary>What the lists say of the name; null when the line takes the lactose out of that food.</summary>
    private LactoseLoad? ListedLactoseOf(string canonicalName, TraitMatch match) =>
        IsLactoseFreeInLine(canonicalName, match) ? null : LactoseOfLongerName(match, canonicalName) ?? sighi.ExactLactoseOf(canonicalName);

    /// <summary>"Joghurt, laktosefrei, mit oder ohne Butter": the butter keeps its lactose, so the line as a whole is not free of it, but the yoghurt is.</summary>
    private bool IsLactoseFreeInLine(string name, TraitMatch line) =>
        line.EntriesInLine.Any(e => e.Lactose is LactoseLoad.None) && line.Entries.Any(e => e.Lactose > LactoseLoad.None)
        && IsLactoseFreeInLine(traits.Match(name, name), line);

    private static bool IsLactoseFreeInLine(TraitMatch food, TraitMatch line)
    {
        var dairy = food.Entries.Where(e => e.Lactose > LactoseLoad.None).ToList();
        return dairy.Count > 0 && dairy.TrueForAll(e => InLine(e, line) is { Count: > 0 } own && own.TrueForAll(o => o.Lactose is LactoseLoad.None));
    }

    /// <summary>
    /// "Vegane Butter und Milch": the butter needs no swap any more, and one offered for it would claim to
    /// settle the milk next to it.
    /// </summary>
    private static bool IsFreedInLine(TraitEntry entry, TraitAlternative swap, TraitMatch line)
    {
        var carried = (entry.Contains | entry.MayContain) & swap.FixesTraits;
        var hasLactose = swap.FixesLactose && entry.Lactose > LactoseLoad.None;
        return (carried != FoodTraits.None || hasLactose)
            && InLine(entry, line) is { Count: > 0 } own
            && own.TrueForAll(o => ((o.Contains | o.MayContain) & carried) == FoodTraits.None && !(hasLactose && o.Lactose > LactoseLoad.None));
    }

    /// <summary>
    /// The same for a curated swap: "Laktosefreie Butter" is none for the butter of "vegane Butter und Milch",
    /// nor for that of "Butter (laktosefrei) und Milch", and would read as the answer to the milk.
    /// </summary>
    private bool IsForFreedFood(TraitEntry entry, Substitution swap, TraitMatch line)
    {
        if (InLine(entry, line) is not { Count: > 0 } own)
        {
            return false;
        }

        var removed = own.Aggregate(entry.Contains, (all, o) => all & ~(o.Contains | o.MayContain));
        var isLactoseFree = entry.Lactose > LactoseLoad.None && own.TrueForAll(o => o.Lactose is LactoseLoad.None);
        return (removed & traits.Match(swap.Fixes?.SubstituteKey ?? swap.ToDisplay).Contains) != FoodTraits.None
            || (isLactoseFree && LactoseFreeWord().IsMatch(swap.ToDisplay));
    }

    /// <summary>The entry as each food of the line has it.</summary>
    private static List<TraitEntry> InLine(TraitEntry entry, TraitMatch line) => [.. line.EntriesInLine.Where(e => e.Key == entry.Key)];
}
