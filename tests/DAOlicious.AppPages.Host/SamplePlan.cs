using System.Globalization;
using DAOlicious.Data;

namespace DAOlicious.AppPages.Host;

/// <summary>The plan of one browser tab: it outlives the page, since the week and its sheets are pages of their own here.</summary>
internal sealed class SamplePlan
{
    /// <summary>A Wednesday, so the week has days that are over.</summary>
    public static readonly DateOnly Today = new(2026, 12, 23);

    /// <summary>The planned dishes.</summary>
    public List<PlannedMeal> Plan { get; set; } =
    [
        Planned(Today.AddDays(-2), MealSlot.Dinner, "bake"), Planned(Today, MealSlot.Lunch, "rice"), Planned(Today, MealSlot.Dinner, "soup"),
        Planned(Today.AddDays(1), MealSlot.Dinner, "soup"), Planned(Today.AddDays(2), MealSlot.Dinner, "trout"),
    ];

    /// <summary>Today's dish is in the diary.</summary>
    public bool Cooked { get; set; }

    /// <summary>A dish planned for everyone.</summary>
    /// <param name="day">Its day.</param>
    /// <param name="meal">Its meal.</param>
    /// <param name="recipe">The recipe's id.</param>
    public static PlannedMeal Planned(DateOnly day, MealSlot meal, string recipe) =>
        new(string.Create(CultureInfo.InvariantCulture, $"{recipe}-{day.Day}-{meal}"), day, meal, recipe, "", PartySelection.AllKey);
}
