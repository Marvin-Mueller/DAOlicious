using DAOlicious.Domain;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Components.UI;

/// <summary>How nutrition values are rounded for display.</summary>
public static class NutritionText
{
    /// <summary>Whole number (energy).</summary>
    public static double Whole(decimal value) => (double)Math.Round(value, 0, MidpointRounding.AwayFromZero);

    /// <summary>Energy with an estimate in it, to 50 kcal: a finer number would look measured.</summary>
    public static double Rough(decimal value) => Whole(value / 50) * 50;

    /// <summary>The energy of a recipe's serving; a rough estimate says so.</summary>
    public static string Energy(NutritionPerServing serving, Texts texts)
    {
        ArgumentNullException.ThrowIfNull(serving);
        ArgumentNullException.ThrowIfNull(texts);
        var energy = Whole(serving.Values.EnergyKcal);
        return serving.Certainty == NutritionCertainty.Estimate ? texts["Nutrition.Kcal", energy] : texts["Nutrition.KcalRough", energy];
    }

    /// <summary>The energy of an estimated serving, always as a span.</summary>
    public static string Energy(NutrientSpan span, Texts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        var (low, high) = DishGuess.ShownEnergy(span);
        return texts["Nutrition.KcalSpan", low, high];
    }

    /// <summary>The energy of a logged meal: one number when calculated, a span when estimated from a photo.</summary>
    public static string Energy(MealNutrition meal, Texts texts)
    {
        ArgumentNullException.ThrowIfNull(meal);
        ArgumentNullException.ThrowIfNull(texts);
        return meal.Estimate is { } span ? Energy(span, texts) : texts["Nutrition.Kcal", Whole(meal.Values.EnergyKcal)];
    }
}
