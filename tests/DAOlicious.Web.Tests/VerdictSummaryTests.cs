using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Localization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace DAOlicious.Web.Tests;

/// <summary>The brief yellow card: only its label, every reason still reachable from "Warum?".</summary>
public sealed class VerdictSummaryTests
{
    [Fact]
    public async Task BriefYellow_ShowsOnlyTheLabel_AndTheSheetNeedsNoSentence_WhenEveryLineIsMarked()
    {
        var recipe = AppRecipeContentTests.Demo("demo-3");

        var card = await RenderAsync(recipe, inSheet: false);
        var sheet = await RenderAsync(recipe, inSheet: true);

        Assert.Contains("verdict-panel__label", card, StringComparison.Ordinal);
        Assert.DoesNotContain("Quark", card, StringComparison.Ordinal);
        Assert.Equal("", sheet.Trim());
    }

    [Fact]
    public async Task BriefYellow_NamesAReasonNoLineMarks_InTheSheet_NeverOnTheCard()
    {
        var recipe = AppRecipeContentTests.Demo("demo-3");
        recipe = recipe with { Flags = [recipe.Flags[0] with { CanonicalName = "topfen", DisplayName = "Topfen" }] };

        var card = await RenderAsync(recipe, inSheet: false);
        var sheet = await RenderAsync(recipe, inSheet: true);

        Assert.DoesNotContain("Topfen", card, StringComparison.Ordinal);
        Assert.Contains("Topfen", sheet, StringComparison.Ordinal);
        Assert.DoesNotContain("verdict-panel__label", sheet, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sheet_LinksEveryName_WhenOneReasonLeavesTheLinesUnmarked()
    {
        var recipe = AppRecipeContentTests.Demo("demo-3");
        var marked = recipe.Flags[0];
        recipe = recipe with { Flags = [marked, marked with { CanonicalName = "topfen", DisplayName = "Topfen" }] };

        var sheet = await RenderAsync(recipe, inSheet: true);

        Assert.Contains("popovertarget=\"why-1\"", sheet, StringComparison.Ordinal);
        Assert.Contains("popovertarget=\"why-2\"", sheet, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sheet_NamesAReason_ThatOnlyAnotherShownListMisses()
    {
        var recipe = AppRecipeContentTests.Demo("demo-3");
        var other = recipe.Ingredients.Select(i => i with { CanonicalName = "salz", RawText = "Salz" }).ToList();

        var sheet = await RenderAsync(recipe, inSheet: true, shown: [other]);

        Assert.Contains(recipe.Flags[0].DisplayName, sheet, StringComparison.Ordinal);
        Assert.Contains("popovertarget=\"why-1\"", sheet, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sheet_NamesNothing_ForAnIngredientListedTwiceWithTwoFlags()
    {
        var recipe = AppRecipeContentTests.Demo("demo-3");
        var marked = recipe.Flags[0];
        var line = recipe.Ingredients.First(i => IngredientMarks.Normalize(i.CanonicalName) == IngredientMarks.Normalize(marked.CanonicalName ?? marked.DisplayName));
        recipe = recipe with
        {
            Ingredients = [.. recipe.Ingredients, line],
            Flags = [marked, marked with { Role = marked.Role == "side" ? "supporting" : "side" }],
        };

        var sheet = await RenderAsync(recipe, inSheet: true);

        Assert.Equal("", sheet.Trim());
    }

    [Fact]
    public async Task APersonOnlyUncheckedLinesHoldBack_GetsThoseNamed()
    {
        var recipe = AppRecipeContentTests.Demo("demo-3") with { Verdict = Verdict.Red };
        var sumac = recipe.Flags[0] with { CanonicalName = "sumach", DisplayName = "Sumach", Gap = "unknown" };
        var own = recipe with { Verdict = Verdict.Yellow, Uncertain = true, Flags = [], GapFlags = [sumac] };

        var card = await RenderAsync(recipe, inSheet: false, people:
            [VerdictLines.Person.For("Sam", recipe), VerdictLines.Person.For("Robin", own)]);

        Assert.Contains("<strong>Robin:</strong> Nicht vollständig geprüft: Sumach.", card, StringComparison.Ordinal);
        Assert.DoesNotContain("Anpassungen bei .", card, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APersonWithoutAnyNamedReason_GetsTheWholeSentence()
    {
        var recipe = AppRecipeContentTests.Demo("demo-3") with { Verdict = Verdict.Red };
        var own = recipe with { Verdict = Verdict.Yellow, Uncertain = false, Flags = [recipe.Flags[0] with { DisplayName = " " }] };

        var card = await RenderAsync(recipe, inSheet: false, people:
            [VerdictLines.Person.For("Sam", recipe), VerdictLines.Person.For("Robin", own)]);

        Assert.Contains("<strong>Robin:</strong> Passt mit kleinen Anpassungen.", card, StringComparison.Ordinal);
    }

    private static async Task<string> RenderAsync(RecipeDetail recipe, bool inSheet, IReadOnlyList<IReadOnlyList<RecipeIngredientDto>>? shown = null, IReadOnlyList<VerdictLines.Person>? people = null)
    {
        await using var services = new ServiceCollection().AddSingleton(Texts.For(UiLanguage.German)).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);
        return await renderer.Dispatcher.InvokeAsync(async () =>
            WebUtility.HtmlDecode((await renderer.RenderComponentAsync<VerdictSummary>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(VerdictSummary.Recipe)] = recipe,
                [nameof(VerdictSummary.Flags)] = recipe.Flags,
                [nameof(VerdictSummary.Brief)] = true,
                [nameof(VerdictSummary.InSheet)] = inSheet,
                [nameof(VerdictSummary.Shown)] = shown ?? [],
                [nameof(VerdictSummary.People)] = people ?? [],
            }))).ToHtmlString()));
    }
}
