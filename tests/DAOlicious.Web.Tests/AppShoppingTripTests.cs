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

    [Fact]
    public async Task UnsentChanges_AreNamed()
    {
        Assert.Contains("notice--info", await RenderAsync([Line("Milch", "dairy")], unsent: true), StringComparison.Ordinal);
        Assert.DoesNotContain("notice--info", await RenderAsync([Line("Milch", "dairy")]), StringComparison.Ordinal);
    }

    private static ShoppingLine Line(string name, string department, bool done = false) =>
        new(ShoppingList.KeyOf(name), name, "", [], [], NoSubstituteKnown: false, [], done, Department: department);

    private static async Task<string> RenderAsync(IReadOnlyList<ShoppingLine> lines, string me = "Alex", bool unsent = false)
    {
        await using var services = new ServiceCollection().AddSingleton(Texts.For(UiLanguage.German)).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);
        return WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var receiver = new object();
            var page = await renderer.RenderComponentAsync<ShoppingTrip>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(ShoppingTrip.Lines)] = lines,
                [nameof(ShoppingTrip.Today)] = Today,
                [nameof(ShoppingTrip.Me)] = me,
                [nameof(ShoppingTrip.Unsent)] = unsent,
                [nameof(ShoppingTrip.OnTick)] = EventCallback.Factory.Create<ShoppingLine>(receiver, _ => { }),
                [nameof(ShoppingTrip.OnAdd)] = EventCallback.Factory.Create<(string, string?)>(receiver, _ => { }),
            }));
            return page.ToHtmlString();
        }));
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
