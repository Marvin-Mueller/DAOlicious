using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>What a swap from <c>traits.json</c> leaves of the traits in a line that names more than one food.</summary>
public sealed partial class KnowledgeBase
{
    /// <summary>Traits with a rule of their own for the rest of the line (grain, nickel, pollen).</summary>
    private const FoodTraits SettledElsewhere = GrainTraits | FoodTraits.Nickel | PollenKinds.All;

    /// <summary>
    /// A swap replaces one food of the line, and another one keeps what it brings or may bring: coconut aminos for
    /// the soy sauce of "Sojasauce mit Tofu" leave the soy of the tofu. A food that takes the same swap is replaced
    /// with it, and so is one that names the same food ("Käse, Gouda"). Null when nothing is left that the swap settles. The lactose stays settled as for the curated
    /// swaps (<see cref="SettlingOnlyItsFood"/>).
    /// </summary>
    private Substitution? LeavingOtherTraits(Substitution swap, TraitEntry source, List<LineFood> foods, string line)
    {
        if (foods.Count < 2 || swap.Fixes is not { } fixes || (fixes.Traits & ~SettledElsewhere) == FoodTraits.None)
        {
            return swap;
        }

        bool TakesTheSwap(LineFood food)
        {
            return traits.Match(food.Name).HeadEntries.Any(e => e.Key == source.Key
                    || FamilyOf(e) == FamilyOf(source)
                    || e.Alternatives.Any(a => a.ToDisplay == swap.ToDisplay))
                // "blätterteig mit butter" is one entry for the whole pastry.
                || (source.Key.Contains(" mit ", StringComparison.Ordinal)
                    && source.Key.Split(' ').Contains(TraitMatcher.Fold(food.Name)));
        }

        var replaced = foods.FindAll(TakesTheSwap);
        if (replaced.Count == 0)
        {
            // "käsesauce und sojasauce-sauce": only as part of the line is the cheese a food to swap, not in its sauce alone.
            replaced = foods.FindAll(f => traits.Match(f.Name).Entries.Any(e => e.Key == source.Key));
        }

        var isOneFood = !JoinsFoods().IsMatch(line);
        var rest = foods
            .Where(f => !replaced.Contains(f) && !IsNoFurtherFood(f.Name)
                && !(isOneFood && replaced.Exists(r => IsKindOf(f, r) || IsKindOf(r, f))))
            .Select(f => PurposeBehind().Replace(f.Name, string.Empty) is var name && name == f.Name
                ? SingleProfile(f.Name, f.Text)?.ToLoad()
                : SingleProfile(name, name)?.ToLoad())
            .OfType<IngredientLoad>()
            .Aggregate(FoodTraits.None, (all, load) => all | load.AnyTraits);
        var left = fixes with { Traits = fixes.Traits & ~(rest & ~SettledElsewhere) };
        return left.Histamine || left.Lactose || left.Traits != FoodTraits.None ? swap with { Fixes = left } : null;
    }

    /// <summary>
    /// "200 g Käse, Gouda" and "Wein, Weißwein" name one food by its general word and its kind, which the parser
    /// joins with "und" like two foods. Only for words nobody uses for a food next to its own kind.
    /// </summary>
    private bool IsKindOf(LineFood kind, LineFood general) => TraitMatcher.Fold(general.Name) switch
    {
        "kaese" => traits.Match(kind.Name) is var cheese && (cheese.Contains | cheese.MayContain).HasFlag(FoodTraits.AnimalRennet),
        "nuss" or "nuesse" => traits.Match(kind.Name).Contains.HasFlag(FoodTraits.TreeNuts),
        "wurst" => traits.Match(kind.Name).HeadEntries.Any(e => e.Sausage),
        ("wein" or "fleisch" or "hackfleisch") and var word => TraitMatcher.Fold(kind.Name).EndsWith(word, StringComparison.Ordinal),
        _ => false,
    };

    /// <summary>A word in the line as it is written that puts a second food next to the first.</summary>
    [GeneratedRegex(@"(?<!\p{L})(?:und|mit|plus|sowie|samt|gefüllt|in)(?!\p{L})|[&+]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JoinsFoods();

    private static bool IsNoFurtherFood(string name) =>
        FoodInMedium.IsCutOfTheFood(name) || OfferedInstead().IsMatch(name) || PurposeInFront().IsMatch(name);

    /// <summary>"Milch, für den Milchreis": the parser joins what the food is for with "und".</summary>
    [GeneratedRegex(@"^(?:für|fürs|zum|zur|als|nach|statt|anstatt|anstelle|oder)\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PurposeInFront();

    /// <summary>"Mehl für den Hefeteig mit Milch": what the flour is for brings nothing.</summary>
    [GeneratedRegex(@"\s(?:für|fürs|zum|zur)\s.*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PurposeBehind();
}
