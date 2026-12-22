using System.Net;
using System.Text.RegularExpressions;
using DAOlicious.App.Demo;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Navigation;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace DAOlicious.Web.Tests;

/// <summary>The native app's recipe page, rendered with nothing but what the app registers.</summary>
public sealed partial class AppRecipeContentTests
{
    [Theory]
    [InlineData("demo-1", Verdict.Green)]
    [InlineData("demo-2", Verdict.Yellow)]
    [InlineData("demo-3", Verdict.Yellow)]
    [InlineData("demo-4", Verdict.Red)]
    [InlineData("demo-5", Verdict.Green)]
    public void DemoRecipes_AreRatedOnTheDevice(string id, Verdict expected)
    {
        var recipes = new DemoRecipes();

        Assert.Equal(expected, recipes.Find(id)?.Verdict);
        Assert.Equal(expected, recipes.All.Single(r => r.Id == id).Verdict);
    }

    [Fact]
    public async Task EveryReason_LeadsToItsSheet_AndNothingNeedsAPopover()
    {
        var recipes = new DemoRecipes();
        foreach (var item in recipes.All)
        {
            var recipe = recipes.Find(item.Id)!;
            var html = await RenderAsync(recipe);

            var targets = Links().Matches(html).Select(m => WebUtility.HtmlDecode(m.Groups[1].Value)).ToList();
            Assert.Equal(Enumerable.Range(1, recipe.Flags.Count).Select(n => AppRoutes.Why(recipe.Id, n)), targets);
            Assert.All(targets, target => Assert.Equal(FrameAction.Present, AppRoutes.Decide($"/recipe/{recipe.Id}", target)));
            Assert.All(targets.Index(), t => Assert.NotNull(recipes.Flag(recipe.Id, t.Index + 1)));
            Assert.DoesNotContain("popovertarget", html, StringComparison.Ordinal);
            Assert.DoesNotContain("data-timer", html, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task MarkedLine_SaysWhatToTakeInstead()
    {
        var html = await RenderAsync(new DemoRecipes().Find("demo-3")!);

        Assert.Contains("ingredients__item--warn", html, StringComparison.Ordinal);
        Assert.Contains("laktosefreier Quark", html, StringComparison.Ordinal);
        Assert.Equal(3, Count(html, "steps__item"));
    }

    [Fact]
    public async Task ReasonWithoutALine_IsReachableFromTheSentence()
    {
        var recipe = new DemoRecipes().Find("demo-3")!;
        recipe = recipe with { Flags = [recipe.Flags[0] with { CanonicalName = "topfen" }] };

        var html = await RenderAsync(recipe);

        Assert.DoesNotContain("ingredients__item--warn", html, StringComparison.Ordinal);
        Assert.Contains($"class=\"swap-link\" href=\"{AppRoutes.Why(recipe.Id, 1)}\"", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(MeasureSystem.Metric, "200 °C", "250 g")]
    [InlineData(MeasureSystem.Us, "°F", "oz")]
    public async Task AmountsAndSteps_FollowTheDevicesMeasures(MeasureSystem system, string temperature, string amount)
    {
        var html = await RenderAsync(new DemoRecipes().Find("demo-3")!, system);

        Assert.Contains(temperature, html, StringComparison.Ordinal);
        Assert.Contains(amount, html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Amounts_ScaleToTheParty()
    {
        var html = await RenderAsync(new DemoRecipes().Find("demo-3")!, factor: 0.5);

        Assert.Contains("125 g", html, StringComparison.Ordinal);
    }

    private static async Task<string> RenderAsync(RecipeDetail recipe, MeasureSystem system = MeasureSystem.Metric, double factor = 1.0)
    {
        var texts = Texts.For(UiLanguage.German);
        await using var services = new ServiceCollection()
            .AddSingleton(texts)
            .AddSingleton(DeviceMeasures.For(texts, system))
            .AddSingleton<ISeasonMonth, January>()
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<RecipeContent>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(RecipeContent.Recipe)] = recipe,
                [nameof(RecipeContent.Factor)] = factor,
            }));
            return WebUtility.HtmlDecode(root.ToHtmlString());
        });
    }

    private static int Count(string html, string part) => html.Split(part).Length - 1;

    private sealed class January : ISeasonMonth
    {
        public int Current => 1;
    }

    [GeneratedRegex("href=\"(/[^\"]*)\"")]
    private static partial Regex Links();
}
