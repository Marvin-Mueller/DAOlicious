using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>How a food suits one person, independent of any recipe.</summary>
public enum FoodFit
{
    /// <summary>Fine as it is.</summary>
    Fine = 0,

    /// <summary>Fine under a condition (<see cref="FoodCondition"/>), e.g. up to an amount.</summary>
    Depends = 1,

    /// <summary>Not fully checked for this person: never shown as fine (ADR 0074).</summary>
    Unchecked = 2,

    /// <summary>Better not.</summary>
    Avoid = 3,
}

/// <summary>What has to hold for a food that depends.</summary>
public enum FoodCondition
{
    /// <summary>Only really fresh (the person counts fish and meat as fresh).</summary>
    Fresh = 0,

    /// <summary>Up to the amount the person tolerates by their own experience.</summary>
    UpTo = 1,

    /// <summary>Little of it per serving (the person marked small amounts as fine).</summary>
    SmallAmount = 2,

    /// <summary>Only cooked (the person marked cooked food as fine).</summary>
    Cooked = 3,

    /// <summary>Depends on the product: the label decides.</summary>
    Label = 4,

    /// <summary>The histamine list is not sure about it.</summary>
    Uncertain = 5,
}

/// <summary>One food of the overview.</summary>
/// <param name="CanonicalName">Canonical (German) name: what the ingredient check finds it by.</param>
/// <param name="Name">Name to show.</param>
/// <param name="Department">Kind of food (<see cref="ShoppingDepartments"/>).</param>
/// <param name="Fit">How it suits the person.</param>
/// <param name="Conditions">What has to hold when it depends, otherwise empty.</param>
/// <param name="UpToGrams">The person's own amount for <see cref="FoodCondition.UpTo"/>.</param>
/// <param name="Concerns">Why it is better avoided, otherwise null.</param>
/// <param name="OwnExperience">Fine by the person's own experience although the list advises against it.</param>
/// <param name="Flag">The flag the answer is based on, for the reason text.</param>
public sealed record FoodEntry(
    string CanonicalName,
    string Name,
    string Department,
    FoodFit Fit,
    IReadOnlyList<FoodCondition> Conditions,
    int? UpToGrams,
    Concerns? Concerns,
    bool OwnExperience,
    FlaggedIngredientDto Flag);

/// <summary>
/// "What can I eat?" (docs/features/food-overview.md): the foods of the household's own recipes,
/// sorted for one person with the same rules as a recipe line (<see cref="VerdictRule"/>). Pure,
/// over the index of the ingredient check; it never lists a food only a rating list knows (ADR 0090).
/// </summary>
public static class FoodOverview
{
    /// <summary>Words and signs of a line that names several foods: no single answer fits it.</summary>
    private static readonly string[] SeveralFoods = [" oder ", " und ", " bzw", "/", ",", "(", "+"];

