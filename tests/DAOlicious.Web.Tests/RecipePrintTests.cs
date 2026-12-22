using System.Text.RegularExpressions;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>Print view of the recipe page: button, footnote numbers, source and caveat on paper.</summary>
public sealed partial class RecipePrintTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-print-" + Guid.NewGuid().ToString("N"));
    private readonly ProfileStore _people;

    public RecipePrintTests()
    {
        _people = new ProfileStore(Path.Combine(_dir, "profiles.json"));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private static FlaggedIngredientDto Flag(string name, string canonical, string histamine, string lactose) =>
        new(name, "garnish", histamine, [], false, lactose, null, CanonicalName: canonical);

    private async Task<string> PageAsync(RecipeDetail recipe, string address = "")
    {
        var query = new FakeRecipeQuery();
        query.Setup(recipe.Id, recipe);
        await using var factory = new ProfileTestFactory(query, _people);
        using var client = factory.CreateClient();
        return await client.GetStringAsync(new Uri("/recipe/" + recipe.Id + address, UriKind.Relative));
    }

    [Fact]
    public async Task FlaggedIngredients_CarryTheNumberOfTheirReason()
    {
        // The original: the adapted view would leave both lines out (no substitute, not load-bearing).
        var html = await PageAsync(LeaveOutGratin(), "?version=original");

        // Same order as the "Why?" list, which print.css numbers 1, 2, ...
        var numbers = FootnotePattern().Matches(html).Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(["1", "2"], numbers);
        Assert.True(html.IndexOf("2 Tomaten", StringComparison.Ordinal) < html.IndexOf(">1</sup>", StringComparison.Ordinal));
        Assert.True(html.IndexOf("200 ml Sahne", StringComparison.Ordinal) < html.IndexOf(">2</sup>", StringComparison.Ordinal));
    }

    [Fact]
    public async Task OnlyLinesToLeaveOut_StillGiveTheAdaptedView()
    {
        var html = ShownPage.Of(await PageAsync(LeaveOutGratin()));

        Assert.Contains("adapt__switch", html, StringComparison.Ordinal);
        Assert.Contains("2 Zutaten weggelassen", html, StringComparison.Ordinal);
        Assert.Contains("data-testid=\"left-out\"", html, StringComparison.Ordinal);
        // The count and the names sit together in the "Warum?" sheet, each name opening its reason,
        // and once more for paper, where the sheet does not print.
        Assert.Contains("data-testid=\"adapt-changes\"", html, StringComparison.Ordinal);
        Assert.Contains("data-version-part=\"why-changes\"", html, StringComparison.Ordinal);
        Assert.Contains("class=\"print-only\" data-version-part=\"print-changes\"", html, StringComparison.Ordinal);
        Assert.Matches("data-testid=\"left-out\">[^<]*<button type=\"button\" class=\"swap-link\" popovertarget=\"why-", html);
        Assert.True(html.IndexOf("2 Zutaten weggelassen", StringComparison.Ordinal) < html.IndexOf("data-testid=\"left-out\"", StringComparison.Ordinal));
        var list = html[html.IndexOf("class=\"list ingredients\"", StringComparison.Ordinal)..];
        Assert.DoesNotContain("Tomaten", list[..list.IndexOf("</ul>", StringComparison.Ordinal)], StringComparison.Ordinal);
        Assert.Empty(FootnotePattern().Matches(html));
    }

    [Fact]
    public async Task LeftOutLines_LeaveTheSteps_OrAreStruckThrough_InTheAdaptedViewOnly()
    {
        var recipe = LeaveOutGratin() with { Instructions = ["Tomaten würfeln.", "Kartoffeln und Tomaten schichten."] };

        var adapted = ShownPage.Of(await PageAsync(recipe));
        var steps = adapted[adapted.IndexOf("class=\"steps\"", StringComparison.Ordinal)..];
        // A step about the left-out line alone keeps its words, struck through; elsewhere the line simply goes.
        _ = Assert.Single(LeftOutMarkPattern().Matches(steps));
        Assert.Contains("Kartoffeln schichten.", steps, StringComparison.Ordinal);

        var original = ShownPage.Of(await PageAsync(recipe, "?version=original"));
        Assert.DoesNotContain("adapted--out", original, StringComparison.Ordinal);
    }

    private static RecipeDetail LeaveOutGratin() => TestData.MakeDetail("gratin", Verdict.Yellow) with
    {
        Ingredients =
        [
            new("2 Tomaten", "tomate", 2, null, "Supporting"),
            new("800 g Kartoffeln", "kartoffel", 800, "g", "Defining"),
            new("200 ml Sahne", "sahne", 200, "ml", "Supporting"),
        ],
        Flags = [Flag("Tomate", "tomate", "Avoid", "None"), Flag("Sahne", "sahne", "WellTolerated", "High")],
    };

    [Fact]
    public async Task PrintButton_IsHiddenUntilTheScriptShowsIt()
    {
        var html = await PageAsync(TestData.MakeDetail("gratin", Verdict.Green));

        Assert.Matches("<button type=\"button\" class=\"more-row\" data-print hidden", html);
        Assert.Contains("js/bundle.", html, StringComparison.Ordinal); // print.js is part of it (ScriptBundleTests)
        Assert.Contains("css/bundle.", html, StringComparison.Ordinal); // print.css is part of it (StyleBundleTests)
    }

    [Fact]
    public async Task PaperFooter_NamesTheSource_AndTheCaveat()
    {
        var html = await PageAsync(TestData.MakeDetail("gratin", Verdict.Green));

        var footer = FooterPattern().Match(html);
        Assert.True(footer.Success);
        Assert.Contains(TestData.ValidUrl, footer.Value, StringComparison.Ordinal);
        Assert.Contains("Kein medizinisches Versprechen", footer.Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HandTypedRecipe_PrintsNoSourceLine_ButKeepsTheButton()
    {
        var html = await PageAsync(TestData.MakeDetail("gratin", Verdict.Green) with { SourceUrl = "manual" });

        var footer = FooterPattern().Match(html);
        Assert.True(footer.Success);
        Assert.DoesNotContain("Quelle:", footer.Value, StringComparison.Ordinal);
        Assert.Contains("data-print", html, StringComparison.Ordinal);
    }

    [GeneratedRegex("<s class=\"adapted--out\">Tomaten</s><span class=\"visually-hidden\"> \\(weglassen\\)</span>")]
    private static partial Regex LeftOutMarkPattern();

    [GeneratedRegex("<sup class=\"print-only\">(\\d+)</sup>")]
    private static partial Regex FootnotePattern();

    [GeneratedRegex("<footer class=\"print-only recipe__print-foot\">.*?</footer>", RegexOptions.Singleline)]
    private static partial Regex FooterPattern();
}
