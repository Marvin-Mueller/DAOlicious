using DAOlicious.Domain;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Operations;

namespace DAOlicious.Web.Household;

/// <summary>Reads from a household's own stores whether it is new and what it has done (ADR 0099).</summary>
public static class HouseholdSettling
{
    /// <summary>Signing up writes these before anyone has opened a page.</summary>
    private static readonly string[] FromSignUp = [Accounts.AccountStore.FileName, FeatureAreaStore.FileName];

    /// <summary>True while the household has stored nothing but its people.</summary>
    public static bool IsNew(HouseholdFolder folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        return !DataFiles.NextToProfiles.Except(FromSignUp, StringComparer.Ordinal).Any(f => File.Exists(folder.PathOf(f)));
    }

    /// <summary>What the household has cooked and which of the waiting parts it already uses.</summary>
    public static SettlingTraces Traces(HouseholdStores home)
    {
        ArgumentNullException.ThrowIfNull(home);
        var people = home.People.GetAll();
        var entries = people.SelectMany(p => home.Diary.For(p.Id)).ToList();
        var dishes = home.Extras.GetAll().Values
            .Where(e => e.Tried is { Count: > 0 } || e.Ratings is { Count: > 0 })
            .Select(e => e.RecipeId)
            .Concat(entries.Where(e => e.Kind == DiaryKind.Meal).Select(e => e.RecipeId).OfType<string>())
            .Distinct(StringComparer.Ordinal)
            .Count();

        var used = SettlingRule.All.Select(r => r.Part).Where(part => part switch
        {
            SettlingPart.Diary => entries.Count > 0,
            SettlingPart.WeekPlan => home.MealPlan.GetAll().Count > 0,
            SettlingPart.Nutrition => people.Any(p => p.ListScore != ListScore.None),
            SettlingPart.Budget => home.Prices.All().Count > 0 || home.PlanSettings.Get().WeeklyBudget is not null,
            SettlingPart.Pantry => home.Pantry.All().Count > 0,
            _ => false,
        });
        return new(dishes, [.. used]);
    }
}
