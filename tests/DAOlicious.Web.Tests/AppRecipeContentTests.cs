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
        Assert.Equal(expected, Demo(id).Verdict);
    }

    [Fact]
    public async Task EveryReason_LeadsToItsSheet_AndNothingNeedsAPopover()
    {
        foreach (var stored in DemoRecipes.Samples.Recipes)
        {
            var recipe = Demo(stored.Recipe.Id);
            var html = await RenderAsync(recipe);

            var targets = Links().Matches(html).Select(m => WebUtility.HtmlDecode(m.Groups[1].Value)).ToList();
            Assert.Equal(Enumerable.Range(1, recipe.Flags.Count).Select(n => AppRoutes.Why(recipe.Id, n)), targets);
            Assert.All(targets, target => Assert.Equal(FrameAction.Present, AppRoutes.Decide($"/recipe/{recipe.Id}", target)));
            Assert.DoesNotContain("popovertarget", html, StringComparison.Ordinal);
            Assert.DoesNotContain("data-timer", html, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task MarkedLine_SaysWhatToTakeInstead()
    {
        var html = await RenderAsync(Demo("demo-3"));

        Assert.Contains("ingredients__item--adapted", html, StringComparison.Ordinal);
        Assert.Contains("laktosefreier Quark", html, StringComparison.Ordinal);
        Assert.Equal(3, Count(html, "steps__item"));
    }

    [Fact]
    public async Task ReasonWithoutALine_IsReachableFromTheSentence()
    {
        var recipe = Demo("demo-3");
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
        var html = await RenderAsync(Demo("demo-3"), system);

        Assert.Contains(temperature, html, StringComparison.Ordinal);
        Assert.Contains(amount, html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Amounts_ScaleToTheParty()
    {
        var html = await RenderAsync(Demo("demo-3"), factor: 0.5);

        Assert.Contains("125 g", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AsWritten_KeepsTheOriginalLine_AndItsSheetsKnowTheText()
    {
        var html = await RenderAsync(Demo("demo-3"), version: RecipeVersion.Original);

        Assert.Contains("ingredients__item--warn", html, StringComparison.Ordinal);
        Assert.DoesNotContain("ingredients__item--adapted", html, StringComparison.Ordinal);
        Assert.Contains($"href=\"{AppRoutes.Why("demo-3", 1, RecipeVersion.Original)}\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ALineWithoutASubstitute_IsLeftOut_AndNamedWithItsReason()
    {
        var recipe = Demo("demo-3");
        recipe = recipe with { Flags = [recipe.Flags[0] with { SuggestedSubstitution = null, Alternatives = [] }] };

        var html = await RenderAsync(recipe);

        Assert.Equal(2, Count(html, "<li class=\"ingredients__item"));
        Assert.Contains("data-testid=\"left-out\"", html, StringComparison.Ordinal);
        Assert.Contains($"<a class=\"swap-link\" href=\"{AppRoutes.Why(recipe.Id, 1)}\">Quark</a>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OurVersion_OffersTheOriginal_AlsoWithoutSubstitutes()
    {
        var html = await RenderAsync(Demo("demo-1"), own: new OwnVersionNote(1, 0));

        Assert.Contains("version=original", html, StringComparison.Ordinal);
        Assert.DoesNotContain("adapt__", await RenderAsync(Demo("demo-1")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheNote_IsShownAsWritten()
    {
        var html = await RenderAsync(Demo("demo-1"), note: "Mehr Zitrone");

        Assert.Contains("<p class=\"recipe-note__text\">Mehr Zitrone</p>", html, StringComparison.Ordinal);
    }

    private static RecipeDetail Demo(string id) =>
        DemoRecipes.Samples.Recipes.Single(r => r.Recipe.Id == id).Recipe.EvaluatedFor([DemoRecipes.Samples.Person.Settings]);

    private static async Task<string> RenderAsync(RecipeDetail recipe, MeasureSystem system = MeasureSystem.Metric, double factor = 1.0,
        string? version = null, OwnVersionNote? own = null, string? note = null)
    {
        var texts = Texts.For(UiLanguage.German);
        await using var services = new ServiceCollection()
            .AddSingleton(texts)
            .AddSingleton(DeviceMeasures.For(texts, system))
            .AddSingleton<ISeasonMonth, January>()
            .AddSingleton<NavigationManager>(new Address($"/recipe/{recipe.Id}"))
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<RecipeContent>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(RecipeContent.Recipe)] = recipe,
                [nameof(RecipeContent.Factor)] = factor,
                [nameof(RecipeContent.People)] = new[] { DemoRecipes.Samples.Person },
                [nameof(RecipeContent.Party)] = "Robin",
                [nameof(RecipeContent.Version)] = version,
                [nameof(RecipeContent.Own)] = own,
                [nameof(RecipeContent.Note)] = note,
            }));
            return WebUtility.HtmlDecode(root.ToHtmlString());
        });
    }

    private static int Count(string html, string part) => html.Split(part).Length - 1;

    private sealed class January : ISeasonMonth
    {
        public int Current => 1;
    }

    private sealed class Address : NavigationManager
    {
        public Address(string path)
        {
            Initialize("app://localhost/", "app://localhost" + path);
        }
    }

    [GeneratedRegex("href=\"(/[^\"]*)\"")]
    private static partial Regex Links();
}
