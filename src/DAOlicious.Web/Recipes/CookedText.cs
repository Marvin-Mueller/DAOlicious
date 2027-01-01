using DAOlicious.Data;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Recipes;

/// <summary>Names what a finished cooking took out of the pantry.</summary>
public static class CookedText
{
    /// <summary>More than this many rows are counted instead of named.</summary>
    private const int MaxNamed = 3;

    private const char Protected = '\u00a0';

    /// <summary>The dish in the reader's language; the stored title when the recipe is gone or cannot be read.</summary>
    public static string Title(CookedDish dish, FailSafeRecipeQuery recipes, Texts text)
    {
        ArgumentNullException.ThrowIfNull(dish);
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(text);
        return recipes.GetById(dish.RecipeId, text.Language.Content)?.Title ?? dish.Title;
    }

    /// <summary>"800 g Kartoffeln, Rahm, +2".</summary>
    public static string TakenOut(CookedDish dish, Texts text)
    {
        ArgumentNullException.ThrowIfNull(dish);
        ArgumentNullException.ThrowIfNull(text);
        // Protected spaces: an amount never loses its unit or its food at a line break.
        return Named(dish.TakenOut, t => $"{Pantry.Format([.. t.Taken.Select(Small)], text.Language.Culture).Replace(' ', Protected)}{Protected}{t.Before.Name}".Trim(), text);
    }

    /// <summary>"Basmatireis, Butter, +2".</summary>
    public static string Opened(CookedDish dish, Texts text)
    {
        ArgumentNullException.ThrowIfNull(dish);
        ArgumentNullException.ThrowIfNull(text);
        return Named(dish.Opened, t => t.Before.Name, text);
    }

    private static string Named(IReadOnlyList<PantryTake> takes, Func<PantryTake, string> name, Texts text)
    {
        var more = takes.Count - MaxNamed;
        var named = takes.Take(MaxNamed).Select(name);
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
