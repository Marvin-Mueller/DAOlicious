using System.Net;
using DAOlicious.Data;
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

    private static async Task<string> RenderAsync(RecipeDetail recipe, bool inSheet)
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
            }))).ToHtmlString()));
    }
}
