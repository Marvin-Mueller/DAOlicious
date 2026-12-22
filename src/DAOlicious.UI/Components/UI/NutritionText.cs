namespace DAOlicious.Web.Components.UI;

/// <summary>How nutrition values are rounded for display.</summary>
public static class NutritionText
{
    /// <summary>Whole number (energy).</summary>
    public static double Whole(decimal value) => (double)Math.Round(value, 0, MidpointRounding.AwayFromZero);
}
