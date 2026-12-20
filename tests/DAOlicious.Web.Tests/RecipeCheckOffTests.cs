using System.Text.RegularExpressions;

namespace DAOlicious.Web.Tests;

/// <summary>Ticking off ingredients and steps while cooking: plain checkboxes, nothing stored.</summary>
public sealed partial class RecipeCheckOffTests : IDisposable
{
    private readonly RecipeListEndpointTests _host = new();

    /// <inheritdoc/>
    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task EveryIngredientAndStep_IsATickOffLine_WithoutAnExplainingHint()
    {
        var page = await _host.Client.GetStringAsync(new Uri("/recipe/pasta", UriKind.Relative));

        // One ingredient plus two steps, each wrapped in its own label with a checkbox.
        Assert.Equal(3, CheckLine().Count(page));
        Assert.Contains("Zucchini in Scheiben schneiden.", page, StringComparison.Ordinal);
        // The lines say it themselves (no text that explains a control).
        Assert.Empty(HintPattern().Matches(page));
    }

    [Fact]
    public async Task TheTicks_AreNotAFormField()
    {
        var page = await _host.Client.GetStringAsync(new Uri("/recipe/pasta", UriKind.Relative));

        // Browser-only state: no name (never posted) and no restore by the browser.
        foreach (Match box in CheckBox().Matches(page))
        {
            Assert.DoesNotContain("name=", box.Value, StringComparison.Ordinal);
            Assert.Contains("autocomplete=\"off\"", box.Value, StringComparison.Ordinal);
        }
    }

    [GeneratedRegex("<label class=\"check[ \"][^>]*>\\s*<input type=\"checkbox\" class=\"check__box")]
    private static partial Regex CheckLine();

    [GeneratedRegex("<input type=\"checkbox\" class=\"check__box[^>]*>")]
    private static partial Regex CheckBox();

    [GeneratedRegex("class=\"hint check-hint\"")]
    private static partial Regex HintPattern();
}