    /// <summary>Every food for this person, by name; a name that stands for several foods gets the strictest answer.</summary>
    public static IReadOnlyList<FoodEntry> For(
        IReadOnlyList<IngredientInfo> index, IntoleranceSettings settings, ContentLanguage? language = null)
    {
        ArgumentNullException.ThrowIfNull(index);
        ArgumentNullException.ThrowIfNull(settings);
        return [.. index
            .Where(IsSingleFood)
            .SelectMany(i => IngredientCatalog.FlagsOf(i).Select(f => Entry(i, f, settings, language ?? ContentLanguage.Original)))
            .GroupBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(Strictest)
            .OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    /// <summary>Whether a recipe holds an ingredient its list only knows as a group ("gemüse allgemein"): it is missing from the overview.</summary>
    public static bool LeavesOutGroups(IReadOnlyList<IngredientInfo> index)
    {
        ArgumentNullException.ThrowIfNull(index);
        return index.Any(IngredientCatalog.IsCollective);
    }

    /// <summary>The strictest answer; among several that depend, everything that has to hold.</summary>
    private static FoodEntry Strictest(IEnumerable<FoodEntry> sameName)
    {
        List<FoodEntry> entries = [.. sameName];
        var strictest = entries.MaxBy(e => e.Fit)!;
        return strictest.Fit != FoodFit.Depends
            ? strictest
            : strictest with
            {
                Conditions = [.. entries.SelectMany(e => e.Conditions).Distinct().Order()],
                UpToGrams = entries.Min(e => e.UpToGrams),
            };
    }

    private static bool IsSingleFood(IngredientInfo info) =>
        IngredientCatalog.IsFoodName(info)
        && !SeveralFoods.Any(s => info.CanonicalName.Contains(s, StringComparison.OrdinalIgnoreCase));

    private static FoodEntry Entry(IngredientInfo info, FlaggedIngredientDto flag, IntoleranceSettings settings, ContentLanguage language)
    {
        // The stored flag comes from one line of one recipe: its amount and cooking say nothing about the food.
        var food = RecipeEvaluation.ToDomain(flag) with { Doses = null, Grams = null, Heat = HeatState.Unknown };
        var upTo = settings.UpToFor(info.CanonicalName);
        var (fit, conditions) = Classify(food, settings, upTo);
        if (fit != FoodFit.Avoid && IsOpen(null))
        {
            // Their own experience closes the gap only up to the amount they know.
            var stillOpen = IsOpen(upTo);
            fit = stillOpen ? FoodFit.Unchecked : FoodFit.Depends;
            conditions = stillOpen ? [] : [.. conditions.Append(FoodCondition.UpTo).Distinct().Order()];
        }

        return new FoodEntry(
            info.CanonicalName,
            IngredientCatalog.FoodName(info, language),
            ShoppingDepartments.Normalize(info.Department),
            fit,
            conditions,
            conditions.Contains(FoodCondition.UpTo) ? upTo : null,
            fit == FoodFit.Avoid ? VerdictRule.ConcernsFor(food, [settings]) : null,
            fit == FoodFit.Fine && VerdictRule.IsLiftedByOwnExperience(food, [settings]),
            flag);

        bool IsOpen(int? grams)
        {
            return KnowledgeGapRule.Counts(food with { Grams = grams }, settings)
                || (info.LegacyOnly && !settings.Tolerates(info.CanonicalName, grams) && RecipeEvaluation.NeedsFullFlags([settings]));
        }
    }

    /// <summary>
    /// Fine without any condition, better not even with all of them, otherwise the fewest
    /// conditions that make it fine; the vaguest ones are given up first.
    /// </summary>
    private static (FoodFit Fit, IReadOnlyList<FoodCondition> Conditions) Classify(FlaggedIngredient food, IntoleranceSettings settings, int? upTo)
    {
        if (!IsProblem(food, settings, upTo, []))
        {
            return (FoodFit.Fine, []);
        }

        List<FoodCondition> needed = [.. Enum.GetValues<FoodCondition>()];
        if (IsProblem(food, settings, upTo, needed))
        {
            return (FoodFit.Avoid, []);
        }

        foreach (var condition in Enum.GetValues<FoodCondition>().Reverse())
        {
            List<FoodCondition> without = [.. needed.Where(c => c != condition)];
            if (!IsProblem(food, settings, upTo, without))
            {
                needed = without;
            }
        }

        return (FoodFit.Depends, needed);
    }

    /// <summary>Whether the food is a problem for the person when these conditions hold.</summary>
    private static bool IsProblem(FlaggedIngredient food, IntoleranceSettings settings, int? upTo, IReadOnlyList<FoodCondition> met)
    {
        var line = food with
        {
            Grams = met.Contains(FoodCondition.UpTo) ? upTo : null,
            Doses = met.Contains(FoodCondition.SmallAmount) ? AllSmall : null,
            Heat = met.Contains(FoodCondition.Cooked) ? HeatState.Heated : HeatState.Unknown,
            MayContain = met.Contains(FoodCondition.Label) ? FoodTraits.None : food.MayContain,
        };
        return VerdictRule.IsProblematic(line, settings with
        {
            AssumeFresh = settings.AssumeFresh && met.Contains(FoodCondition.Fresh),
            AvoidUncertainHistamine = settings.AvoidUncertainHistamine && !met.Contains(FoodCondition.Uncertain),
        });
    }

    /// <summary>Counts only where the person marked small amounts as fine (<see cref="IntoleranceSettings.SmallAmountsFine"/>).</summary>
    private static readonly Dictionary<FoodTraits, DoseClass> AllSmall = new() { [TraitDoseRule.Dosable] = DoseClass.Small };
}
