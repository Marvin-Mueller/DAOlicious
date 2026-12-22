using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Api;

namespace DAOlicious.App.Core;

/// <summary>
/// Shows the server's last answer with the changes still waiting on the device on top. Pure:
/// nothing has to be undone when the server refuses a change, it just no longer waits.
/// </summary>
internal static class PendingChanges
{
    /// <summary>The shopping list with ticks and own lines; a new own line comes last until the server sorted it in.</summary>
    public static AppShoppingListResponse On(AppShoppingListResponse list, IEnumerable<DeviceChange> changes)
    {
        List<ShoppingLine> lines = [.. list.Lines];
        foreach (var change in changes)
        {
            if (change is LineTicked tick && Find(lines, tick.Key) is >= 0 and var ticked)
            {
                lines[ticked] = lines[ticked] with { Done = tick.Done };
            }
            else if (change is LineAdded own)
            {
                var key = ShoppingList.KeyOf(own.Name);
                if (Find(lines, key) is >= 0 and var known)
                {
                    // Merged with a line of the same name, which is open again: something is left to buy.
                    lines[known] = lines[known] with { Done = false };
                }
                else
                {
                    lines.Add(new ShoppingLine(
                        key, own.Name.Trim(), "", [], [], NoSubstituteKnown: false, [], Done: false,
                        Department: ShoppingDepartments.Normalize(own.Department)));
                }
            }
        }

        return list with { Lines = lines };
    }

    /// <summary>The week plan with planned, removed and marked meals.</summary>
    public static AppWeekPlanResponse On(AppWeekPlanResponse plan, IEnumerable<DeviceChange> changes)
    {
        List<PlannedMeal> meals = [.. plan.Meals];
        // Planned again for the same meal, a dish keeps the entry it has; the other id then means that one.
        Dictionary<string, string> sameAs = [with(StringComparer.Ordinal)];
        foreach (var change in changes)
        {
            if (change is MealPlanned planned)
            {
                if (meals.FindIndex(planned.IsSameDish) is >= 0 and var known)
                {
                    meals[known] = meals[known] with { AudienceKey = planned.Party };
                    sameAs[planned.LocalId] = meals[known].Id;
                }
                else
                {
                    meals.Add(new PlannedMeal(planned.LocalId, planned.Day, planned.Meal, planned.RecipeId, planned.RecipeTitle, planned.Party));
                }
            }
            else if (change is MealRemoved removed)
            {
                _ = meals.RemoveAll(m => m.Id == sameAs.GetValueOrDefault(removed.MealId, removed.MealId));
            }
            else if (change is LeftoversSet set
                && meals.FindIndex(m => m.Id == sameAs.GetValueOrDefault(set.MealId, set.MealId)) is >= 0 and var marked)
            {
                meals[marked] = meals[marked] with { Leftovers = set.Leftovers, CookedIn = set.Leftovers ? meals[marked].CookedIn : null };
            }
        }

        return plan with { Meals = [.. meals.OrderBy(m => m.Day).ThenBy(m => m.Meal)] };
    }

    /// <summary>The diaries with logged and removed entries, newest first.</summary>
    public static AppDiaryResponse On(AppDiaryResponse diary, IEnumerable<DeviceChange> changes)
    {
        List<DiaryEntry> entries = [.. diary.Entries];
        foreach (var change in changes)
        {
            if (change is DiaryAdded added && !entries.Exists(e => e.Id == added.EntryId))
            {
                var entry = added.Entry;
                entries.Add(new DiaryEntry(
                    added.EntryId, entry.PersonId ?? "", entry.At, entry.Kind, entry.RecipeId, added.RecipeTitle ?? entry.Text,
                    Complaints: entry.Complaints, Strength: entry.Strength, Note: entry.Note));
            }
            else if (change is DiaryRemoved removed)
            {
                _ = entries.RemoveAll(e => e.Id == removed.EntryId);
            }
        }

        return diary with { Entries = [.. entries.OrderByDescending(e => e.At)] };
    }

    private static int Find(List<ShoppingLine> lines, string key) => lines.FindIndex(l => l.Key == key);
}
