using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>What a swap leaves in a line that names two foods, one of them grain ("panierter Seitan", "Zwiebelkuchen").</summary>
public sealed partial class KnowledgeBase
{
    private const FoodTraits GrainTraits = FoodTraits.Gluten | FoodTraits.Wheat | FoodTraits.Rye | FoodTraits.Fructans;

    /// <summary>
    /// A bake or a coating is one part of the line, a food inside it the other, and a gluten-free or rye-free swap
    /// changes only its own part. The rest keeps what it brings or may bring itself: "Panierter
    /// <b>Seitan</b>" is wheat gluten without its breading too, and millet for the couscous leaves the
    /// breading of "Couscous-<b>Nuggets</b>". A word for the same dough ("<b>Dinkel</b>kuchen") or the
    /// same breading is no other part, nor is what the line is for (<see cref="GrainRole"/>).
    /// </summary>
    private static TraitAlternative FixesOwnPart(TraitEntry source, TraitAlternative swap, TraitMatch line)
    {
        if ((swap.FixesTraits & (FoodTraits.Gluten | FoodTraits.Rye)) == FoodTraits.None)
        {
            return swap;
        }

        bool IsAnother(TraitEntry entry)
        {
            return !entry.Grain.HasFlag(GrainRole.Purpose) && entry.Alternatives.All(a => a.ToDisplay != swap.ToDisplay);
        }

        var others = line.EntriesInLine.Where(IsAnother).ToList();
        var rest = others.Where(e => IsOtherPart(e, source, line))
            .Aggregate(FoodTraits.None, (all, e) => all | e.Contains | e.MayContain);
        if (source.Bake)
        {
            // Also a breaded product: a vegan cordon bleu may hold wheat protein under its breading.
            rest = line.PlantMays.Where(p => IsAnother(p.Entry)).Aggregate(rest, (all, p) => all | p.May);
        }

        return swap with
        {
            FixesTraits = swap.FixesTraits & ~(rest & GrainTraits),
            KeptPollen = PollenOf(source).Contains == FoodTraits.None
                ? others.Select(PollenOf).Aggregate(FoodTraits.None, (all, p) => all | p.Contains | p.May)
                : FoodTraits.None,
        };
    }

    private static bool IsOtherPart(TraitEntry entry, TraitEntry source, TraitMatch line) => source switch
    {
        { Coating: true } => !entry.Grain.HasFlag(GrainRole.Breading),
        { Bake: true } => !entry.Grain.HasFlag(GrainRole.Dough),
        // Crumbs are the breading of "panierte Nudeln mit Paniermehl", not its pasta. Without a coating the
        // other words mostly describe the flour ("Mehl mit Backpulver", "Brösel aus altem Brot").
        { Grain: GrainRole.Flour } when line.Entries.Any(e => e.Coating) =>
            entry.Bake
                ? !entry.Coating
                : (entry.Grain == GrainRole.None || entry.Grain.HasFlag(GrainRole.Whole))
                    && (entry.Contains | entry.MayContain).HasFlag(FoodTraits.Gluten),
        _ => entry.Bake,
    };

    private static (FoodTraits Contains, FoodTraits May) PollenOf(TraitEntry entry)
    {
        var (contains, may) = PollenKinds.Normalize(TreeNutKinds.Normalize(entry.Contains, entry.MayContain));
        return (contains & PollenKinds.All, may & PollenKinds.All);
    }

