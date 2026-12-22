using DAOlicious.Data;
using Microsoft.AspNetCore.Components;

namespace DAOlicious.App.Components.UI;

/// <summary>Base of the sheets that plan something for the day and meal in their address.</summary>
public abstract class PlanSlotView : HouseholdView
{
    /// <summary>The device's clock.</summary>
    [Inject] protected TimeProvider Time { get; set; } = null!;

    /// <summary>The day as the address has it.</summary>
    [SupplyParameterFromQuery(Name = "day")] public string? DayRaw { get; set; }

    /// <summary>The meal as the address has it.</summary>
    [SupplyParameterFromQuery(Name = "meal")] public string? MealRaw { get; set; }

    /// <summary>The device's today.</summary>
    protected DateOnly Today => DateOnly.FromDateTime(Time.GetLocalNow().DateTime);

    /// <summary>The day asked for; today when the address names none.</summary>
    protected DateOnly Day => PlanDays.Parse(DayRaw) ?? Today;

    /// <summary>The meal asked for; dinner when the address names none.</summary>
    protected MealSlot Meal => PlanDays.ParseMeal(MealRaw) ?? MealSlot.Dinner;
}
