using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>Children count part of a portion in the week plan and its shopping, like on the recipe page (docs/plans/kids.md).</summary>
public sealed partial class MealPlanEndpointsTests
{
    /// <summary>Everyone: Marvin and Robin (adults) and a toddler, half a portion: 2.5 portions.</summary>
    private void AddToddlerAndStew()
    {
        _ = _people.Save(null, "Mia", IntoleranceSettings.Default, ageGroup: AgeGroup.Toddler);
        _query.Setup("eintopf", new RecipeDetail(
            "eintopf", "Kartoffeleintopf", "manual", Verdict.Green, false,
            [new("800 g Kartoffeln", "kartoffel", 800, "g", "Defining")], [], [])
        { Servings = 4 });
    }

    [Fact]
    public async Task WeekToShopping_ChildCountsPartOfAPortion()
    {
        AddToddlerAndStew();
        _ = _plan.Add(_today, MealSlot.Dinner, "eintopf", "Kartoffeleintopf", AudienceResolver.AllKey, _today);

        _ = await PostAsync("/woche", "/woche/einkauf", new() { [MealPlanEndpoints.WeekParam] = Iso(_today) });

        // 2.5 portions are bought as 3 of 4, not as 3 full people plus rounding up to 4.
        var entries = _list.GetAll();
        Assert.Contains(ShoppingList.Merge(entries), l => l.Name == "Kartoffeln" && l.Quantity == "600 g");
        Assert.All(entries, e => Assert.Equal(3, e.Portions));
    }

    [Fact]
    public async Task CookOnce_HintCountsChildPortions()
    {
        AddToddlerAndStew();
        var tomorrow = _today.AddDays(1);
        _ = _plan.Add(_today, MealSlot.Dinner, "eintopf", "Kartoffeleintopf", AudienceResolver.AllKey, _today);
        _ = _plan.Add(tomorrow, MealSlot.Dinner, "eintopf", "Kartoffeleintopf", AudienceResolver.AllKey, _today);
        _ = await MarkLeftoversAsync(Assert.Single(_plan.GetAll(), m => m.Day == tomorrow).Id, tomorrow);

        var week = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/woche?ab={Iso(_today)}", UriKind.Relative)));
        _ = await PostAsync("/woche", "/woche/einkauf", new() { [MealPlanEndpoints.WeekParam] = Iso(_today) });

        // Two meals of 2.5 portions: one pot of 5 portions, not 6.
        Assert.Contains("Koch gleich 5 Portionen, der Rest ist für morgen.", week, StringComparison.Ordinal);
        Assert.Contains(ShoppingList.Merge(_list.GetAll()), l => l.Name == "Kartoffeln" && l.Quantity == "1000 g");
    }

    [Fact]
    public async Task WeekToShopping_BigAppetiteCountsMoreThanAPortion()
    {
        // Marvin and Robin plus Kim, who eats rather a lot (docs/plans/kids.md, amendment "Appetite"): 3.25 portions.
        _ = _people.Save(null, "Kim", IntoleranceSettings.Default, appetite: Appetite.Big);
        _query.Setup("eintopf", new RecipeDetail(
            "eintopf", "Kartoffeleintopf", "manual", Verdict.Green, false,
            [new("800 g Kartoffeln", "kartoffel", 800, "g", "Defining")], [], [])
        { Servings = 4 });
        _ = _plan.Add(_today, MealSlot.Dinner, "eintopf", "Kartoffeleintopf", AudienceResolver.AllKey, _today);

        _ = await PostAsync("/woche", "/woche/einkauf", new() { [MealPlanEndpoints.WeekParam] = Iso(_today) });

        // Three people, but 3.25 portions: bought as 4 of 4.
        Assert.Contains(ShoppingList.Merge(_list.GetAll()), l => l.Name == "Kartoffeln" && l.Quantity == "800 g");
    }
}
