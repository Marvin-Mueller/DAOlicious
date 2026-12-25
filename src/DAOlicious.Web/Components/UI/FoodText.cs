using DAOlicious.Data;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Components.UI;

/// <summary>Wording for how a single food suits a person (docs/features/food-overview.md).</summary>
public static class FoodText
{
    /// <summary>What has to hold for a food to be fine ("only very fresh, up to 50 g per serving").</summary>
    public static string Conditions(this Texts t, IEnumerable<FoodCondition> conditions, int? upToGrams)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(conditions);
        return string.Join(", ", conditions.Select(c => c switch
        {
            FoodCondition.Fresh => t["Foods.If.Fresh"],
            FoodCondition.UpTo => t["Foods.If.UpTo", upToGrams ?? 0],
            FoodCondition.SmallAmount => t["Foods.If.SmallAmount"],
            FoodCondition.Cooked => t["Foods.If.Cooked"],
            FoodCondition.Label => t["Foods.If.Label"],
            FoodCondition.Uncertain => t["Foods.If.Uncertain"],
            _ => t["Foods.If.Uncertain"],
        }));
    }
}
