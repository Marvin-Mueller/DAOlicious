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

/// <summary>The native app's cooking mode, rendered with nothing but what the app registers.</summary>
public sealed partial class AppCookingContentTests
{
    [Fact]
    public async Task EveryLink_LeadsSomewhereTheAppKnows_AndNothingNeedsAPopover()
    {
        var recipes = new DemoRecipes();
        foreach (var item in recipes.All)
        {
            var html = await RenderAsync(recipes.Find(item.Id)!);

            var actions = Links().Matches(html).Select(m => AppRoutes.Decide($"/recipe/{item.Id}/cook", m.Groups[1].Value)).ToList();
            Assert.DoesNotContain(FrameAction.OpenBrowser, actions);
            Assert.Contains(FrameAction.Push, actions); // "Done", back to the recipe
            Assert.DoesNotContain("popovertarget", html, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Steps_AreOneScreenEach_WithTheirTimersAndIngredients()
    {
        var html = await RenderAsync(new DemoRecipes().Find("demo-3")!);

        Assert.Equal(4, Count(html, "data-step>"));
        Assert.Contains("data-timer=\"2400\"", html, StringComparison.Ordinal);
        Assert.Contains("data-timer-hero", html, StringComparison.Ordinal);
        Assert.Contains("data-cook-go=\"3\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SubstituteLine_OpensItsNativeSheet()
    {
        var recipes = new DemoRecipes();
        var html = await RenderAsync(recipes.Find("demo-3")!);

        Assert.Contains($"href=\"{AppRoutes.Swap("demo-3", 1)}\" class=\"icon-btn cook-swap__open\"", html, StringComparison.Ordinal);
        Assert.NotNull(recipes.Flag("demo-3", 1)?.SuggestedSubstitution);
    }

    [Fact]
    public async Task FlagWithoutASubstitute_HasNoSheet()
    {
        var recipe = new DemoRecipes().Find("demo-4")!;

        Assert.Null(CookChrome.SwapHref(recipe, recipe.Flags[0]));
        Assert.DoesNotContain("cook-swap__open", await RenderAsync(recipe), StringComparison.Ordinal);
    }

    [Fact]
    public void Chrome_KeepsTheScreenOn_AndOffersATimer()
    {
        var chrome = CookChrome.For(Texts.For(UiLanguage.German), "Shakshuka").ForApp();

        Assert.True(chrome.Focus);
        Assert.Equal(new ChromePress(CookChrome.TimerButton), Assert.Single(chrome.Actions).Action);
    }

    private static async Task<string> RenderAsync(RecipeDetail recipe)
    {
        var texts = Texts.For(UiLanguage.German);
        await using var services = new ServiceCollection()
            .AddSingleton(texts)
            .AddSingleton(DeviceMeasures.For(texts, MeasureSystem.Metric))
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<CookingContent>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(CookingContent.Recipe)] = recipe,
                [nameof(CookingContent.RecipeUrl)] = $"/recipe/{recipe.Id}",
                [nameof(CookingContent.CookUrl)] = $"/recipe/{recipe.Id}/cook",
                [nameof(CookingContent.SwapHref)] = (FlaggedIngredientDto flag) => CookChrome.SwapHref(recipe, flag),
            }));
            return WebUtility.HtmlDecode(root.ToHtmlString());
        });
    }

    private static int Count(string html, string part) => html.Split(part).Length - 1;

    [GeneratedRegex("href=\"(/[^\"]*)\"")]
    private static partial Regex Links();
}
