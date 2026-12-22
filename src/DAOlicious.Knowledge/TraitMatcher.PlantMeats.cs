using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Meat words that name no meat, because a fish or a plant protein stands right in front of them:
/// "Lachssteak", "Tofu-Hack", "Quorn Chicken".
/// </summary>
public sealed partial class TraitMatcher
{
    private const FoodTraits AnyMeat = FoodTraits.Meat | MeatKinds.All;
    private const FoodTraits Seafood = FoodTraits.Fish | FoodTraits.Crustaceans | FoodTraits.Molluscs;

    /// <summary>Linking letters between a protein word and the cut ("Linse<b>n</b>schnitzel").</summary>
    private static readonly string[] CutLinks = ["", "n", "s", "e", "en"];

    /// <summary>
    /// A meat word right after a protein that is no meat, in the same word or the word before, is
    /// that protein. It loses its meat traits and its meat substitutes, but keeps those for its
    /// breading ("Fischnuggets"). One rule instead of a counter-entry per pair:
    /// a bare cut (<see cref="TraitEntry.Cut"/>) after fish, seafood or a plant protein, mince,
    /// sausage and the like (<see cref="TraitEntry.MeatForm"/>) after a plant protein, and every
    /// meat word, a species too, after a meat-free brand (<see cref="TraitEntry.MeatFree"/>).
    /// "Tofu, Hackfleisch" and "Tofu/Hackfleisch" are two foods, and so is what a mix joins
    /// ("Tofu-Hackfleisch-Mischung").
    /// </summary>
    private List<(TraitEntry Entry, int End)> WithoutMeatOfProteins(
        List<(TraitEntry Entry, int End)> found, string text, string canonical, string raw)
    {
        // The canonical name and the line as written are two texts, whatever ends the one and starts the other.
        List<int> gaps = [.. LooseGaps(DotInNameRegex().Replace($"{canonical} {raw}", " ")), Fold(canonical).Length];
        var meatFree = found.FindAll(f => f.Entry.MeatFree);
        var result = new List<(TraitEntry Entry, int End)>(found);
        foreach (var (match, index) in found.Select((f, i) => (f, i)).OrderBy(x => x.f.End))
        {
            var start = match.End - match.Entry.Key.Length;
            if (((match.Entry.Contains | match.Entry.MayContain) & AnyMeat) == FoodTraits.None)
            {
                continue;
            }

            string? GapAfter(int end)
            {
                return end <= start ? text[end..start] : null;
            }

            bool IsJoined(int end)
            {
                return !gaps.Any(g => g >= end && g < start);
            }

            var isDishOfBoth = DishOfBothRegex().IsMatch(text, match.End);

            if (meatFree.Any(p => GapAfter(p.End) is { } gap && FormGapRegex().IsMatch(gap) && IsJoined(p.End)))
            {
                // "Quorn Chicken Schnitzel": the brand reaches past its own words.
                result[index] = WithoutMeat(match);
                meatFree.Add(match);
            }
            else if (found.Any(p => IsProtein(p.Entry) && GapAfter(p.End) is { } gap
                && ((match.Entry.Cut && IsCutGap(gap) && (!p.Entry.Protein || IsJoined(p.End)))
                    || (match.Entry.MeatForm && !isDishOfBoth && p.Entry.Protein && FormGapRegex().IsMatch(gap) && IsJoined(p.End)))))
            {
                result[index] = WithoutMeat(match, match.Entry is { MeatForm: true, ByTitle: false } ? MeatBinders : FoodTraits.None);
            }
        }

        return result;
    }

    private static bool IsProtein(TraitEntry entry) =>
        (entry.Protein || (entry.Contains & Seafood) != FoodTraits.None) && (entry.Contains & AnyMeat) == FoodTraits.None;

    private static bool IsCutGap(string gap)
    {
        var letters = gap is [.. var rest, ' '] ? rest : gap;
        return CutLinks.Contains(letters, StringComparer.Ordinal) || OnlyCutsBetweenRegex().IsMatch(letters);
    }

    /// <summary>
    /// The match as the plant product it is. A sausage or patty needs something that holds it
    /// together, <paramref name="binders"/> says what that may be; plain mince does not.
    /// </summary>
    private static (TraitEntry Entry, int End) WithoutMeat((TraitEntry Entry, int End) match, FoodTraits binders = FoodTraits.None) =>
        (match.Entry with
        {
            Contains = match.Entry.Contains & ~AnyMeat,
            MayContain = (match.Entry.MayContain & ~AnyMeat) | binders,
            Species = false,
            OfPlant = true,
            Alternatives = [.. match.Entry.Alternatives.Where(a => a.FixesTraits != FoodTraits.None && (a.FixesTraits & AnyMeat) == FoodTraits.None)],
        }, match.End);

    /// <summary>What a meat substitute may be bound with, from the "plantSubstitutes" of traits.json.</summary>
    private FoodTraits MeatBinders =>
        _plantSubstitutes.Where(r => r.Keys is null && r.Replaces.HasFlag(FoodTraits.Meat)).Aggregate(FoodTraits.None, (all, r) => all | r.Binders);

    /// <summary>
    /// What may stand between the protein and the meat word: a linking ending and the kind of
    /// sausage or roast ("Tofu-<b>Grill</b>würstchen"). Never an animal, known or not.
    /// </summary>
    [GeneratedRegex(@"\A(?:n|s|e|en)? ?(?:(?:grill|brat|rost|curry|knack|weiss|brueh|koch|fleisch|hack|mini|wiener|frankfurter|nuernberger|thueringer|pulled|crispy) ?)?\z", RegexOptions.CultureInvariant)]
    private static partial Regex FormGapRegex();

    /// <summary>A dish or mix of both foods right behind the meat word: there the meat stays.</summary>
    [GeneratedRegex(@"\G[a-z]{0,2} ?(?:misch|gemisch|mix|pfanne|topf|eintopf|auflauf|curry|fuellung|sauce|sosse|spiess)", RegexOptions.CultureInvariant)]
    private static partial Regex DishOfBothRegex();

    /// <summary>The dot in a brand name ("planted.chicken").</summary>
    [GeneratedRegex(@"(?<=\p{L})\.(?=\p{L})", RegexOptions.CultureInvariant)]
    private static partial Regex DotInNameRegex();
}
