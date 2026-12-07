using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace DAOlicious.Web.Tests;

/// <summary>The diary keeps working while the recipe DB cannot be read.</summary>
public sealed partial class DiaryEndpointTests
{
    [Fact]
    public async Task RecipeDbUnreadable_KeepsTheDiary_AndShowsACalmNotice()
    {
        var now = DateTimeOffset.UtcNow;
        _ = Diary.Add(new DiaryEntry("", ProfileStore.DefaultId, now.AddHours(-1), DiaryKind.Meal, "shak", "Shakshuka", [new DiaryFood("Tomate")]), now);
        _query.Failure = new InvalidOperationException("database is locked");

        using var resp = await _client.GetAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));
        var page = WebUtility.HtmlDecode(await resp.Content.ReadAsStringAsync());
        var report = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/tagebuch/bericht?person={ProfileStore.DefaultId}", UriKind.Relative)));

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Contains("Rezepte gerade nicht erreichbar", page, StringComparison.Ordinal);
        Assert.Contains("Shakshuka", page, StringComparison.Ordinal);
        Assert.Contains("popovertarget=\"diary-meal\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("database is locked", page, StringComparison.Ordinal);
        Assert.Contains("Rezepte gerade nicht erreichbar", report, StringComparison.Ordinal);
        Assert.Contains("Shakshuka", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RecipeDbUnreadable_AMealIsStillLogged_AsFreeText()
    {
        _query.Failure = new InvalidOperationException("database is locked");

        var resp = await PostAsync("/tagebuch/mahlzeit", ("personId", ProfileStore.DefaultId), ("what", "Shakshuka"));

        Assert.EndsWith("eingetragen=mahlzeit", resp.Headers.Location?.OriginalString, StringComparison.Ordinal);
        var meal = Assert.Single(Diary.For(ProfileStore.DefaultId));
        Assert.Equal(("Shakshuka", null), (meal.Title, meal.RecipeId));
    }

    [Fact]
    public async Task Page_WithReadableRecipes_ShowsNoNotice()
    {
        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative)));

        Assert.DoesNotContain("Rezepte gerade nicht erreichbar", page, StringComparison.Ordinal);
    }
}

/// <summary>The fail-safe read path in front of the recipe DB.</summary>
public sealed class FailSafeRecipeQueryTests
{
    [Fact]
    public void Failure_AnswersAsUnknown_AndSaysSo()
    {
        var safe = new FailSafeRecipeQuery(new Broken(), NullLogger.Instance);

        Assert.Null(safe.GetById("shak"));
        Assert.Empty(safe.Query(new RecipeFilter()));
        Assert.Empty(safe.IngredientNames());
        Assert.True(safe.Failed);
    }

    [Fact]
    public void ReadableDb_PassesThrough()
    {
        var inner = new FakeRecipeQuery();
        inner.Setup("pasta", new RecipeDetail("pasta", "Pasta", "manual", Verdict.Green, false, [], [], []));
        var safe = new FailSafeRecipeQuery(inner, NullLogger.Instance);

        Assert.Equal("Pasta", safe.GetById("pasta")?.Title);
        Assert.False(safe.Failed);
    }

    private sealed class Broken : IRecipeQuery
    {
        public RecipeDetail? GetById(string id, ContentLanguage? language = null) => throw new InvalidOperationException("broken");

        public IReadOnlyList<RecipeListItem> Query(RecipeFilter filter) => throw new InvalidOperationException("broken");

        public IReadOnlyList<string> IngredientNames(int max = 800) => throw new InvalidOperationException("broken");
    }
}
