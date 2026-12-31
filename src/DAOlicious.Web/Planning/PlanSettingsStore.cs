using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Planning;

/// <summary>Household settings of the week plan and its money (docs/features/budget.md point 7).</summary>
/// <param name="WeeklyBudget">What the household wants to spend on a week's shopping; null = no budget.</param>
/// <param name="Currency">The household's currency when set by hand; null = worked out (<c>Purse</c>).</param>
/// <param name="BudgetCurrency">What the budget was set in, so another household currency converts it; null = not known.</param>
public sealed record PlanSettings(decimal? WeeklyBudget = null, string? Currency = null, string? BudgetCurrency = null)
{
    /// <summary>
    /// How far the week's shopping goes over the budget: only when there is a budget and the
    /// cost can be estimated (at least half of the items priced, docs/features/budget.md point 3); else null.
    /// </summary>
    public decimal? Over(ShoppingCost? cost) =>
        WeeklyBudget is { } budget && cost is { Estimable: true } known && known.Sum > budget ? known.Sum - budget : null;
}

/// <summary>
/// The week plan's household settings in <c>plan-settings.json</c> in the household's folder
/// (docs/features/budget.md point 7): one record, not a list, so <c>meal-plan.json</c> stays the list of meals.
/// A missing or empty file means no budget. Changes run under the household's gate (ADR 0027).
/// </summary>
public sealed class PlanSettingsStore(HouseholdFolder household)
{
    /// <summary>File name in the household's folder (in <c>DataFiles</c>, so backup and export carry it).</summary>
    public const string FileName = "plan-settings.json";

    private readonly Lock _gate = household.Gate;
    private readonly JsonListFile<PlanSettings> _file = household.ListFile<PlanSettings>(FileName);

    /// <summary>The current settings (defaults when nothing is stored).</summary>
    public PlanSettings Get()
    {
        lock (_gate)
        {
            return _file.Load(s => s is not null)?.FirstOrDefault() ?? new PlanSettings();
        }
    }

    /// <summary>Sets the weekly budget in the household's <paramref name="currency"/>, or removes it with null.</summary>
    public void SetBudget(decimal? budget, string? currency = null) =>
        Change(s => s with { WeeklyBudget = budget, BudgetCurrency = budget is null ? null : currency });

    /// <summary>
    /// Sets the household's currency, or lets the app work it out with null. A budget from before
    /// it had a currency was meant in the one so far (<paramref name="before"/>).
    /// </summary>
    public void SetCurrency(string? currency, string? before = null) =>
        Change(s => s with { Currency = currency, BudgetCurrency = s.BudgetCurrency ?? (s.WeeklyBudget is null ? null : before) });

    private void Change(Func<PlanSettings, PlanSettings> change)
    {
        lock (_gate)
        {
            _file.Save([change(Get())]);
        }
    }

    /// <summary>
    /// Reads a typed budget like a paid price ("120", "120.50", "CHF 120,50"): more than 0,
    /// below <see cref="PaidPrice.Max"/>, rounded to cents. Null when it is no such number.
    /// </summary>
    public static decimal? ParseBudget(string? text) => PaidPrice.TryParse(text, out var amount) ? amount : null;
}
