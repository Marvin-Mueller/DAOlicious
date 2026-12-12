using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>"Vertrage ich" right in the "Why?" row of a line no list knows (docs/features/unknown-lines.md).</summary>
public sealed class RecipeGapToleratedTests : IDisposable
{
    private readonly RecipeListEndpointTests _host = new();

    public RecipeGapToleratedTests()
    {
        _host.Setup(new RecipeDetail(
            "reis", "Reis mit Sumach", "manual", Verdict.Green, false,
            [new("200 g Reis", "reis", 200, "g", "Base"), new("1 TL Sumach", "sumach", 1, "TL", "Seasoning"), new("1 Prise Zauberpulver", "", null, null, "Seasoning")],
            [
                new FlaggedIngredientDto("Sumach", "Seasoning", "WellTolerated", [], false, "None", null, CanonicalName: "sumach", Gap: "unknown"),
                new FlaggedIngredientDto("1 Prise Zauberpulver", "Seasoning", "WellTolerated", [], false, "None", null, Gap: "unknown"),
            ],
            []));
    }

    private ProfileStore People => _host.Services.GetRequiredService<ProfileStore>();

    /// <inheritdoc/>
    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task RecipePage_OffersAChip_OnlyForLinesWithAName()
    {
        var page = await _host.Client.GetStringAsync(new Uri("/recipe/reis", UriKind.Relative));

        Assert.Contains($"action=\"{RecipeGapEndpoints.TolerantPath}\"", page, StringComparison.Ordinal);
        Assert.Contains("name=\"word\" value=\"sumach\"", page, StringComparison.Ordinal);
        // A raw line without a canonical name cannot be matched later, so it gets no chip.
        Assert.DoesNotContain("Zauberpulver\" ", page, StringComparison.Ordinal);
        Assert.Contains("Ungeprüft", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Post_NotesTheLine_AndThePageConfirms()
    {
        var token = await _host.TokenAsync("/recipe/reis");

        var resp = await _host.PostAsync(RecipeGapEndpoints.TolerantPath, token,
            ("recipeId", "reis"), ("personId", ProfileStore.DefaultId), ("word", "sumach"));

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        var location = resp.Headers.Location?.OriginalString;
        Assert.Equal($"/recipe/reis?tolerates={ProfileStore.DefaultId}&ingredient=Sumach#{RecipeSections.Verdict}", location);
        Assert.Equal(["sumach"], People.Find(ProfileStore.DefaultId)?.Settings.Tolerated);

        var page = await _host.Client.GetStringAsync(new Uri(location!.Split('#')[0], UriKind.Relative));
        Assert.Contains("why-gaps__noted", page, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"word\" value=\"sumach\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Post_ForALineThatIsNoGap_ChangesNothing()
    {
        var token = await _host.TokenAsync("/recipe/reis");

        _ = await _host.PostAsync(RecipeGapEndpoints.TolerantPath, token,
            ("recipeId", "reis"), ("personId", ProfileStore.DefaultId), ("word", "reis"));

        Assert.Null(People.Find(ProfileStore.DefaultId)?.Settings.Tolerated);
    }
}
