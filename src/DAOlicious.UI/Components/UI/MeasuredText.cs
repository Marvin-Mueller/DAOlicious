using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Components.UI;

/// <summary>
/// The measured histamine values under a "Why?" reason (ADR 0075): what studies found in the food
/// group, per serving when the ingest knows the grams, otherwise per kilogram. Pure texts from the
/// stored flag; a detail next to the SIGHI rating, never a reason of its own.
/// </summary>
public static class MeasuredText
{
    /// <summary>
    /// "Histamine in raw milk cheese, per serving" with typical and highest amount and the
    /// number of samples as facts of their own. Null when the flag has no measured values or histamine does not matter
    /// for the audience.
    /// </summary>
    public static MeasuredFacts? Measured(this Texts t, FlaggedIngredientDto flag, bool histamineMatters)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(flag);
        if (!histamineMatters || flag.HistamineMeasured is not { } m || GroupName(t, m.Group) is not { } group)
        {
            return null;
        }

        var perServing = MeasuredHistamine.Milligrams(m.Typical, flag.Grams) is { } typical
            && MeasuredHistamine.Milligrams(m.Max, flag.Grams) is { } max
            ? (typical, max)
            : ((decimal, decimal)?)null;
        var (low, high) = perServing ?? (m.Typical, m.Max);
        var title = (perServing is not null, IsDrink(m.Group)) switch
        {
            (true, _) => t["Why.Measured.Serving", group],
            (false, true) => t["Why.Measured.Litre", group],
            (false, false) => t["Why.Measured.Kg", group],
        };
        return new MeasuredFacts(title,
        [
            (m.Median is not null ? t["Why.Measured.Typical"] : t["Why.Measured.Mean"], Amount(t, low)),
            (t["Why.Measured.Max"], Amount(t, high)),
            (t["Why.Measured.Samples"], m.Samples.ToString(t.Language.Culture)),
        ]);
    }

    /// <summary>
    /// "0.4 mg", "under 0.1 mg" or "not detected": one decimal below 10 mg, whole milligrams above.
    /// Rounded first, so 9.96 mg reads "10 mg", not "10.0 mg".
    /// </summary>
    public static string Amount(Texts t, decimal mg)
    {
        ArgumentNullException.ThrowIfNull(t);
        if (mg <= 0)
        {
            return t["Why.Measured.NotDetected"];
        }

        if (mg < 0.1m)
        {
            return t["Why.Measured.UnderTenth", 0.1m.ToString("0.0", t.Language.Culture)];
        }

        var tenths = Math.Round(mg, 1, MidpointRounding.AwayFromZero);
        return tenths switch
        {
            < 10 => t["Why.Measured.Mg", tenths.ToString("0.0", t.Language.Culture)],
            _ => t["Why.Measured.Mg", Math.Round(mg, 0, MidpointRounding.AwayFromZero).ToString("0", t.Language.Culture)],
        };
    }

    /// <summary>Drink groups: the sources give mg per litre, not per kilogram.</summary>
    private static bool IsDrink(string group) => group is "beer" or "white-wine" or "red-wine" or "sparkling-wine" or "fortified-wine";

    /// <summary>The food group as the studies name it; null for a group this app version does not know.</summary>
    public static string? GroupName(Texts t, string group)
    {
        ArgumentNullException.ThrowIfNull(t);
        return group switch
        {
            "raw-milk-cheese" => t["Why.Measured.Group.RawMilkCheese"],
            "pasteurised-milk-cheese" => t["Why.Measured.Group.PasteurisedCheese"],
            "unripened-cheese" => t["Why.Measured.Group.FreshCheese"],
            "dry-fermented-sausage" => t["Why.Measured.Group.DrySausage"],
            "cured-meat" => t["Why.Measured.Group.CuredMeat"],
            "cooked-meat" => t["Why.Measured.Group.CookedMeat"],
            "fresh-fish" => t["Why.Measured.Group.FreshFish"],
            "canned-fish" => t["Why.Measured.Group.CannedFish"],
            "semi-preserved-fish" => t["Why.Measured.Group.SemiPreservedFish"],
            "beer" => t["Why.Measured.Group.Beer"],
            "white-wine" => t["Why.Measured.Group.WhiteWine"],
            "red-wine" => t["Why.Measured.Group.RedWine"],
            "spinach" => t["Why.Measured.Group.Spinach"],
            "aubergine" => t["Why.Measured.Group.Aubergine"],
            "tomato" => t["Why.Measured.Group.Tomato"],
            "crushed-tomato" => t["Why.Measured.Group.CrushedTomato"],
            "ketchup" => t["Why.Measured.Group.Ketchup"],
            "fish-sauce" => t["Why.Measured.Group.FishSauce"],
            "dried-anchovies" => t["Why.Measured.Group.DriedAnchovies"],
            "fermented-vegetables" => t["Why.Measured.Group.FermentedVegetables"],
            "acid-curd-cheese" => t["Why.Measured.Group.AcidCurdCheese"],
            "yoghurt" => t["Why.Measured.Group.Yoghurt"],
            "sparkling-wine" => t["Why.Measured.Group.SparklingWine"],
            "fortified-wine" => t["Why.Measured.Group.FortifiedWine"],
            _ => null,
        };
    }
}

/// <summary>Measured values as separate facts: what was measured, then a label and a value each.</summary>
/// <param name="Title">"Histamine in raw milk cheese, per serving".</param>
/// <param name="Rows">Label and value, e.g. "at most" and "7.8 mg".</param>
public sealed record MeasuredFacts(string Title, IReadOnlyList<(string Label, string Value)> Rows);
