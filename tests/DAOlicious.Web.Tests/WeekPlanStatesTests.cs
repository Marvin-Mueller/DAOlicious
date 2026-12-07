using System.Net;
using DAOlicious.Data;

namespace DAOlicious.Web.Tests;

/// <summary>Empty and error states of the week plan page.</summary>
public sealed partial class MealPlanEndpointsTests
{
    [Fact]
    public async Task WeekPage_EmptyWeek_ShowsDrawnEmptyState()
    {
        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/woche", UriKind.Relative)));

        Assert.Contains("data-testid=\"plan-empty\"", page, StringComparison.Ordinal);
        Assert.Contains("Diese Woche ist noch frei", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Rezepte gerade nicht erreichbar", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WeekPage_RecipeDbUnreadable_KeepsPlanAndShowsCalmError()
    {
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        _query.Failure = new InvalidOperationException("database is locked");

        using var resp = await _client.GetAsync(new Uri("/woche", UriKind.Relative));
        var page = WebUtility.HtmlDecode(await resp.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Contains("Rezepte gerade nicht erreichbar", page, StringComparison.Ordinal);
        Assert.Contains("Kartoffelgratin", page, StringComparison.Ordinal);
        // No misleading "deleted" mark, no actions that need the recipes.
        Assert.DoesNotContain("Rezept gelöscht", page, StringComparison.Ordinal);
        Assert.DoesNotContain("action=\"/woche/einkauf\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("action=\"/woche/fuellen\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("database is locked", page, StringComparison.Ordinal);
    }
}
