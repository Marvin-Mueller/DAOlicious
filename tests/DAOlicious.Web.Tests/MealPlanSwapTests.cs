using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Recipes;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>"Another dish" on the week plan, end to end (docs/features/week-fill.md).</summary>
public sealed partial class MealPlanEndpointsTests
{
    private void SeedDinner(string id)
    {
        _query.Items.Add(new RecipeListItem(id, id, "manual", Verdict.Green, false, [], Tags: ["hauptgericht"]));
        _query.Setup(id, new RecipeDetail(id, id, "manual", Verdict.Green, false, [], [], [], Tags: ["hauptgericht"]));
    }

    [Fact]
    public async Task Swap_BringsAnotherDish_KeepsTheParty_AndCanBeTakenBack()
    {
        SeedDinner("Linsencurry");
        SeedDinner("Kartoffelgratin");
        Assert.True(_plan.Add(_today, MealSlot.Dinner, "Linsencurry", "Linsencurry", _robin.Id, _today));
        var id = _plan.GetAll()[0].Id;
        var week = MealPlanEndpoints.WeekUrl(_today);

        var resp = await PostAsync(week, WeekSwapEndpoints.Path, new() { ["id"] = id });

        var meal = Assert.Single(_plan.GetAll());
        Assert.Equal((id, "Kartoffelgratin", _robin.Id, _today, MealSlot.Dinner), (meal.Id, meal.RecipeId, meal.AudienceKey, meal.Day, meal.Meal));
        Assert.Equal(["Linsencurry"], meal.SwappedAway);
        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(resp.Headers.Location));
        Assert.Contains("Statt Linsencurry", page, StringComparison.Ordinal);

        resp = await PostAsync(week, WeekSwapEndpoints.Path, new() { ["id"] = id, [WeekSwapEndpoints.BackField] = "Linsencurry", [WeekSwapEndpoints.CameParam] = "Kartoffelgratin" });

        Assert.Equal(week, resp.Headers.Location?.OriginalString);
        meal = Assert.Single(_plan.GetAll());
        Assert.Equal("Linsencurry", meal.RecipeId);
        Assert.Null(meal.SwappedAway);
    }

    [Fact]
    public async Task ASwap_CannotBeTakenBack_OnceTheMealHasChanged()
    {
        SeedDinner("Linsencurry");
        SeedDinner("Kartoffelgratin");
        Assert.True(_plan.Add(_today, MealSlot.Dinner, "Linsencurry", "Linsencurry", _robin.Id, _today));
        var id = _plan.GetAll()[0].Id;
        var week = MealPlanEndpoints.WeekUrl(_today);
        var swapped = (await PostAsync(week, WeekSwapEndpoints.Path, new() { ["id"] = id })).Headers.Location;
        Dictionary<string, string> back = new() { ["id"] = id, [WeekSwapEndpoints.BackField] = "Linsencurry", [WeekSwapEndpoints.CameParam] = "Kartoffelgratin" };

        // Cooked ahead for tomorrow meanwhile: the next day lives on this dish.
        Assert.True(_plan.Add(_today.AddDays(1), MealSlot.Dinner, "Kartoffelgratin", "Kartoffelgratin", _robin.Id, _today));
        _plan.SetLeftovers(_plan.GetAll().Single(m => m.Id != id).Id, true, _today);
        Assert.DoesNotContain("Statt Linsencurry", WebUtility.HtmlDecode(await _client.GetStringAsync(swapped)), StringComparison.Ordinal);
        _ = await PostAsync(week, WeekSwapEndpoints.Path, back);
        Assert.Equal("Kartoffelgratin", _plan.GetAll().Single(m => m.Id == id).RecipeId);

        _plan.Remove(_plan.GetAll().Single(m => m.Id != id).Id, _today);
        Assert.True(_plan.Replace(id, "Kichererbsen", "Kichererbsen", _today));
        Assert.DoesNotContain("Statt Linsencurry", WebUtility.HtmlDecode(await _client.GetStringAsync(swapped)), StringComparison.Ordinal);
        _ = await PostAsync(week, WeekSwapEndpoints.Path, back);
        Assert.Equal("Kichererbsen", Assert.Single(_plan.GetAll()).RecipeId);
    }

    [Fact]
    public async Task ADaysDishes_SayWhoProbablyLikesThem_AndWhatIsNew()
    {
        foreach (var id in (string[])["Linsencurry", "Kartoffelgratin", "Kürbissuppe"])
        {
            SeedDinner(id);
        }

        _ = _factory.Services.GetRequiredService<RecipeExtrasStore>().SetRating("Linsencurry", _robin.Id, 5, _today);

        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(MealPlanEndpoints.WeekUrl(_today), UriKind.Relative)));

        Assert.Contains("Schmeckt wahrscheinlich Robin", page, StringComparison.Ordinal);
        Assert.Contains("Neu für euch", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Swap_WithNothingElse_KeepsTheDish_AndSaysSo()
    {
        SeedDinner("Linsencurry");
        Assert.True(_plan.Add(_today, MealSlot.Dinner, "Linsencurry", "Linsencurry", _robin.Id, _today));

        var resp = await PostAsync(MealPlanEndpoints.WeekUrl(_today), WeekSwapEndpoints.Path, new() { ["id"] = _plan.GetAll()[0].Id });

        Assert.Equal("Linsencurry", Assert.Single(_plan.GetAll()).RecipeId);
        Assert.Contains("Kein anderes passendes Gericht ist frei.", WebUtility.HtmlDecode(await _client.GetStringAsync(resp.Headers.Location)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADish_IsPlannedFromTheDaysOwnSheet_AndTheWeekStaysOpen()
    {
        SeedDinner("Linsencurry");
        var week = MealPlanEndpoints.WeekUrl(_today);
        var sheet = await _client.GetStringAsync(new Uri(week, UriKind.Relative));
        Assert.Contains("name=\"recipeId\" value=\"Linsencurry\"", sheet, StringComparison.Ordinal);

        var resp = await PostAsync(week, "/week/plan", new()
        {
            ["recipeId"] = "Linsencurry",
            ["day"] = Iso(_today),
            ["meal"] = "Dinner",
            [MealPlanEndpoints.WeekParam] = Iso(_today),
        });

        Assert.Equal(week, resp.Headers.Location?.OriginalString);
        Assert.Equal((_today, MealSlot.Dinner), (Assert.Single(_plan.GetAll()).Day, _plan.GetAll()[0].Meal));
    }

    [Fact]
    public async Task Swap_OfAMealThatIsGone_LeadsBackToTheWeek()
    {
        var week = MealPlanEndpoints.WeekUrl(_today);

        var resp = await PostAsync(week, WeekSwapEndpoints.Path, new() { ["id"] = "gone" });

        Assert.Equal(week, resp.Headers.Location?.OriginalString);
    }
}
