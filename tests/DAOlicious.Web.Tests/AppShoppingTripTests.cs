using System.Net;
using DAOlicious.Data;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Localization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace DAOlicious.Web.Tests;

/// <summary>The native app's shopping list (18c-4d), rendered with nothing but what the app registers.</summary>
public sealed class AppShoppingTripTests
{
    private static readonly DateOnly Today = new(2026, 12, 22);

    [Fact]
    public async Task OpenLines_StandUnderTheirDepartments_InWalkingOrder_AndDoneOnesBelow()
    {
        var html = await RenderAsync([Line("Milch", "dairy"), Line("Brot", "bakery", done: true), Line("Karotten", "produce")]);

        AssertInOrder(html, "2 offen", "shop-dept-produce", "Karotten", "shop-dept-dairy", "Milch", "Erledigt (1)", "Brot");
        Assert.DoesNotContain("shop-dept-bakery", html, StringComparison.Ordinal);
        Assert.Equal(1, html.Split("aria-pressed=\"true\"").Length - 1);
    }

    [Fact]
    public async Task OneDepartment_NeedsNoHeading() =>
        Assert.DoesNotContain("shop-group", await RenderAsync([Line("Milch", "dairy"), Line("Quark", "dairy")]), StringComparison.Ordinal);

    [Fact]
    public async Task ALine_SaysWhatItReplaces_ForWhom_AndNothingSubmitsAFormOfTheWeb()
    {
        var html = await RenderAsync([Line("Hafermilch", "dairy") with { Replaces = ["Milch"], ForPeople = ["Robin"], Quantity = "200 ml" }]);

        AssertInOrder(html, "Hafermilch", "200 ml", "Milch", "Robin");
        Assert.DoesNotContain("action=", html, StringComparison.Ordinal);
        Assert.DoesNotContain("popovertarget", html, StringComparison.Ordinal);
        Assert.Contains("<button type=\"button\" class=\"shop-item", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Dishes_AreNamed_OnceTheListHoldsSeveral()
    {
        var pasta = Line("Milch", "dairy") with { Quantity = "200 ml", Recipes = ["Pasta"] };

        Assert.DoesNotContain("Pasta", await RenderAsync([pasta]), StringComparison.Ordinal);
        Assert.Contains("200 ml · Pasta", await RenderAsync([pasta, Line("Reis", "dry") with { Recipes = ["Risotto"] }]), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Alex", false)]
    [InlineData("Sam", true)]
    public async Task WhoAddedIt_IsOnlySaid_WhenItWasSomebodyElse(string me, bool said) =>
        Assert.Equal(said, (await RenderAsync([Line("Milch", "dairy") with { AddedBy = ["Alex"] }], me)).Contains("shop-item__by", StringComparison.Ordinal));

    [Fact]
    public async Task EmptyAndFinishedLists_SaySo()
    {
        Assert.Contains("Noch nichts auf der Liste", await RenderAsync([]), StringComparison.Ordinal);
        var finished = await RenderAsync([Line("Milch", "dairy", done: true)]);
        Assert.Contains("Alles erledigt", finished, StringComparison.Ordinal);
        Assert.DoesNotContain("offen", finished, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(SyncTrouble.Offline, true, "sobald du wieder online bist")]
    [InlineData(SyncTrouble.ServerFailed, true, "Der Server hat gerade ein Problem")]
    [InlineData(SyncTrouble.AppTooOld, true, "Diese App ist zu alt")]
    [InlineData(SyncTrouble.AppTooOld, false, "Diese App ist zu alt")]
    [InlineData(SyncTrouble.Offline, false, null)]
    [InlineData(null, true, null)]
    public async Task AListOutOfStep_SaysWhy(SyncTrouble? trouble, bool unsent, string? said)
    {
        var html = await RenderAsync([Line("Milch", "dairy")], unsent: unsent, trouble: trouble);

        Assert.Equal(said is not null, html.Contains("class=\"notice", StringComparison.Ordinal));
        Assert.Contains(said ?? "Milch", html, StringComparison.Ordinal);
        Assert.Equal(said is not null && unsent, html.Contains("Noch nicht abgeglichen", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RefusedLines_AreNamed()
    {
        AssertInOrder(await RenderAsync([], refused: ["Reis", "Mehl"]), "notice--warn", "Nicht alles wurde übernommen", "Reis, Mehl");
        Assert.Contains("Nicht alles wurde übernommen", await RenderAsync([], refused: []), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, "loading-shape", false)]
    [InlineData(SyncTrouble.Offline, "Keine Verbindung", true)]
    [InlineData(SyncTrouble.ServerFailed, "Der Server hat gerade ein Problem", true)]
    [InlineData(SyncTrouble.AppTooOld, "Diese App ist zu alt", false)]
    public async Task WithoutAList_ThePageLoads_OrSaysWhyNot(SyncTrouble? trouble, string said, bool retry)
    {
        var html = await RenderAsync<SyncGap>(new()
        {
            [nameof(SyncGap.Trouble)] = trouble,
            [nameof(SyncGap.OnRetry)] = EventCallback.Factory.Create(new object(), () => { }),
        });

        Assert.Contains(said, html, StringComparison.Ordinal);
        Assert.Equal(retry, html.Contains("Nochmal versuchen", StringComparison.Ordinal));
    }

    private static ShoppingLine Line(string name, string department, bool done = false) =>
        new(ShoppingList.KeyOf(name), name, "", [], [], NoSubstituteKnown: false, [], done, Department: department);

    private static Task<string> RenderAsync(
        IReadOnlyList<ShoppingLine> lines, string me = "Alex", bool unsent = false, SyncTrouble? trouble = null, IReadOnlyList<string>? refused = null)
    {
        var receiver = new object();
        return RenderAsync<ShoppingTrip>(new()
        {
            [nameof(ShoppingTrip.Lines)] = lines,
            [nameof(ShoppingTrip.Today)] = Today,
            [nameof(ShoppingTrip.Me)] = me,
            [nameof(ShoppingTrip.Unsent)] = unsent,
            [nameof(ShoppingTrip.Trouble)] = trouble,
            [nameof(ShoppingTrip.Refused)] = refused,
            [nameof(ShoppingTrip.OnTick)] = EventCallback.Factory.Create<ShoppingLine>(receiver, _ => { }),
            [nameof(ShoppingTrip.OnAdd)] = EventCallback.Factory.Create<(string, string?)>(receiver, _ => { }),
        });
    }

    private static async Task<string> RenderAsync<T>(Dictionary<string, object?> parameters) where T : IComponent
    {
        await using var services = new ServiceCollection().AddSingleton(Texts.For(UiLanguage.German)).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);
        return WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters))).ToHtmlString()));
    }

    private static void AssertInOrder(string html, params string[] parts)
    {
        var at = 0;
        foreach (var part in parts)
        {
            var found = html.IndexOf(part, at, StringComparison.Ordinal);
            Assert.True(found >= 0, $"'{part}' is missing or in the wrong place.");
            at = found + part.Length;
        }
    }
}
