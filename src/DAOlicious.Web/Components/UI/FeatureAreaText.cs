using DAOlicious.Web.Household;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Components.UI;

/// <summary>
/// Name and icon of each area of the app (ADR 0078), from the person's view: the
/// one place for them, used by the settings page, its row and the first-setup card.
/// </summary>
public static class FeatureAreaText
{
    /// <summary>The area's name, as the tab calls it where it has one.</summary>
    public static TextRef Name(FeatureArea area) => area switch
    {
        FeatureArea.WeekPlan => new TextRef("Area.WeekPlan"),
        FeatureArea.Shopping => new TextRef("Area.Shopping"),
        FeatureArea.Budget => new TextRef("Area.Budget"),
        FeatureArea.EatingOut => new TextRef("Area.EatingOut"),
        FeatureArea.Diary => new TextRef("Area.Diary"),
        FeatureArea.Nutrition => new TextRef("Area.Nutrition"),
        _ => throw new ArgumentOutOfRangeException(nameof(area)),
    };

    /// <summary>The area's icon: the one of its tab or of the thing it is about.</summary>
    public static string Icon(FeatureArea area) => area switch
    {
        FeatureArea.WeekPlan => "calendar",
        FeatureArea.Shopping => "bag",
        FeatureArea.Budget => "receipt",
        FeatureArea.EatingOut => "utensils",
        FeatureArea.Diary => "notebook",
        FeatureArea.Nutrition => "leaf",
        _ => throw new ArgumentOutOfRangeException(nameof(area)),
    };
}
