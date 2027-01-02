using System.Net;
using System.Text.RegularExpressions;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Guests;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>The menu of an evening follows the guests' answers (docs/plans/evening.md, "The menu stays right").</summary>
public sealed partial class MealPlanEndpointsTests
{
    /// <summary>What a guest's answer does to the verdicts: the roast is Red for the table, a fish dish would suit.</summary>
    private void RoastTurnsRed()
    {
        var index = _query.Items.FindIndex(r => r.Id == "roast");
        _query.Items[index] = _query.Items[index] with { Verdict = Verdict.Red };
        SeedCourse("fish", "hauptgericht", "Felchen");
    }

    private List<string> DinnerOf(DateOnly day) =>
        [.. _plan.GetAll().Where(m => m.Day == day && m.Meal == MealSlot.Dinner).Select(m => m.RecipeId).Order()];

    private string Lines() => string.Join(";", ShoppingList.Merge(_list.GetAll()).Select(l => $"{l.Name} {l.Quantity}").Order());

    [Fact]
    public async Task Evening_RemembersTheDishesItChose()
    {
        SeedMenu();

        _ = await EveningAsync(FourFriends);

        using var scope = _factory.Services.CreateScope();
        var tomorrow = _today.AddDays(1);
        var chosen = Store<OccasionStore>(scope).Find(tomorrow, MealSlot.Dinner)!.Chosen;
        Assert.Equal(_plan.GetAll().Where(m => m.Day == tomorrow).Select(m => m.Id).Order(), chosen!.Order());
    }

    [Fact]
    public async Task Refit_ExchangesTheRedDish_ItsLines_AndOneUndoBringsItBack()
    {
        SeedMenu();
        _ = await EveningAsync(FourFriends);
        var tomorrow = _today.AddDays(1);
        var roast = _plan.GetAll().Single(m => m.RecipeId == "roast").Id;
        RoastTurnsRed();

        using var scope = _factory.Services.CreateScope();
        Assert.Equal(1, Store<EveningRefit>(scope).Run(tomorrow, MealSlot.Dinner, null));

        Assert.Equal(["cream", "fish", "soup"], DinnerOf(tomorrow));
        Assert.Equal(roast, _plan.GetAll().Single(m => m.RecipeId == "fish").Id);
        Assert.Equal("Beeren 600 g;Felchen 600 g;Karotten 600 g", Lines());
        var entry = _factory.Services.CurrentHousehold().History.Recent(DateTimeOffset.UtcNow).First(e => e.Source == HistorySource.MenuRefit);
        Assert.Equal("fish", entry.Title);

        _ = await PostAsync("/week", HistoryEndpoints.UndoPath, new() { [HistoryEndpoints.IdField] = entry.Id, [HistoryEndpoints.BackField] = "/week" });

        Assert.Equal(["cream", "roast", "soup"], DinnerOf(tomorrow));
        Assert.Equal("Beeren 600 g;Karotten 600 g;Poulet 600 g", Lines());
    }

    [Fact]
    public async Task Refit_ASecondLook_ChangesNothingMore()
    {
        SeedMenu();
        _ = await EveningAsync(FourFriends);
        RoastTurnsRed();
        using var scope = _factory.Services.CreateScope();
        var refit = Store<EveningRefit>(scope);

        Assert.Equal(1, refit.Run(_today.AddDays(1), MealSlot.Dinner, null));
        Assert.Equal(0, refit.Run(_today.AddDays(1), MealSlot.Dinner, null));
    }

    [Fact]
    public async Task Refit_NeverOnceALineIsBought()
    {
        SeedMenu();
        _ = await EveningAsync(FourFriends);
        RoastTurnsRed();
        _list.SetDone([(ShoppingList.KeyOf("Poulet"), true)]);

        using var scope = _factory.Services.CreateScope();
        Assert.Equal(0, Store<EveningRefit>(scope).Run(_today.AddDays(1), MealSlot.Dinner, null));

        Assert.Equal(["cream", "roast", "soup"], DinnerOf(_today.AddDays(1)));
    }

    [Fact]
    public async Task Refit_NeverADishTheHouseholdPlanned()
    {
        SeedMenu();
        var tomorrow = _today.AddDays(1);
        Assert.True(_plan.Add(tomorrow, MealSlot.Dinner, "roast", "roast", "alle", _today));
        _ = await EveningAsync(FourFriends);
        RoastTurnsRed();

        using var scope = _factory.Services.CreateScope();
        Assert.Equal(0, Store<EveningRefit>(scope).Run(tomorrow, MealSlot.Dinner, null));

        Assert.Equal(["cream", "roast", "soup"], DinnerOf(tomorrow));
    }

    [Fact]
    public async Task Refit_NotOnTheDayOfTheMeal()
    {
        SeedMenu();
        _ = await EveningAsync("Heute Abend kommen vier Freunde zum Znacht");
        RoastTurnsRed();

        using var scope = _factory.Services.CreateScope();
        Assert.Equal(0, Store<EveningRefit>(scope).Run(_today, MealSlot.Dinner, null));
    }

    [Fact]
    public async Task AGuestsAnswer_LooksAtTheMenuAgain()
    {
        SeedMenu();
        var resp = await EveningAsync(FourFriends);
        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(resp.Headers.Location!.OriginalString, UriKind.Relative)));
        var link = GuestLinkRegex().Match(page).Value;
        Assert.NotEmpty(link);
        RoastTurnsRed();

        var answer = await PostAsync(link, link, new() { ["name"] = "Kim", ["consent"] = "true" });

        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        Assert.Equal(["cream", "fish", "soup"], DinnerOf(_today.AddDays(1)));
    }

    [GeneratedRegex("/guest/[A-Za-z0-9_-]{30,}")]
    private static partial Regex GuestLinkRegex();
}
