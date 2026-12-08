using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Ratings follow rule updates on their own (ADR 0019), so a recipe page offers no
/// "Re-rate", not even for a recipe from a web page.
/// </summary>
public sealed class RecipeNoReRateTests : IDisposable
{
    private readonly RecipeListEndpointTests _host = new();

    public RecipeNoReRateTests()
    {
        _host.Setup(new RecipeDetail(
            "web", "Risotto", "https://example.org/risotto", Verdict.Green, false,
            [new("200 g Reis", "reis", 200, "g", "Defining")], [], ["Kochen."]));
    }

    /// <inheritdoc/>
    public void Dispose() => _host.Dispose();

    [Theory]
    [InlineData("/recipe/web")]
    [InlineData("/recipe/pasta")]
    public async Task RecipePage_HasNoReRate(string path)
    {
        var page = await _host.Client.GetStringAsync(new Uri(path, UriKind.Relative));

        Assert.DoesNotContain("refresh-form", page, StringComparison.Ordinal);
    }
}
