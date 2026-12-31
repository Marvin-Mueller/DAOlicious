using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>Cooking mode (docs/features/cooking-mode.md): durations as timers, ingredients per step, the page.</summary>
public sealed class CookingModeTests : IDisposable
{
    private readonly TestDataDir _dir = new("dao-cook-");
    private readonly FakeRecipeQuery _query = new();
    private readonly ProfileTestFactory _factory;

    private static readonly RecipeIngredientDto[] Lines =
    [
        new("2 Zwiebeln", "zwiebel", 2, null, "Supporting", "Zwiebeln"),
        new("200 ml Sahne", "sahne", 200, "ml", "Supporting", "Sahne"),
        new("1 Ei", "ei", 1, null, "Supporting", "Ei"),
        new("Salz", "salz", null, null, "Garnish", "Salz"),
    ];

    public CookingModeTests()
    {
        _query.Setup(TestData.ValidId, TestData.MakeDetail(TestData.ValidId, Verdict.Yellow, ["sahne"]) with
        {
            Ingredients = Lines,
            Instructions = ["Die Zwiebeln würfeln und 5 Minuten andünsten.", "Sahne dazugeben, 1 Std. ziehen lassen."],
        });
        _factory = new ProfileTestFactory(_query, new ProfileStore(Path.Combine(_dir, "profiles.json")));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _factory.Dispose();
        _dir.Dispose();
    }

    [Theory]
    [InlineData("10 Minuten köcheln lassen.", "10 Minuten", 600)]
    [InlineData("Im Ofen 1 Std. 30 Min. backen", "1 Std. 30 Min.", 5400)]
    [InlineData("5-10 Min. braten", "5-10 Min.", 300)]
    [InlineData("eine halbe Stunde ruhen lassen", "halbe Stunde", 1800)]
    [InlineData("1,5 Stunden schmoren", "1,5 Stunden", 5400)]
    [InlineData("eine Stunde marinieren", "eine Stunde", 3600)]
    [InlineData("30 Sekunden mixen", "30 Sekunden", 30)]
    [InlineData("Simmer for 20 minutes.", "20 minutes", 1200)]
    [InlineData("Bake for 2 to 3 hours.", "2 to 3 hours", 7200)]
    [InlineData("Rest for half an hour.", "half an hour", 1800)]
    [InlineData("Cocina de 5 a 10 minutos.", "5 a 10 minutos", 300)]
    [InlineData("Deja reposar una hora.", "una hora", 3600)]
    [InlineData("Hornear 45 min a 180 °C.", "45 min", 2700)]
    [InlineData("1/4 Stunde backen", "1/4 Stunde", 900)]
    [InlineData("3/4 Stunde ruhen lassen", "3/4 Stunde", 2700)]
    [InlineData("1 1/2 Stunden schmoren", "1 1/2 Stunden", 5400)]
    [InlineData("Simmer for 2 ½ hours.", "2 ½ hours", 9000)]
    [InlineData("¾ Stunde ziehen lassen", "¾ Stunde", 2700)]
    [InlineData("zwei bis drei Stunden marinieren", "zwei bis drei Stunden", 7200)]
    [InlineData("Braise for two to three hours.", "two to three hours", 7200)]
    public void Durations_BecomeTimers(string step, string text, int seconds)
    {
        var timer = Assert.Single(StepTimers.Split(step), p => p.Seconds is not null);
        Assert.Equal(text, timer.Text);
        Assert.Equal(seconds, timer.Seconds);
        Assert.Equal(step, string.Concat(StepTimers.Split(step).Select(p => p.Text)));
    }

    [Theory]
    [InlineData("Bei 180 Grad backen.")]
    [InlineData("2 Hackfleischbällchen formen.")]
    [InlineData("48 Stunden marinieren.")]
    [InlineData("Für ein paar Minuten ruhen lassen.")]
    public void NoDuration_NoTimer(string step) =>
        Assert.DoesNotContain(StepTimers.Split(step), p => p.Seconds is not null);

    [Fact]
    public void TwoDurations_TwoTimers()
    {
        var timers = StepTimers.Split("5 Minuten anbraten, dann 20 Minuten köcheln.").Where(p => p.Seconds is not null);
        Assert.Equal([300, 1200], timers.Select(t => t.Seconds!.Value));
    }

    [Theory]
    [InlineData("Die Zwiebelwürfel glasig dünsten.", new[] { 0 })]
    [InlineData("Mit Sahne ablöschen, salzen.", new[] { 1, 3 })]
    [InlineData("Das Ei verquirlen.", new[] { 2 })]
    [InlineData("Eis dazu servieren.", new int[0])]
    [InlineData("Alles gut verrühren.", new int[0])]
    public void Step_NamesItsIngredients(string step, int[] expected) =>
        Assert.Equal(expected, StepIngredients.For(step, Lines));

