using System.Collections.Frozen;
using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Milk products that only the rest of the line names ("Paneer, in Ghee gebraten"), next to the food of the name.</summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// The foods of the name and the milk products behind its comma or in its bracket. A swap for one of them leaves the
    /// others in the dish, wherever they stand: oil for the ghee takes no milk out of the paneer. Only the foods of the
    /// name when the rest of the line adds none.
    /// </summary>
    private List<LineFood> WithDairyBeside(List<LineFood> sideBySide, string canonicalName, string line)
    {
        List<LineFood> foods = [.. (sideBySide.Count > 0 ? sideBySide : [new(canonicalName, canonicalName)]).SelectMany(DairyApart)];
        // "mürbeteig mit butter" is one entry that stands for both.
        var known = foods.SelectMany(f => traits.Match(f.Name).Entries)
            .SelectMany(e => e.Key.Split(" mit ").SelectMany(p => traits.Match(p).Entries).Append(e))
            .Select(e => e.Key)
            .ToHashSet(StringComparer.Ordinal);

        // "Hüttenkäse (körniger Frischkäse)", "Joghurt (Skyr)": another name of the food in front of the bracket.
        foreach (Match bracket in OtherNameInBracket().Matches(line))
        {
            var (front, part) = (traits.Match(bracket.Groups["front"].Value), bracket.Groups["name"].Value.Trim());
            if (IsNewDairy(part) && IsMilkFat(front) == IsMilkFat(traits.Match(part))
                && foods.FindIndex(f => traits.Match(f.Name).Entries.Any(e => front.HeadEntries.Contains(e))) is var named and >= 0)
            {
                foods[named] = foods[named] with { Name = $"{foods[named].Name} {part}" };
                Know(part);
            }
        }

        // "Käse, z. B. Camembert", "Weichkäse, Brie": a kind of the food in front, which the same swap replaces. Of several
        // kinds ("Käse: Raclette, Camembert") each is a food of its own, and the swap for one leaves the others.
        var kinds = PartsOf([line]).Where(IsNewDairy)
            .Select(part => (Kind: new LineFood(part, part), General: foods.Find(f => IsKindOf(new(part, part), f) && IsNamedAsKind(new(part, part), f, foods, line))))
            .Where(k => k.General is not null)
            .ToList();
        foreach (var (kind, general) in kinds.Where(k => IsNewDairy(k.Kind.Name)))
        {
            var at = foods.IndexOf(general!);
            if (kinds.Count == 1 && !foods.Exists(f => IsKindOf(f, general!)))
            {
                foods[at] = general! with { Name = $"{general.Name} {kind.Name}" };
            }
            else
            {
                foods.Insert(at + 1, kind);
            }

            Know(kind.Name);
        }

        // An example or a choice ("z. B. Schmand") is no further food of the dish, one that comes on top ("z. B. mit Camembert") is.
        var added = ForWhat().Replace(ExampleOnTop().Replace(MadeIntoIt().Replace(line, string.Empty), " mit "), string.Empty);
        foreach (var part in PartsOf([NoFurtherFood().Replace(added, string.Empty)]).Where(IsNewDairy))
        {
            foods.Add(new(part, part));
            Know(part);
        }

        return foods;

        bool IsNewDairy(string part)
        {
            return traits.Match(part) is { HeadEntries: { Count: > 0 } heads }
                // Only what surely holds milk: "3,5 % Fett" says how fat the milk is and is no second food.
                && heads.Any(e => e.Contains.HasFlag(FoodTraits.Milk))
                && !heads.Any(e => known.Contains(e.Key));
        }

        void Know(string part)
        {
            known.UnionWith(traits.Match(part).Entries.Select(e => e.Key));
        }
    }

    /// <summary>
    /// The milk products a name joins without a word: "Raclette; Ghee", "Käse: Raclette", "Gorgonzola-Mascarpone". One food
    /// stays one: "Gouda-Käse" names its kind, and "Sahne-Joghurt" says what the yoghurt is made with.
    /// </summary>
    private IEnumerable<LineFood> DairyApart(LineFood food)
    {
        bool IsDairy(string part)
        {
            return traits.Match(part).HeadEntries.Any(e => e.Contains.HasFlag(FoodTraits.Milk));
        }

        bool IsTwoFoods(string front, string back)
        {
            return !MadeWithOrKindOf().IsMatch($"{front}-{back}") && !IsKindOf(new LineFood(front, front), new LineFood(back, back));
        }

        var parts = food.Name.Split([';', ':'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .SelectMany(p => p.Split('-') is [var front, var back] && IsDairy(front) && IsDairy(back) && IsTwoFoods(front, back) ? [front, back] : new[] { p })
            .Select(p => JoinInFront().Replace(p, string.Empty))
            .ToList();
        return parts.Count(IsDairy) < 2 ? [food] : parts.Select(p => new LineFood(p, p));
    }

    /// <summary>
    /// A swap for a milk product that is none of the foods in the dish, because the line names it as an example
    /// ("Raclette, z. B. Camembert"): it leaves the milk and the lactose of the foods that are.
    /// </summary>
    private Substitution? LeavingDairyOfTheName(Substitution? swap, TraitEntry source, List<LineFood> foods, TraitMatch match, string line)
    {
        if (swap?.Fixes is not { } fixes || !(fixes.Lactose || fixes.Traits.HasFlag(FoodTraits.Milk))
            // "blätterteig mit butter" is one entry for both foods, so no single one has it.
            || source.Key.Contains(" mit ", StringComparison.Ordinal)
            || foods.Exists(f => traits.Match(f.Name).Entries.Any(e => e.Key == source.Key || e.Alternatives.Any(a => a.ToDisplay == swap.ToDisplay))))
        {
            return swap;
        }

        var rest = foods.Aggregate(FoodTraits.None, (all, f) => all | LeftIn(f, match, line));
        var left = fixes with
        {
            Traits = fixes.Traits & ~(rest & ~SettledElsewhere),
            Lactose = fixes.Lactose && foods.TrueForAll(f => SureLactoseOf(f) == LactoseLoad.None),
        };
        return left.Histamine || left.Lactose || left.Traits != FoodTraits.None ? swap with { Fixes = left } : null;
    }

    /// <summary>The same for a curated swap: margarine for the butter of "Butter; Paneer" leaves the milk of the paneer.</summary>
    private Substitution? LeavingMilkBeside(Substitution swap, List<LineFood> foods, Func<string, bool> isItsFood)
    {
        if (swap.Fixes is not { } fixes || !fixes.Traits.HasFlag(FoodTraits.Milk)
            || foods.TrueForAll(f => isItsFood(f.Name) || !traits.Match(f.Name).Contains.HasFlag(FoodTraits.Milk)))
        {
            return swap;
        }

        var left = fixes with { Traits = fixes.Traits & ~FoodTraits.Milk };
        return left.Histamine || left.Lactose || left.Traits != FoodTraits.None ? swap with { Fixes = left } : null;
    }

    private static IEnumerable<string> PartsOf(IEnumerable<string> texts) =>
        texts.SelectMany(t => PartBreak().Split(t))
            .Select(p => PreparationWords.Split(AmountOfPart().Replace(p, string.Empty).Trim()).Food.Trim(' ', '.', ':'))
            .Where(p => p.Length > 0);

    /// <summary>"Manchego (Butter)" can only mean a cheese in fat, never two names of one food.</summary>
    private static bool IsMilkFat(TraitMatch food) => food.HeadEntries.Any(e => MilkFats.Contains(e.Key) || (e.AlternativesOf is { } of && MilkFats.Contains(of)));

    private static readonly FrozenSet<string> MilkFats = FrozenSet.Create(StringComparer.Ordinal, "butter", "butterschmalz", "ghee");

    /// <summary>A bracket with one name in it: no list, no amount and no word that joins a food.</summary>
    [GeneratedRegex(@"(?<front>[^,;()]*\p{L})\s*\((?<name>(?:(?!(?<!\p{L})(?:mit|und|plus|sowie|dazu|samt|in|auf|gefüllt|belegt|für|zum|zur)(?!\p{L}))[^(),;&+\d])+)\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OtherNameInBracket();

    /// <summary>"Sahne-Joghurt", "Butter-Käse", "Mozzarella-Käse"; "Gorgonzola-Sahne" and "Butter-Camembert" are two foods.</summary>
    [GeneratedRegex(@"^(?:(?:milch|vollmilch|buttermilch|rahm|sahne|butter)-(?:milch|joghurt|jogurt|quark|eis|frischkäse|käse)|.+-käse)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MadeWithOrKindOf();

    [GeneratedRegex(@"^(?:dazu|und|mit|plus|sowie|samt)\s+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JoinInFront();

    /// <summary>"Butter für 1 Käsekuchen", "Quark für 2 kleine Quiches": what the food is for does not lie next to it.</summary>
    [GeneratedRegex(@"(?<!\p{L})fürs?\s+(?:(?!(?<!\p{L})(?:mit|und|plus|sowie|dazu|samt|in|auf|oder)(?!\p{L}))(?:[^,;()+&/]|[,/](?=\d)))+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ForWhat();

    [GeneratedRegex(@"(?<!\p{L})(?:z\.?\s?B\.?|zum\s+Beispiel|etwa|beispielsweise)\s+(?:mit|in|auf)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ExampleOnTop();

    [GeneratedRegex(@"[,;()+&/]|(?<!\p{L})(?:und|oder|mit|plus|sowie|dazu|samt|in|auf|unter|zum|zur|für|aus|vom|von|z\.\s?B\.?)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PartBreak();

    [GeneratedRegex(@"^\s*(?:ca\.?\s*|etwa\s+)?[\d.,/½¼¾-]+\s*(?:(?:g|kg|ml|cl|dl|l|el|tl|pck|stk|stück|tassen?|becher|kugeln?|scheiben?|prisen?)\.?(?!\p{L}))?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AmountOfPart();
}
