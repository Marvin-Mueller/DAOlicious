using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Web.Tests;

/// <summary>
/// "Re-rate" on the recipe page: a recipe from a web page can always be fetched again, also
/// when its rating is current in format but its automatic update failed.
/// </summary>
public sealed class RecipeRefreshTests : IDisposable
{
    private readonly RecipeListEndpointTests _host = new();

    public RecipeRefreshTests()
    {
        _host.Setup(new RecipeDetail(
            "web", "Risotto", "https://example.org/risotto", Verdict.Green, false,
            [new("200 g Reis", "reis", 200, "g", "Defining")], [], ["Kochen."]));
    }

    /// <inheritdoc/>
    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task WebRecipe_WithCurrentRating_HasTheQuietReRate_AndItsForm()
    {
        var page = await _host.Client.GetStringAsync(new Uri("/recipe/web", UriKind.Relative));

        // The named form renders on its own, so a POST binds even if the notice changed meanwhile.
        Assert.Contains("id=\"refresh-form\"", page, StringComparison.Ordinal);
        Assert.Contains("form=\"refresh-form\" class=\"btn btn--quiet\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ManualRecipe_HasNoReRate()
    {
        var page = await _host.Client.GetStringAsync(new Uri("/recipe/pasta", UriKind.Relative));

        Assert.DoesNotContain("refresh-form", page, StringComparison.Ordinal);
    }
}