    [Fact]
    public void ExactName_WinsOverPrefix()
    {
        RecipeIngredientDto[] lines = [new("4 Tomaten", "tomate", 4, null, "Defining", "Tomaten"),
            new("2 EL Tomatenmark", "tomatenmark", 2, "EL", "Supporting", "Tomatenmark")];
        Assert.Equal([1], StepIngredients.For("Tomatenmark kurz anrösten.", lines));
        Assert.Equal([0, 1], StepIngredients.For("Tomaten und Tomatenmark dazugeben.", lines));
    }

    [Fact]
    public async Task FlagsWithoutTheirLine_AreListedOnTheFirstScreen()
    {
        // "Eier (Huhn)" finds no line, so IngredientMarks marks nothing: the flags must still show.
        _query.Setup(TestData.ValidId, TestData.MakeDetail(TestData.ValidId, Verdict.Yellow, ["sahne", "Eier (Huhn)"]) with
        {
            Ingredients = Lines,
            Instructions = ["Alles verrühren."],
        });
        using var client = _factory.CreateClient();
        var html = WebUtility.HtmlDecode(await client.GetStringAsync(new Uri($"/recipe/{TestData.ValidId}/cook", UriKind.Relative)));

        Assert.Contains("Darauf achten", html, StringComparison.Ordinal);
        Assert.Contains("Eier (Huhn)", html, StringComparison.Ordinal);
        Assert.Contains("verdict--warn", html, StringComparison.Ordinal);
        // A watched ingredient has no amount, so it gets no (empty) amount column.
        Assert.Matches("cook-step__line\"><span class=\"shop-item__body\"><span class=\"shop-item__name\">Eier \\(Huhn\\)</span> <span class=\"shop-item__note", html);
    }

    [Fact]
    public async Task AllFlagsOnTheirLines_NoExtraList()
    {
        using var client = _factory.CreateClient();
        // As written: the adapted view leaves the cream out (no substitute, not load-bearing).
        var html = WebUtility.HtmlDecode(await client.GetStringAsync(new Uri($"/recipe/{TestData.ValidId}/cook?version=original", UriKind.Relative)));

        Assert.DoesNotContain("Darauf achten", html, StringComparison.Ordinal);
        // A flagged line reads as words (read aloud, copied): a real space between the name and its note.
        Assert.Matches("Sahne</span>\\s+<span class=\"shop-item__note", html);
    }

    [Fact]
    public void NameListedTwice_GoesToOneStepEach()
    {
        RecipeIngredientDto[] lines = [new("150 g Zucker", "zucker", 150, "g", "Supporting", "Zucker"),
            new("150 g Margarine", "margarine", 150, "g", "Supporting", "Margarine"),
            new("450 g Zucker", "zucker", 450, "g", "Supporting", "Zucker"),
            new("1000 g Quark", "quark", 1000, "g", "Defining", "Quark")];
        var used = StepIngredients.ForAll(
            ["Aus Margarine und Zucker einen Teig kneten.", "Für die Füllung Zucker und Quark verrühren.", "Mit Zucker bestreuen."],
            lines);
        Assert.Equal([0, 1], used[0]);
        Assert.Equal([2, 3], used[1]);
        Assert.Equal([2], used[2]);
    }

    [Fact]
    public void NameListedTwice_OneStepNamesIt_KeepsBoth()
    {
        RecipeIngredientDto[] lines = [new("150 g Zucker", "zucker", 150, "g", "Supporting", "Zucker"),
            new("450 g Zucker", "zucker", 450, "g", "Supporting", "Zucker")];
        var used = StepIngredients.ForAll(["Den Zucker abwiegen.", "Alles verrühren."], lines);
        Assert.Equal([0, 1], used[0]);
        Assert.Empty(used[1]);
    }

    [Fact]
    public void Step_MatchesWithoutAccents_AndPlurals()
    {
        RecipeIngredientDto[] lines = [new("200 g Crème fraîche", "creme fraiche", 200, "g", "Supporting", "Crème fraîche"),
            new("3 tomatoes", "tomate", 3, null, "Defining", "tomatoes")];
        Assert.Equal([0, 1], StepIngredients.For("Stir in the creme fraiche and the tomato.", lines));
    }

