using System.Net;
using DAOlicious.Domain;
using DAOlicious.Data;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>The start page "Today": tonight's dish and one idea, over the week plan's household.</summary>
public sealed partial class MealPlanEndpointsTests
{
    private void InList(string id, Verdict verdict) =>
        _query.Items.Add(new RecipeListItem(id, $"Gericht {id}", "manual", verdict, false, [], Tags: ["hauptgericht"]));

    private async Task<string> StartPage() => WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/", UriKind.Relative)));

    [Fact]
    public async Task Today_Idea_TakesADishThatFitsAsItIs()
    {
        InList("swap", Verdict.Yellow);
        InList("fits", Verdict.Green);
        InList("no", Verdict.Red);

        var html = await StartPage();

        Assert.Contains("href=\"/recipe/fits\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/recipe/swap\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Today_Idea_NeverOffersARedDish()
    {
        InList("no", Verdict.Red);

        Assert.DoesNotContain("today-idea-title", await StartPage(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Today_Idea_LeavesOutWhatSomebodyDislikes()
    {
        InList("koriander", Verdict.Green);
        _query.Items[^1] = _query.Items[^1] with { CanonicalNames = ["Koriander"] };
        _ = _people.Save(_robin.Id, _robin.Name, _robin.Settings, dislikes: ["Koriander"]);

        Assert.DoesNotContain("today-idea-title", await StartPage(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Today_Idea_PutsLastWhatSomebodyRatedBadly()
    {
        InList("a", Verdict.Green);
        InList("b", Verdict.Green);
        InList("c", Verdict.Green);
        var extras = _factory.Services.GetRequiredService<RecipeExtrasStore>();
        _ = extras.SetRating("a", ProfileStore.DefaultId, 1, _today);
        _ = extras.SetRating("c", ProfileStore.DefaultId, 1, _today);

        Assert.Contains("href=\"/recipe/b\"", await StartPage(), StringComparison.Ordinal);

        _ = extras.SetRating("b", ProfileStore.DefaultId, 1, _today);
        _ = extras.SetRating("a", ProfileStore.DefaultId, null, _today);
        Assert.Contains("href=\"/recipe/a\"", await StartPage(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Today_PlannedDish_StartsCookingFromHere_AndIsNoIdea()
    {
        _query.Setup("gratin", TestData.MakeDetail("gratin", Verdict.Green) with { Instructions = ["Backen."] });
        InList("gratin", Verdict.Green);
        _ = await PlanAsync(_today);

        var html = await StartPage();

        Assert.Contains("href=\"/recipe/gratin/cook\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("today-idea-title", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Today_AtNoon_TheDinnerLeads_NotTheBreakfastNobodyLogged()
    {
        _query.Setup("porridge", TestData.MakeDetail("porridge", Verdict.Green) with { Instructions = ["Kochen."] });
        _query.Setup("gratin", TestData.MakeDetail("gratin", Verdict.Green) with { Instructions = ["Backen."] });
        _ = _plan.Add(_today, MealSlot.Breakfast, "porridge", "Porridge", "alle", _today);
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Gratin", "alle", _today);

        var html = await StartPage();

        Assert.Contains("href=\"/recipe/gratin/cook\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/recipe/porridge/cook\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Today_Ask_ShowsWhatItFindsInsteadOfTheDay()
    {
        InList("fits", Verdict.Green);
        InList("other", Verdict.Green);

        var html = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/?q=Gericht+fits+ohne+Xyzzy", UriKind.Relative)));

        Assert.Contains("href=\"/recipe/fits\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/recipe/other\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("today-idea-title", html, StringComparison.Ordinal);
        Assert.Contains("chip--unread", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/?q=", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Today_Ask_IsNotKeptAsTheStartPage()
    {
        using var asked = await _client.GetAsync(new Uri("/?q=Gericht", UriKind.Relative));
        using var plain = await _client.GetAsync(new Uri("/", UriKind.Relative));

        Assert.True(asked.Headers.Contains("X-DAO-Once"));
        Assert.False(plain.Headers.Contains("X-DAO-Once"));
    }
}
