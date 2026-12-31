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
        foreach (var item in DemoRecipes.Samples.Recipes.Select(r => r.Recipe))
        {
            var html = await RenderAsync(AppRecipeContentTests.Demo(item.Id));

            var actions = Links().Matches(html).Select(m => AppRoutes.Decide($"/recipe/{item.Id}/cook", m.Groups[1].Value)).ToList();
            Assert.DoesNotContain(FrameAction.OpenBrowser, actions);
            Assert.Contains(FrameAction.Push, actions); // "Done", back to the recipe
            Assert.DoesNotContain("popovertarget", html, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Steps_AreOneScreenEach_WithTheirTimersAndIngredients()
    {
        var html = await RenderAsync(AppRecipeContentTests.Demo("demo-3"));

        Assert.Equal(4, Count(html, "data-step>"));
        Assert.Contains("data-timer=\"2400\"", html, StringComparison.Ordinal);
        Assert.Contains("data-timer-hero", html, StringComparison.Ordinal);
        Assert.Contains("data-cook-go=\"3\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SubstituteLine_OpensItsNativeSheet()
    {
        var recipe = AppRecipeContentTests.Demo("demo-3");
        var html = await RenderAsync(recipe);

        Assert.Contains($"href=\"{AppRoutes.Swap("demo-3", 1)}\" class=\"icon-btn cook-swap__open\"", html, StringComparison.Ordinal);
        Assert.Equal(AppRoutes.Swap("demo-3", 1, RecipeVersion.Original), CookChrome.SwapHref(recipe, recipe.Flags[0], RecipeVersion.Original));
    }

    [Fact]
    public async Task FlagWithoutASubstitute_HasNoSheet()
    {
        var recipe = AppRecipeContentTests.Demo("demo-4");

        Assert.Null(CookChrome.SwapHref(recipe, recipe.Flags[0]));
        Assert.DoesNotContain("cook-swap__open", await RenderAsync(recipe), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PortionTakenOut_IsSaidAtItsStep_AndTheLineIsTheOthers()
    {
        var (recipe, parameters) = SplitPasta(step: 2);

        var html = await RenderAsync(recipe, parameters);
        var steps = Whitespace().Replace(html, " ").Split("data-step>");

        Assert.DoesNotContain("data-cook-portion>", steps[1] + steps[2], StringComparison.Ordinal);
        Assert.Contains("Die Portion für Robin abnehmen, bevor Crème fraîche dazukommt. <span class=\"split-offer__portion\">Für Robin: 75 g Kokosmilch.</span>", steps[3], StringComparison.Ordinal);
        Assert.Contains("Die Portion für Lena abnehmen, bevor Oliven dazukommt.", steps[3], StringComparison.Ordinal);
        Assert.True(steps[3].IndexOf("data-cook-portion", StringComparison.Ordinal) < steps[3].IndexOf("cook-step__text", StringComparison.Ordinal));
        foreach (var screen in new[] { steps[1], steps[3] })
        {
            Assert.Contains("data-cook-portion-line", screen, StringComparison.Ordinal);
            Assert.Contains("150", screen, StringComparison.Ordinal);
            Assert.DoesNotContain("225", screen, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task APortionAlreadyOut_IsNotTakenOutAgain()
    {
        var (recipe, _) = SplitPasta(step: 1);
        var cheese = recipe.Flags[0] with { DisplayName = "Käse", CanonicalName = "käse", SuggestedSubstitution = null, Alternatives = [] };
        recipe = recipe with
        {
            Ingredients =
            [
                recipe.Ingredients[0],
                new RecipeIngredientDto("Käse", "käse", null, null, "Supporting", Split: new SplitPoint(2, SplitKind.Pot)),
                recipe.Ingredients[1] with { Split = new SplitPoint(2, SplitKind.Pot) },
            ],
            Flags = [recipe.Flags[0], cheese],
            SplitPicks = ["crème fraîche", "käse"],
            TastePicks = ["r"],
        };
        PersonProfile[] people = [new("a", "Alex", new(false, false, true)), new("r", "Robin", new(false, true, true)) { Dislikes = ["Oliven"] }];

        var html = await RenderAsync(recipe, new()
        {
            [nameof(CookingContent.Splits)] = SplitLines.Picked(recipe, people),
            [nameof(CookingContent.TasteSplits)] = TasteSplits.Picked(recipe, people),
        });
        var steps = Whitespace().Replace(html, " ").Split("data-step>");

        Assert.Contains("Die Portion für Robin abnehmen, bevor Crème fraîche dazukommt.", steps[2], StringComparison.Ordinal);
        Assert.DoesNotContain("abnehmen", steps[3], StringComparison.Ordinal);
        Assert.Contains("Für Robin: ohne Käse.", steps[3], StringComparison.Ordinal);
        Assert.Contains("Für Robin: ohne Oliven.", steps[3], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(SplitKind.Pot, SplitKind.Dish, "Die Portion für Robin in eine eigene kleine Form geben, bevor Käse dazukommt.")]
    [InlineData(SplitKind.Dish, SplitKind.Pot, "Für Robin: ohne Käse.")]
    [InlineData(SplitKind.Pot, SplitKind.Serve, "Für Robin: ohne Käse.")]
    [InlineData(SplitKind.Serve, SplitKind.Pot, "Die Portion für Robin abnehmen, bevor Käse dazukommt.")]
    public void LaterStep_SaysWhatThePortionStillNeeds(SplitKind first, SplitKind then, string expected)
    {
        var recipe = SplitPasta(step: 1).Recipe;
        PersonProfile[] robin = [new("r", "Robin", new(false, true, true))];
        TasteSplit[] tastes = [new(["olive"], ["Oliven"], new(1, first), robin, true), new(["käse"], ["Käse"], new(2, then), robin, true)];

        var notes = PortionNotes.ByStep(Texts.For(UiLanguage.German), recipe, [null, null], new Dictionary<FlaggedIngredientDto, PickedSplit>(), tastes, 1);

        Assert.Equal(expected, Assert.Single(notes[2]).Text);
    }

    [Fact]
    public void SomebodyJoinsAPortionAlreadyOut_OnlyTheirsIsTakenOut()
    {
        var recipe = SplitPasta(step: 1).Recipe;
        PersonProfile robin = new("r", "Robin", new(false, true, true)), lena = new("l", "Lena", new(false, false, true));
        TasteSplit[] tastes = [new(["olive"], ["Oliven"], new(1, SplitKind.Pot), [robin], true), new(["käse"], ["Käse"], new(2, SplitKind.Pot), [robin, lena], true)];

        var notes = PortionNotes.ByStep(Texts.For(UiLanguage.German), recipe, [null, null], new Dictionary<FlaggedIngredientDto, PickedSplit>(), tastes, 1);

        Assert.Equal(new PortionNote("Die Portion für Lena abnehmen, bevor Käse dazukommt.", "Für Robin, Lena: ohne Käse."), Assert.Single(notes[2]));
    }

    [Fact]
    public async Task PortionTakenOut_AStepTheTextDoesNotHave_IsSaidAtTheLine()
    {
        var (recipe, parameters) = SplitPasta(step: 9);

        var html = await RenderAsync(recipe, parameters);

        Assert.DoesNotContain("data-cook-portion>", html, StringComparison.Ordinal);
        Assert.Contains("Die Portion für Robin abnehmen, bevor Crème fraîche dazukommt. Für Robin: 75 g", html, StringComparison.Ordinal);
        Assert.Equal(2, Count(html, "Die Portion für Lena abnehmen, bevor Oliven dazukommt.")); // prepare screen and "Dafür brauchst du"
    }

    [Fact]
    public async Task PortionTakenOut_IsSaidToo_WhenAnotherProblemHasNoLine()
    {
        var (recipe, _) = SplitPasta(step: 2);
        recipe = recipe with { Flags = [.. recipe.Flags, recipe.Flags[0] with { DisplayName = "Kapern", CanonicalName = "kapern" }] };
        PersonProfile[] people = [new("a", "Alex", new(false, false, true)), new("r", "Robin", new(false, true, true))];

        var html = await RenderAsync(recipe, new() { [nameof(CookingContent.Splits)] = SplitLines.Picked(recipe, people) });

        Assert.Contains("data-cook-portion>", html, StringComparison.Ordinal);
        Assert.Contains("data-cook-portion-line", html, StringComparison.Ordinal);
        var watch = html[html.IndexOf("cook-step__watch", StringComparison.Ordinal)..];
        watch = watch[..watch.IndexOf("</ul>", StringComparison.Ordinal)];
        Assert.Contains("Kapern", watch, StringComparison.Ordinal);
        Assert.DoesNotContain("Crème fraîche", watch, StringComparison.Ordinal);
    }

    private static (RecipeDetail Recipe, Dictionary<string, object?> Parameters) SplitPasta(int step)
    {
        var eatsAll = new IntoleranceSettings(false, false, true);
        var coconut = new SubstitutionDto("Kokosmilch", "Any", "Acceptable", "", Remaining: new LoadDto("WellTolerated", false, "None", [], []));
        PersonProfile[] people = [new("a", "Alex", eatsAll), new("r", "Robin", new(false, true, true)), new("l", "Lena", eatsAll) { Dislikes = ["Oliven"] }];
        var recipe = (TestData.MakeDetail(TestData.ValidId, Verdict.Yellow) with
        {
            Ingredients =
            [
                new RecipeIngredientDto("225 g Crème fraîche", "crème fraîche", 225, "g", "Supporting", Split: new SplitPoint(step, SplitKind.Pot)),
                new RecipeIngredientDto("Oliven", "olive", null, null, "Supporting", Split: new SplitPoint(step, SplitKind.Pot)),
            ],
            Flags = [new FlaggedIngredientDto("Crème fraîche", "Supporting", "WellTolerated", [], false, "High", coconut,
                Contains: ["Milk"], Alternatives: [coconut], CanonicalName: "crème fraîche")],
            Instructions = ["Pasta kochen.", "Crème fraîche und Oliven einrühren."],
            SplitPicks = ["crème fraîche"],
            TastePicks = ["l"],
        }).EvaluatedFor([.. people.Select(p => p.Settings)]);
        return (recipe, new()
        {
            [nameof(CookingContent.Splits)] = SplitLines.Picked(recipe, people),
            [nameof(CookingContent.TasteSplits)] = TasteSplits.For(recipe, people),
        });
    }

    [Fact]
    public async Task ASentenceLeftOut_TakesItsPictureAlong()
    {
        var recipe = TestData.MakeDetail(TestData.ValidId, Verdict.Yellow) with
        {
            Ingredients = [new("50 g Mandeln", "mandel", 50, "g", "Garnish", "Mandeln"), new("300 g Couscous", "couscous", 300, "g", "Defining", "Couscous")],
            Flags = [],
            Instructions = ["Mandeln in einer trockenen Pfanne r\u00f6sten. Couscous nach Packungsangabe zubereiten."],
        };

        Assert.Contains("data-scene=\"pan\"", await RenderAsync(recipe), StringComparison.Ordinal);

        var without = await RenderAsync(recipe, new()
        {
            [nameof(CookingContent.LeftOut)] = (List<string>)["mandel", "Mandeln"],
            [nameof(CookingContent.LeftOutLines)] = new HashSet<int> { 0 },
        });
        Assert.DoesNotContain("trockenen Pfanne", without, StringComparison.Ordinal);
        Assert.DoesNotContain("data-scene", without, StringComparison.Ordinal);
    }

    [Fact]
    public void Chrome_KeepsTheScreenOn_AndOffersATimer()
    {
        var chrome = CookChrome.For(Texts.For(UiLanguage.German), "Shakshuka").ForApp();

        Assert.True(chrome.Focus);
        Assert.Equal(new ChromePress(CookChrome.TimerButton), Assert.Single(chrome.Actions).Action);
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    private static async Task<string> RenderAsync(RecipeDetail recipe, Dictionary<string, object?>? more = null)
    {
        var texts = Texts.For(UiLanguage.German);
        await using var services = new ServiceCollection()
            .AddSingleton(texts)
            .AddSingleton(DeviceMeasures.For(texts, MeasureSystem.Metric))
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<CookingContent>(ParameterView.FromDictionary(new Dictionary<string, object?>(more ?? [])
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
