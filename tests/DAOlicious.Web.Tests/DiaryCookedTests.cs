using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Diary;

namespace DAOlicious.Web.Tests;

/// <summary>"Cooked" on the Today card logs a dish once per person and day (feature map, diary row).</summary>
public sealed class DiaryCookedTests
{
    private static readonly DateOnly Today = new(2026, 12, 9);
    private static readonly PersonProfile Kim = new("kim", "Kim", IntoleranceSettings.Default);
    private static readonly PersonProfile Robin = new("robin", "Robin", IntoleranceSettings.Default);

    private static DateOnly Utc(DateTimeOffset at) => DateOnly.FromDateTime(at.UtcDateTime);

    private static readonly PlannedMeal Curry = new("m1", Today, MealSlot.Dinner, "curry", "Gemüsecurry", "alle");

    private static DiaryEntry Meal(string person, string? recipe, DateOnly day, DiaryKind kind = DiaryKind.Meal) =>
        new("e", person, new DateTimeOffset(day.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero), kind, recipe);

    [Fact]
    public void Open_IsEveryoneWithoutThatDishToday_InPartyOrder()
    {
        Dictionary<string, IReadOnlyList<DiaryEntry>> diary = new()
        {
            ["kim"] = [Meal("kim", "curry", Today)],
            ["robin"] = [Meal("robin", "curry", Today.AddDays(-1)), Meal("robin", "rösti", Today)],
        };

        var open = CookedMeals.Open([Robin, Kim], id => diary[id], Curry, Utc);

        Assert.Equal([Robin], open);
    }

    [Fact]
    public void Open_IgnoresComplaintsAndFreeText()
    {
        IReadOnlyList<DiaryEntry> entries = [Meal("kim", null, Today), Meal("kim", "curry", Today, DiaryKind.Complaint)];

        var open = CookedMeals.Open([Kim], _ => entries, Curry, Utc);

        Assert.Equal([Kim], open);
    }

    [Fact]
    public void Open_TakesADishLoggedUnderItsTitle_AsLogged()
    {
        IReadOnlyList<DiaryEntry> entries = [Meal("kim", null, Today) with { Title = "Gemüsecurry" }];

        Assert.Empty(CookedMeals.Open([Kim], _ => entries, Curry, Utc));
        Assert.Equal([Kim], CookedMeals.Open([Kim], _ => entries, Curry with { RecipeTitle = "Rösti" }, Utc));
    }

    [Fact]
    public void Open_IsEmptyOnceEveryoneLoggedIt()
    {
        var open = CookedMeals.Open([Kim, Robin], id => [Meal(id, "curry", Today)], Curry, Utc);

        Assert.Empty(open);
    }
}
