using System.Net;
using DAOlicious.Domain;
using DAOlicious.Data;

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
    public async Task Today_PlannedDish_StartsCookingFromHere_AndIsNoIdea()
    {
        _query.Setup("gratin", TestData.MakeDetail("gratin", Verdict.Green) with { Instructions = ["Backen."] });
        InList("gratin", Verdict.Green);
        _ = await PlanAsync(_today);

        var html = await StartPage();

        Assert.Contains("href=\"/recipe/gratin/cook\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("today-idea-title", html, StringComparison.Ordinal);
    }
}
