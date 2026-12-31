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
            Assert.Contains("data-cook-timers", html, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task NoteAndMissingPortions_LeadToTheirSheets_OnlyWhereTheyCanBeChanged()
    {
        var recipe = Demo("demo-5");
        var parameters = Parameters(recipe, note: "Mehr Zitrone");
        parameters[nameof(RecipeContent.Unscaled)] = true;
        var asSample = await RenderAsync(recipe, parameters);
        parameters[nameof(RecipeContent.NoteHref)] = AppRoutes.Note(recipe.Id);
        parameters[nameof(RecipeContent.PortionsHref)] = AppRoutes.Portions(recipe.Id);
        var asHousehold = await RenderAsync(recipe, parameters);

        Assert.Contains("href=\"/recipe/demo-5/note\"", asHousehold, StringComparison.Ordinal);
        Assert.Contains("href=\"/recipe/demo-5/portions\"", asHousehold, StringComparison.Ordinal);
        Assert.Contains("Mehr Zitrone", asSample, StringComparison.Ordinal);
        Assert.DoesNotContain("/recipe/demo-5/note", asSample, StringComparison.Ordinal);
        Assert.Contains("Mengen wie im Rezept", asSample, StringComparison.Ordinal);
        Assert.DoesNotContain("portions__set", asSample, StringComparison.Ordinal);
        Assert.DoesNotContain("Mengen wie im Rezept", await RenderAsync(recipe), StringComparison.Ordinal);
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

    [Fact]
    public async Task AHomemadeLine_ShowsTheProblemItsOwnRecipeBrings()
    {
        var recipe = WithHomemadeStock(out var celery);

        var html = await RenderAsync(recipe, homemade: [new("gemüsebouillon", "stock", "Unsere Bouillon")]);

        var number = FlagText.BlockingFirst(recipe.Flags).ToList().IndexOf(celery) + 1;
        Assert.Equal(1, Count(html, "ingredients__item--warn"));
        Assert.Contains($"href=\"{AppRoutes.Why(recipe.Id, number)}\"", html, StringComparison.Ordinal);
        Assert.Contains("<a class=\"ingredients__homemade\" href=\"/recipe/stock\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-testid=\"unmarked\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AHomemadeLineWithTwoProblems_OpensBoth()
    {
        var recipe = WithHomemadeStock(out var celery);
        recipe = recipe with { Flags = [.. recipe.Flags, celery with { DisplayName = "Lauch", CanonicalName = "lauch" }] };

        var html = await RenderAsync(recipe, homemade: [new("gemüsebouillon", "stock", "Unsere Bouillon")]);

        var reasons = FlagText.BlockingFirst(recipe.Flags).ToList();
        Assert.All(["Sellerie", "Lauch"], name => Assert.Matches(
            $"href=\"{AppRoutes.Why(recipe.Id, reasons.FindIndex(f => f.DisplayName == name) + 1)}\"[^>]*><span class=\"[^\"]*\">{name}<", html));
        Assert.DoesNotContain("data-testid=\"unmarked\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AHomemadeLineWithOneProblemTwice_NamesItOnce()
    {
        var recipe = WithHomemadeStock(out var celery);
        recipe = recipe with { Flags = [.. recipe.Flags, celery with { Grams = 5 }] };

        var html = await RenderAsync(recipe, homemade: [new("gemüsebouillon", "stock", "Unsere Bouillon")]);

        Assert.Equal(1, Count(html, "ingredients__action--ask"));
        Assert.DoesNotContain("data-testid=\"unmarked\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AHomemadeLine_KeepsItsReason_InTheAdaptedView()
    {
        var recipe = WithHomemadeStock(out var celery);
        // The own recipe contains a bought stock itself, with a substitute that belongs there.
        var stock = celery with { DisplayName = "Gemüsebouillon", CanonicalName = "gemüsebouillon" };
        recipe = recipe with { Flags = [recipe.Flags[0], stock] };

        var html = await RenderAsync(recipe, homemade: [new("gemüsebouillon", "stock", "Unsere Bouillon")]);

        // Only the quark is replaced; the homemade line keeps its text and its reason.
        Assert.Equal(1, Count(html, "ingredients__item--adapted"));
        Assert.Contains("ingredients__item--warn", html, StringComparison.Ordinal);
        Assert.Contains("ingredients__action--ask", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-testid=\"unmarked\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ACarriedReason_IsNamedAboveTheList_WhenItsLineShowsASubstitute()
    {
        var recipe = WithHomemadeStock(out var celery);
        // The quark's shown name is the homemade line's name, so its substitute lands there too.
        recipe = recipe with { Flags = [recipe.Flags[0] with { DisplayName = "Gemüsebouillon", CanonicalName = "quark" }, celery] };

        var html = await RenderAsync(recipe, homemade: [new("gemüsebouillon", "stock", "Unsere Bouillon")]);

        Assert.Equal(2, Count(html, "ingredients__item--adapted"));
        var unmarked = html[html.IndexOf("data-testid=\"unmarked\"", StringComparison.Ordinal)..];
        Assert.Contains("Sellerie", unmarked[..unmarked.IndexOf("</p>", StringComparison.Ordinal)], StringComparison.Ordinal);
    }

    [Fact]
    public async Task AReasonNoLineShows_IsNamedAboveTheList()
    {
        var recipe = WithHomemadeStock(out var celery);

        var html = await RenderAsync(recipe);

        var number = FlagText.BlockingFirst(recipe.Flags).ToList().IndexOf(celery) + 1;
        Assert.Contains("data-testid=\"unmarked\"", html, StringComparison.Ordinal);
        Assert.Contains($"<a class=\"swap-link\" href=\"{AppRoutes.Why(recipe.Id, number)}\">Sellerie</a>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SwitchingTheText_KeepsEachTickOnItsIngredient()
    {
        var recipe = Demo("demo-3");
        // Quark left out: every line after it moves up in the adapted view.
        recipe = recipe with { Flags = [recipe.Flags[0] with { SuggestedSubstitution = null, Alternatives = [] }] };
        await using var services = Services(recipe, MeasureSystem.Metric);
        await using var page = new TickingRenderer(services);
        var last = recipe.Ingredients.Count - 1;

        await page.ShowAsync(Parameters(recipe));
        Assert.Equal(last, page.Boxes().Count);
        await page.TickAsync(last);
        Assert.Equal([last], page.Ticked());

        await page.ShowAsync(Parameters(recipe, version: RecipeVersion.Original));
        Assert.Equal(last + 1, page.Boxes().Count);
        Assert.Equal([last], page.Ticked());

        await page.ShowAsync(Parameters(recipe));
        Assert.Equal([last], page.Ticked());
    }

    [Fact]
    public async Task OurVersionAndTheOriginal_KeepTheirOwnTickedSteps()
    {
        var original = Demo("demo-3");
        var ours = original with { Instructions = ["Ofen vorheizen.", .. original.Instructions] };
        var own = new OwnVersionNote(1, 0);
        await using var services = Services(ours, MeasureSystem.Metric);
        await using var page = new TickingRenderer(services);

        await page.ShowAsync(Parameters(ours, own: own));
        await page.TickStepAsync(0);
        await page.TickStepAsync(1);
        Assert.Equal([0, 1], page.TickedSteps());
        Assert.Empty(page.Ticked());

        await page.ShowAsync(Parameters(original, version: RecipeVersion.Original, own: own));
        Assert.Empty(page.TickedSteps());
        await page.TickStepAsync(2);

        await page.ShowAsync(Parameters(ours, own: own));
        Assert.Equal([0, 1], page.TickedSteps());
    }

    [Fact]
    public async Task ASwappedLine_KeepsItsTickAsWritten()
    {
        var recipe = Demo("demo-3");
        await using var services = Services(recipe, MeasureSystem.Metric);
        await using var page = new TickingRenderer(services);
        var quark = IngredientMarks.Match(recipe.Ingredients, recipe.Flags).ToList().FindIndex(m => m is not null);

        await page.ShowAsync(Parameters(recipe));
        await page.TickAsync(quark);
        await page.ShowAsync(Parameters(recipe, version: RecipeVersion.Original));

        Assert.Equal([quark], page.Ticked());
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
        Assert.Contains("data-testid=\"left-out-fold\"", html, StringComparison.Ordinal);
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

    internal static RecipeDetail Demo(string id) =>
        DemoRecipes.Samples.Recipes.Single(r => r.Recipe.Id == id).Recipe.EvaluatedFor([DemoRecipes.Samples.Person.Settings]);

    private static RecipeDetail WithHomemadeStock(out FlaggedIngredientDto celery)
    {
        var recipe = Demo("demo-3");
        celery = recipe.Flags[0] with { DisplayName = "Sellerie", CanonicalName = "sellerie", Via = "stock" };
        return recipe with
        {
            Ingredients = [.. recipe.Ingredients, new RecipeIngredientDto("1 l Gemüsebouillon", "gemüsebouillon", 1, "l", "Supporting")],
            Flags = [recipe.Flags[0], celery],
        };
    }

    [Fact]
    public async Task PortionTakenOut_ShowsAtItsLine_WhenAnotherProblemHasNoLine()
    {
        PersonProfile[] people = [new("a", "Alex", new(false, false, true)), new("r", "Robin", new(false, true, true))];
        var cream = new FlaggedIngredientDto("Sahne", "Supporting", "WellTolerated", [], false, "High", null, Contains: ["Milk"], CanonicalName: "sahne");
        var recipe = (TestData.MakeDetail(TestData.ValidId, Verdict.Yellow) with
        {
            Ingredients = [new RecipeIngredientDto("200 ml Sahne", "sahne", 200, "ml", "Supporting", Split: new SplitPoint(1, SplitKind.Pot))],
            Flags = [cream, cream with { DisplayName = "Kapern", CanonicalName = "kapern" }],
            SplitPicks = ["sahne"],
        }).EvaluatedFor([.. people.Select(p => p.Settings)]);
        var parameters = Parameters(recipe);
        parameters[nameof(RecipeContent.People)] = people;

        var html = await RenderAsync(recipe, parameters);

        Assert.Contains("100 ml", html, StringComparison.Ordinal);
        Assert.Contains("Für Robin: ohne Sahne.", html, StringComparison.Ordinal);
        var unmarked = html[html.IndexOf("data-testid=\"unmarked\"", StringComparison.Ordinal)..];
        Assert.DoesNotContain("Sahne", unmarked[..unmarked.IndexOf("</p>", StringComparison.Ordinal)], StringComparison.Ordinal);
    }

    private static async Task<string> RenderAsync(RecipeDetail recipe, MeasureSystem system = MeasureSystem.Metric, double factor = 1.0,
        string? version = null, OwnVersionNote? own = null, string? note = null, IReadOnlyList<StoredHomemadeLink>? homemade = null) =>
        await RenderAsync(recipe, Parameters(recipe, factor, version, own, note, homemade), system);

    private static async Task<string> RenderAsync(RecipeDetail recipe, Dictionary<string, object?> parameters, MeasureSystem system = MeasureSystem.Metric)
    {
        await using var services = Services(recipe, system);
        await using var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);
        return await renderer.Dispatcher.InvokeAsync(async () =>
            WebUtility.HtmlDecode((await renderer.RenderComponentAsync<RecipeContent>(
                ParameterView.FromDictionary(parameters))).ToHtmlString()));
    }

    private static ServiceProvider Services(RecipeDetail recipe, MeasureSystem system)
    {
        var texts = Texts.For(UiLanguage.German);
        return new ServiceCollection()
            .AddSingleton(texts)
            .AddSingleton(DeviceMeasures.For(texts, system))
            .AddSingleton<ISeasonMonth, January>()
            .AddSingleton<NavigationManager>(new Address($"/recipe/{recipe.Id}"))
            .BuildServiceProvider();
    }

    private static Dictionary<string, object?> Parameters(RecipeDetail recipe, double factor = 1.0,
        string? version = null, OwnVersionNote? own = null, string? note = null, IReadOnlyList<StoredHomemadeLink>? homemade = null) => new()
        {
            [nameof(RecipeContent.Recipe)] = recipe,
            [nameof(RecipeContent.Factor)] = factor,
            [nameof(RecipeContent.People)] = new[] { DemoRecipes.Samples.Person },
            [nameof(RecipeContent.Party)] = "Robin",
            [nameof(RecipeContent.Version)] = version,
            [nameof(RecipeContent.Own)] = own,
            [nameof(RecipeContent.Note)] = note,
            [nameof(RecipeContent.Homemade)] = homemade ?? [],
        };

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
