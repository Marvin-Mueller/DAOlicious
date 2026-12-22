using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>Learning from "not tolerated": suspects on the recipe page, noted in the profile.</summary>
public sealed class TriedSuspectsTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 12, 7);
    private readonly RecipeListEndpointTests _host = new();

    public TriedSuspectsTests()
    {
        _host.Setup(new RecipeDetail(
            "suppe", "Spinatsuppe", "manual", Verdict.Yellow, false,
            [new("200 g Spinat", "spinat", 200, "g", "Supporting"), new("100 ml Rahm", "rahm", 100, "ml", "Supporting")],
            [
                new FlaggedIngredientDto("Spinat", "Supporting", "Uncertain", [], false, "None", null, CanonicalName: "spinat"),
                new FlaggedIngredientDto("Rahm", "Supporting", "WellTolerated", [], false, "High", null, CanonicalName: "rahm"),
            ],
            []));
    }

    private ProfileStore People => _host.Services.GetRequiredService<ProfileStore>();

    /// <inheritdoc/>
    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task RecipePage_OffersSuspects_OnlyAfterNotTolerated()
    {
        var before = await _host.Client.GetStringAsync(new Uri("/recipe/suppe", UriKind.Relative));
        Assert.DoesNotContain("tried__learn", before, StringComparison.Ordinal);

        _ = _host.Extras.SetTried("suppe", ProfileStore.DefaultId, tolerated: false, null, Day);
        var page = await _host.Client.GetStringAsync(new Uri("/recipe/suppe", UriKind.Relative));

        Assert.Contains("action=\"/recipes/tolerated/remember\"", page, StringComparison.Ordinal);
        Assert.Contains("name=\"word\" value=\"spinat\"", page, StringComparison.Ordinal);
        Assert.Contains("name=\"word\" value=\"rahm\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Post_NotesTheTickedWords_AndThePageConfirms()
    {
        _ = _host.Extras.SetTried("suppe", ProfileStore.DefaultId, tolerated: false, null, Day);
        var token = await _host.TokenAsync("/recipe/suppe");

        var resp = await _host.PostAsync("/recipes/tolerated/remember", token,
            ("recipeId", "suppe"), ("personId", ProfileStore.DefaultId), ("word", "rahm"), ("word", "fremdes-wort"));

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal($"/recipe/suppe?noted={ProfileStore.DefaultId}#vertragen", resp.Headers.Location?.OriginalString);
        var person = People.Find(ProfileStore.DefaultId);
        Assert.NotNull(person);
        Assert.Equal(["rahm"], person.Settings.NotTolerated);

        var page = await _host.Client.GetStringAsync(new Uri($"/recipe/suppe?noted={ProfileStore.DefaultId}", UriKind.Relative));
        Assert.Contains("tried__noted", page, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"word\" value=\"rahm\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Post_WithoutAKnownWord_ChangesNothing()
    {
        var token = await _host.TokenAsync("/recipe/suppe");

        _ = await _host.PostAsync("/recipes/tolerated/remember", token,
            ("recipeId", "suppe"), ("personId", ProfileStore.DefaultId), ("word", "knoblauch"));

        Assert.Null(People.Find(ProfileStore.DefaultId)?.Settings.NotTolerated);
    }
}
