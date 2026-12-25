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

/// <summary>The verdict card's words: a brief yellow card has only its label.</summary>
public sealed class VerdictSummaryTests
{
    [Fact]
    public async Task BriefYellow_ShowsOnlyTheLabel()
    {
        var card = await RenderAsync(AppRecipeContentTests.Demo("demo-3"));

        Assert.Contains("verdict-panel__label", card, StringComparison.Ordinal);
        Assert.DoesNotContain("Quark", card, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OpenersInTheSentence_KeepTheirPunctuation()
    {
        var recipe = AppRecipeContentTests.Demo("demo-3") with { Verdict = Verdict.Red };
        recipe = recipe with { Flags = [recipe.Flags[0] with { CanonicalName = "topfen", DisplayName = "Topfen", Role = "Defining", SuggestedSubstitution = null, Alternatives = [] }] };

        var card = await RenderAsync(recipe);

        // The full stop is inside the unbreakable name, so it never starts a line of its own.
        Assert.Matches("<span class=\"opener-list__name\"><button[^>]*popovertarget=\"why-1\".*</button>\\.</span>", card);
    }

    [Fact]
    public async Task APersonOnlyUncheckedLinesHoldBack_GetsThoseNamed()
    {
        var recipe = AppRecipeContentTests.Demo("demo-3") with { Verdict = Verdict.Red };
        var sumac = recipe.Flags[0] with { CanonicalName = "sumach", DisplayName = "Sumach", Gap = "unknown" };
        var own = recipe with { Verdict = Verdict.Yellow, Uncertain = true, Flags = [], GapFlags = [sumac] };

        var card = await RenderAsync(recipe, people:
            [VerdictLines.Person.For("Sam", recipe), VerdictLines.Person.For("Robin", own)]);

        Assert.Contains("<strong>Robin:</strong> Nicht vollständig geprüft: Sumach.", card, StringComparison.Ordinal);
        Assert.DoesNotContain("Anpassungen bei .", card, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APersonWithoutAnyNamedReason_GetsTheWholeSentence()
    {
        var recipe = AppRecipeContentTests.Demo("demo-3") with { Verdict = Verdict.Red };
        var own = recipe with { Verdict = Verdict.Yellow, Uncertain = false, Flags = [recipe.Flags[0] with { DisplayName = " " }] };

        var card = await RenderAsync(recipe, people:
            [VerdictLines.Person.For("Sam", recipe), VerdictLines.Person.For("Robin", own)]);

        Assert.Contains("<strong>Robin:</strong> Passt mit kleinen Anpassungen.", card, StringComparison.Ordinal);
    }

    private static async Task<string> RenderAsync(RecipeDetail recipe, IReadOnlyList<VerdictLines.Person>? people = null)
    {
        await using var services = new ServiceCollection().AddSingleton(Texts.For(UiLanguage.German)).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);
        return await renderer.Dispatcher.InvokeAsync(async () =>
            WebUtility.HtmlDecode((await renderer.RenderComponentAsync<VerdictSummary>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(VerdictSummary.Recipe)] = recipe,
                [nameof(VerdictSummary.Flags)] = recipe.Flags,
                [nameof(VerdictSummary.Brief)] = true,
                [nameof(VerdictSummary.People)] = people ?? [],
            }))).ToHtmlString()));
    }
}
