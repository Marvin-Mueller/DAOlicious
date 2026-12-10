using DAOlicious.Web.Household;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Components.UI;

/// <summary>
/// Name and one-line hint of each area of the app (ADR 0078), from the person's view: the
/// one place for these labels, used by the settings page, its row and the first-setup card.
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

    /// <summary>What the area holds, in a few words.</summary>
    public static TextRef Hint(FeatureArea area) => area switch
    {
        FeatureArea.WeekPlan => new TextRef("Area.WeekPlan.Hint"),
        FeatureArea.Shopping => new TextRef("Area.Shopping.Hint"),
        FeatureArea.Budget => new TextRef("Area.Budget.Hint"),
        FeatureArea.EatingOut => new TextRef("Area.EatingOut.Hint"),
        FeatureArea.Diary => new TextRef("Area.Diary.Hint"),
        FeatureArea.Nutrition => new TextRef("Area.Nutrition.Hint"),
        _ => throw new ArgumentOutOfRangeException(nameof(area)),
    };
}