    [Fact]
    public async Task CookingPage_ShowsStepsTimersAndSubstitutes()
    {
        using var client = _factory.CreateClient();
        var html = WebUtility.HtmlDecode(await client.GetStringAsync(new Uri($"/recipe/{TestData.ValidId}/cook", UriKind.Relative)));

        Assert.Contains("data-cook=\"" + TestData.ValidId + "\"", html, StringComparison.Ordinal);
        Assert.Contains("Zutaten bereitlegen", html, StringComparison.Ordinal);
        Assert.Contains("Schritt 2 von 2", html, StringComparison.Ordinal);
        Assert.Contains("data-timer=\"300\"", html, StringComparison.Ordinal);
        Assert.Contains("data-timer=\"3600\"", html, StringComparison.Ordinal);
        Assert.Contains("Dafür brauchst du", html, StringComparison.Ordinal);
        Assert.Contains("data-cook-check=\"3\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LongStep_HasOneScreenPerPart_AndTheRemarkAsNote()
    {
        _query.Setup(TestData.ValidId, TestData.MakeDetail(TestData.ValidId, Verdict.Yellow, ["sahne"]) with
        {
            Ingredients = Lines,
            Instructions =
            [
                "Die Zwiebeln schälen und in feine Würfel schneiden, dabei die Wurzel stehen lassen, damit nichts zerfällt. "
                + "Die Sahne in einem kleinen Topf langsam erhitzen und 5 Minuten leicht köcheln lassen, bis sie etwas eindickt. "
                + "Anmerkung: Ergibt vier Portionen.",
            ],
        });
        using var client = _factory.CreateClient();
        var html = WebUtility.HtmlDecode(await client.GetStringAsync(new Uri($"/recipe/{TestData.ValidId}/cook", UriKind.Relative)));

        Assert.Contains("Teil 1 von 2", html, StringComparison.Ordinal);
        Assert.Contains("Teil 2 von 2", html, StringComparison.Ordinal);
        Assert.Contains("id=\"schritt-2\"", html, StringComparison.Ordinal);
        Assert.Contains("cook-step__note", html, StringComparison.Ordinal);
        Assert.Contains("Anmerkung: Ergibt vier Portionen.", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LeftOutLine_IsNotLaidOut_ButNamed_AsOnTheRecipePage()
    {
        _query.Setup(TestData.ValidId, TestData.MakeDetail(TestData.ValidId, Verdict.Yellow) with
        {
            Ingredients =
            [
                new("2 Tomaten", "tomate", 2, null, "Supporting", "Tomaten"),
                new("800 g Kartoffeln", "kartoffel", 800, "g", "Defining", "Kartoffeln"),
            ],
            Flags = [new("Tomate", "garnish", "Avoid", [], false, "None", null, CanonicalName: "tomate")],
            Instructions = ["Kartoffeln und Tomaten schichten."],
        });
        using var client = _factory.CreateClient();
        var adapted = WebUtility.HtmlDecode(await client.GetStringAsync(new Uri($"/recipe/{TestData.ValidId}/cook", UriKind.Relative)));

        Assert.DoesNotContain("data-cook-check=\"0\"", adapted, StringComparison.Ordinal);
        Assert.Contains("data-cook-check=\"1\"", adapted, StringComparison.Ordinal);
        Assert.Contains("data-testid=\"cook-left-out\">Weggelassen: Tomaten</p>", adapted, StringComparison.Ordinal);

        var original = WebUtility.HtmlDecode(await client.GetStringAsync(new Uri($"/recipe/{TestData.ValidId}/cook?version=original", UriKind.Relative)));
        Assert.Contains("data-cook-check=\"0\"", original, StringComparison.Ordinal);
        Assert.DoesNotContain("cook-left-out", original, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FoodOnlyTheStepsName_IsLeftOutLikeALine_AndAWarningInTheOriginal()
    {
        _query.Setup(TestData.ValidId, TestData.MakeDetail(TestData.ValidId, Verdict.Yellow) with
        {
            Ingredients = [new("200 g Reis", "reis", 200, "g", "Defining", "Reis")],
            Flags = [new("Tomaten", "garnish", "Avoid", [], false, "None", null, CanonicalName: "tomaten", NamedIn: "step")],
            Instructions = ["Reis kochen.", "Mit Tomaten belegen."],
        });
        using var client = _factory.CreateClient();
        var adapted = WebUtility.HtmlDecode(await client.GetStringAsync(new Uri($"/recipe/{TestData.ValidId}/cook", UriKind.Relative)));
        var original = WebUtility.HtmlDecode(await client.GetStringAsync(new Uri($"/recipe/{TestData.ValidId}/cook?version=original", UriKind.Relative)));

        Assert.Contains("data-testid=\"cook-left-out\">Weggelassen: Tomaten</p>", adapted, StringComparison.Ordinal);
        Assert.DoesNotContain("cook-step__watch", adapted, StringComparison.Ordinal);
        Assert.DoesNotContain("cook-left-out", original, StringComparison.Ordinal);
        Assert.Contains("cook-step__watch", original, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RecipePage_LinksToCookingMode()
    {
        using var client = _factory.CreateClient();
        var html = await client.GetStringAsync(new Uri($"/recipe/{TestData.ValidId}", UriKind.Relative));

        Assert.Contains($"href=\"/recipe/{TestData.ValidId}/cook\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnknownRecipe_ShowsNotFound()
    {
        using var client = _factory.CreateClient();
        var response = await client.GetAsync(new Uri("/recipe/missing/cook", UriKind.Relative));
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("data-cook=", html, StringComparison.Ordinal);
    }
}
