using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Web.Tests;

/// <summary>
/// "Re-rate" for a single recipe stays reachable after "Re-rate all" was removed
/// (ADR 0019 addendum): a recipe from the web keeps a way to update its rating even when
/// its flags are current, e.g. after the automatic re-rating failed for it.
/// </summary>
public sealed class RecipeRerateTests : IDisposable
{
    private readonly RecipeListEndpointTests _host = new();

    /// <inheritdoc/>
    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task WebRecipe_WithCurrentFlags_OffersReRate()
    {
        _host.AddRecipe(new RecipeDetail(
            "web", "Risotto", "https://www.chefkoch.de/rezepte/1/risotto.html", Verdict.Green, false,
            [new("1 Zwiebel", "zwiebel", 1, null, "Supporting")], [], []));

        var page = await _host.Client.GetStringAsync(new Uri("/recipe/web", UriKind.Relative));

        Assert.Contains("refresh-form-web", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ManualRecipe_HasNoReRate()
    {
        var page = await _host.Client.GetStringAsync(new Uri("/recipe/pasta", UriKind.Relative));

        Assert.DoesNotContain("refresh-form-", page, StringComparison.Ordinal);
    }
}
