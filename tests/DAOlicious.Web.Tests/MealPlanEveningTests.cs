using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Guests;
using DAOlicious.Web.History;
using DAOlicious.Web.Planning;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>An evening from one sentence, end to end (docs/plans/evening.md).</summary>
public sealed partial class MealPlanEndpointsTests
{
    private const string FourFriends = "Morgen kommen vier Freunde zum Znacht";

    private void SeedCourse(string id, string tag, string ingredient)
    {
        _query.Items.Add(new RecipeListItem(id, id, "manual", Verdict.Green, false, [], Tags: [tag]));
        _query.Setup(id, new RecipeDetail(id, id, "manual", Verdict.Green, false,
            [new($"100 g {ingredient}", ingredient, 100, "g", "Defining")], [], [], Servings: 1));
    }

    private void SeedMenu()
    {
        SeedCourse("soup", "vorspeise", "Karotten");
        SeedCourse("roast", "hauptgericht", "Poulet");
        SeedCourse("cream", "dessert", "Beeren");
    }

    private Task<HttpResponseMessage> EveningAsync(string sentence) =>
        PostAsync("/week", Evening.Path, new() { [Evening.SentenceField] = sentence });

    private static T Store<T>(IServiceScope scope)
        where T : notnull => scope.ServiceProvider.GetRequiredService<T>();