    /// <summary>
    /// Fructans come from the grain or from a food like onion or cashew, and a swap changes only one of them:
    /// a gluten-free one the grain ("<b>Zwiebel</b>brot" keeps its onion), any other one its own food
    /// ("<b>panierte</b> Zwiebelringe" keep their breading, unless the line calls it gluten-free, and
    /// "Cashewkerne mit <b>Zwiebeln</b>" their onion). It does not solve fructans the rest of the line still
    /// brings or may bring, nor the GOS of the chickpeas in "Kichererbsen mit <b>Nüssen</b>" or of the soy
    /// drink in "<b>Nussmus</b> und Sojadrink". A food with the same swap ("Cashewkerne und Pistazien") is
    /// replaced with it, and one that the line only offers instead is not cooked (<see cref="OnlyInAlternative"/>).
    /// </summary>
    private Substitution WithFodmapsOfTheRest(TraitEntry source, Substitution swap, TraitMatch line, string text)
    {
        if (swap.LabelCheck || swap.Fixes is not { } fixes || (fixes.Traits & (FoodTraits.Fructans | FoodTraits.Gos)) == FoodTraits.None)
        {
            return swap;
        }

        var changesGrain = fixes.Traits.HasFlag(FoodTraits.Gluten);
        var offeredInstead = OnlyInAlternative(swap.ToDisplay, swap.FromCanonical, text);

        bool IsOtherFood(TraitEntry entry)
        {
            return entry.Key != source.Key && entry.Alternatives.All(a => a.ToDisplay != swap.ToDisplay)
                && !IsDishOf(entry, source) && !DescribesTheNut(entry, source, text);
        }

        bool KeepsFructans(TraitEntry entry)
        {
            return entry.Contains.HasFlag(FoodTraits.Gluten)
                ? !changesGrain && line.Contains.HasFlag(FoodTraits.Gluten)
                : changesGrain || IsOtherFood(entry);
        }

        var others = line.EntriesInLine.Where(e => !offeredInstead.Contains(e.Key) && !e.Grain.HasFlag(GrainRole.Purpose)).ToList();
        // A food that only may bring a group leaves it open. Its fructans may be those of its grain, which a gluten-free swap changes.
        bool MayBring(TraitEntry entry, FoodTraits group)
        {
            return (entry.MayContain & line.MayContain).HasFlag(group) && IsOtherFood(entry);
        }

        bool BringsFructans(TraitEntry entry)
        {
            return entry.Contains.HasFlag(FoodTraits.Fructans)
                ? KeepsFructans(entry)
                : MayBring(entry, FoodTraits.Fructans) && !(changesGrain && (entry.Contains | entry.MayContain).HasFlag(FoodTraits.Gluten));
        }

        bool BringsGos(TraitEntry entry)
        {
            return entry.Contains.HasFlag(FoodTraits.Gos) ? IsOtherFood(entry) : MayBring(entry, FoodTraits.Gos);
        }

        var kept = (others.Any(BringsFructans) ? FoodTraits.Fructans : FoodTraits.None)
            | (others.Any(BringsGos) ? FoodTraits.Gos : FoodTraits.None);
        return (fixes.Traits & kept) == FoodTraits.None ? swap : swap with { Fixes = fixes with { Traits = fixes.Traits & ~kept } };
    }

    /// <summary>"Schnecken in <b>Knoblauch</b>-Kräuterbutter" is a dish whose fructans are those of the garlic in its name.</summary>
    private static bool IsDishOf(TraitEntry dish, TraitEntry source) =>
        dish.Mode == TraitMatchMode.Name && dish.Key.Split(' ') is { Length: > 1 } words && words.Contains(source.Key);

    /// <summary>"Cashewmus (aus <b>Cashewkernen</b>)" and "Nussmus (aus <b>Nüssen</b>)" name one food twice, "Cashewmus mit Cashewkernen" two.</summary>
    private bool DescribesTheNut(TraitEntry other, TraitEntry source, string text) =>
        ((other.Contains & source.Contains & (FoodTraits.Cashew | FoodTraits.Pistachio)) != FoodTraits.None
            || (TraitMatcher.NamesNoNut(other) && TraitMatcher.NamesNoNut(source)))
        && PartSeparatorRegex().Split(text).Select(p => traits.Match(p).EntriesInLine)
            .All(p => p.All(e => e.Key != other.Key) || p.Any(e => e.Key == source.Key));
}
