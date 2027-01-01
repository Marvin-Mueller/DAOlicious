using DAOlicious.Web.Diary;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Household;

/// <summary>Which area the start page may ask about today (<see cref="AreaUses"/>), with what the areas hold.</summary>
public sealed class UnusedAreas(FeatureAreaStore areas, DiaryStore diary, MealPlanStore plan, ShoppingListStore list, AudienceResolver audiences)
{
    /// <summary>The area, or null. An answer about another one comes from a page that is out of date.</summary>
    public FeatureArea? Suggested() => areas.Used().Suggest(areas.Get(), audiences.Today(), Holds);

    /// <summary>What was entered counts as use wherever that happened, e.g. a meal after cooking.</summary>
    private bool Holds(FeatureArea area)
    {
        var from = audiences.Today().AddDays(-AreaUses.UnusedDays);
        return (area == FeatureArea.Diary && audiences.People.Any(p => diary.For(p.Id).Any(e => audiences.LocalDate(e.At) > from)))
            || (area == FeatureArea.WeekPlan && plan.GetAll().Any(m => m.Day > from))
            || (area == FeatureArea.Shopping && list.GetAll().Count > 0);
    }
}