    [Fact]
    public async Task Evening_NamesTheMeal_MakesTheLink_PlansAMenu_AndShopsForTheExpectedTable()
    {
        SeedMenu();
        var tomorrow = _today.AddDays(1);

        var resp = await EveningAsync(FourFriends);

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        var location = resp.Headers.Location?.OriginalString ?? "";
        Assert.StartsWith($"{MealPlanEndpoints.WeekUrl(tomorrow)}&{Evening.PlannedParam}=", location, StringComparison.Ordinal);
        Assert.EndsWith($"&{GuestEndpoints.SheetParam}={Iso(tomorrow)}", location, StringComparison.Ordinal);
        using var scope = _factory.Services.CreateScope();
        var occasion = Assert.Single(Store<OccasionStore>(scope).GetAll());
        Assert.Equal((tomorrow, MealSlot.Dinner, "Gäste", new TimeOnly(18, 30), 4), (occasion.Day, occasion.Meal, occasion.Name, occasion.ServeAt, occasion.Expected));
        Assert.NotNull(Store<GuestInviteStore>(scope).For(tomorrow, MealSlot.Dinner));
        Assert.Equal(["cream", "roast", "soup"], _plan.GetAll().Where(m => m.Day == tomorrow && m.Meal == MealSlot.Dinner).Select(m => m.RecipeId).Order());
        // The two people of the household and four guests who have not answered yet.
        Assert.Equal("Poulet 600 g", string.Join(";", ShoppingList.Merge(_list.GetAll()).Where(l => l.Name == "Poulet").Select(l => $"{l.Name} {l.Quantity}")));

        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(location, UriKind.Relative)));
        Assert.Contains("data-testid=\"plan-occasion\"", page, StringComparison.Ordinal);
        Assert.Contains("data-testid=\"guest-link\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Evening_Undone_TakesEverythingBack()
    {
        SeedMenu();
        var resp = await EveningAsync(FourFriends);
        var entry = resp.Headers.Location!.OriginalString.Split($"{Evening.PlannedParam}=")[1].Split('&')[0];

        _ = await PostAsync("/week", HistoryEndpoints.UndoPath, new() { [HistoryEndpoints.IdField] = entry, [HistoryEndpoints.BackField] = "/week" });

        using var scope = _factory.Services.CreateScope();
        Assert.Empty(Store<OccasionStore>(scope).GetAll());
        Assert.Empty(Store<GuestInviteStore>(scope).GetAll());
        Assert.Empty(_plan.GetAll());
        Assert.Empty(_list.GetAll());
    }

    [Fact]
    public async Task Evening_SaidTwice_KeepsTheLinkAndPlansNothingTwice()
    {
        SeedMenu();
        _ = await EveningAsync(FourFriends);
        using var scope = _factory.Services.CreateScope();
        var hash = Store<GuestInviteStore>(scope).GetAll()[0].TokenHash;

        var again = await EveningAsync(FourFriends);

        Assert.DoesNotContain(GuestEndpoints.SheetParam + "=", again.Headers.Location?.OriginalString ?? "", StringComparison.Ordinal);
        Assert.Equal(hash, Assert.Single(Store<GuestInviteStore>(scope).GetAll()).TokenHash);
        Assert.Equal(3, _plan.GetAll().Count);
        _ = Assert.Single(Store<OccasionStore>(scope).GetAll());
    }

    [Theory]
    [InlineData("schnell, ohne Ofen, mit Zucchini")]
    [InlineData("Gestern hatten wir Gäste")]
    [InlineData("")]
    public async Task Evening_AnotherSentence_ChangesNothing(string sentence)
    {
        SeedMenu();

        var resp = await EveningAsync(sentence);

        Assert.Equal(MealPlanEndpoints.WeekUrl(_today), resp.Headers.Location?.OriginalString);
        using var scope = _factory.Services.CreateScope();
        Assert.Empty(Store<OccasionStore>(scope).GetAll());
        Assert.Empty(_plan.GetAll());
    }

    [Fact]
    public async Task Evening_SaidAgainWithAnotherNumber_RefreshesTheAmountsOnTheList()
    {
        SeedMenu();
        _ = await EveningAsync(FourFriends);

        _ = await EveningAsync("Morgen kommen sechs Freunde zum Znacht");

        Assert.Equal("Poulet 800 g", string.Join(";", ShoppingList.Merge(_list.GetAll()).Where(l => l.Name == "Poulet").Select(l => $"{l.Name} {l.Quantity}")));
        Assert.Equal(3, _plan.GetAll().Count);
    }

    [Fact]
    public async Task Evening_BeyondThePlanningWindow_SaysUntilWhen_NotThatItDidNotUnderstand()
    {
        using var resp = await _client.PostFormAsync("/week", "/week", [new("_handler", "evening-ask"), new("Sentence", "In sechs Wochen kommen vier Freunde zum Znacht")]);

        var page = WebUtility.HtmlDecode(await resp.Content.ReadAsStringAsync());
        Assert.DoesNotContain("data-testid=\"evening-card\"", page, StringComparison.Ordinal);
        Assert.Contains("Zu weit voraus", page, StringComparison.Ordinal);
        Assert.Contains(_today.AddDays(MealPlanEndpoints.DaysAhead).ToString("M", System.Globalization.CultureInfo.GetCultureInfo("de-CH")), page, StringComparison.Ordinal);
        Assert.DoesNotContain("Sag den Tag", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Evening_WithoutANumber_ShowsTheGuestsAsOpen()
    {
        using var resp = await _client.PostFormAsync("/week", "/week", [new("_handler", "evening-ask"), new("Sentence", "Morgen kommen ein paar Freunde zum Znacht")]);

        var page = WebUtility.HtmlDecode(await resp.Content.ReadAsStringAsync());
        Assert.Contains("data-testid=\"evening-card\"", page, StringComparison.Ordinal);
        Assert.Contains("Anzahl Gäste offen", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Evening_AskedOnTheWeek_ShowsWhatItUnderstood_BeforeAnythingHappens()
    {
        using var resp = await _client.PostFormAsync("/week", "/week", [new("_handler", "evening-ask"), new("Sentence", FourFriends)]);

        var page = WebUtility.HtmlDecode(await resp.Content.ReadAsStringAsync());
        Assert.Contains("data-testid=\"evening-card\"", page, StringComparison.Ordinal);
        Assert.Contains("18:30", page, StringComparison.Ordinal);
        Assert.Empty(_plan.GetAll());
    }

    [Fact]
    public async Task Evening_AGuestWhoAnswers_IsNoLongerCountedTwice()
    {
        SeedMenu();
        _ = await EveningAsync(FourFriends);
        var tomorrow = _today.AddDays(1);
        using var scope = _factory.Services.CreateScope();
        var occasion = Store<OccasionStore>(scope).Find(tomorrow, MealSlot.Dinner);
        var invite = Store<GuestInviteStore>(scope).For(tomorrow, MealSlot.Dinner)!;

        Assert.Equal(4, Evening.Waiting(occasion, invite));
        Assert.Equal(3, Evening.Waiting(occasion, invite with { Answers = ["g1"] }));
        Assert.Equal(0, Evening.Waiting(occasion, invite with { Answers = ["g1", "g2", "g3", "g4", "g5"] }));
        Assert.Equal(0, Evening.Waiting(null, invite));
    }
}
