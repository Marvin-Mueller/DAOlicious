using DAOlicious.Data;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Recipes;

/// <summary>Names what a finished cooking took out of the pantry.</summary>
public static class CookedText
{
    /// <summary>More than this many rows are counted instead of named.</summary>
    private const int MaxNamed = 3;

    private const char Protected = '\u00a0';

    /// <summary>"800 g Kartoffeln, Rahm, +2".</summary>
    public static string TakenOut(CookedDish dish, Texts text)
    {
        ArgumentNullException.ThrowIfNull(dish);
        ArgumentNullException.ThrowIfNull(text);
        // Protected spaces: an amount never loses its unit or its food at a line break.
        var named = dish.TakenOut.Take(MaxNamed)
            .Select(t => $"{Pantry.Format([.. t.Taken.Select(Small)], text.Language.Culture).Replace(' ', Protected)}{Protected}{t.Before.Name}".Trim());
        var more = dish.TakenOut.Count - MaxNamed;
        return string.Join(", ", more > 0 ? named.Append($"+{more.ToString(text.Language.Culture)}") : named);
    }

    /// <summary>"400 g" instead of "0.4 kg": a pack at home counts in kilos, a pan does not.</summary>
    private static PantryAmount Small(PantryAmount taken) => taken switch
    {
        { Amount: < 1, Unit: "kg" } => new(taken.Amount * 1000, "g"),
        { Amount: < 1, Unit: "l" } => new(taken.Amount * 1000, "ml"),
        _ => taken,
    };
}
