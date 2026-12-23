using DAOlicious.Domain;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.EatingOut;

/// <summary>The one line under a dish that says why it is "probably not" or what to ask about.</summary>
public static class DishWhy
{
    /// <summary>Named points first, then the likely ones; without any, how the dish is made.</summary>
    public static string Line(DishEstimateResult estimate, Texts texts)
    {
        ArgumentNullException.ThrowIfNull(estimate);
        ArgumentNullException.ThrowIfNull(texts);
        var described = estimate.Points.Where(p => !p.Likely).Select(p => p.Name).Distinct().ToList();
        var likely = estimate.Points.Where(p => p.Likely).Select(p => p.Name).Distinct().ToList();
        return (described.Count, likely.Count) switch
        {
            (0, 0) => texts["Menu.Why.HowMade"],
            (_, 0) => texts["Menu.Why.Described", TextRef.List(described)],
            (0, _) => texts["Menu.Why.Likely", TextRef.List(likely)],
            _ => texts["Menu.Why.Both", TextRef.List(described), TextRef.List(likely)],
        };
    }
}
