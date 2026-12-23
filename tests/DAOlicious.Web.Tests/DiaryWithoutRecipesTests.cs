using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Planning;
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
        var report = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/diary/report?person={ProfileStore.DefaultId}", UriKind.Relative)));

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Contains("Rezepte gerade nicht erreichbar", page, StringComparison.Ordinal);
        Assert.Contains("Shakshuka", page, StringComparison.Ordinal);
        Assert.Contains("popovertarget=\"diary-meal\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("database is locked", page, StringComparison.Ordinal);
        Assert.Contains("Rezepte gerade nicht erreichbar", report, StringComparison.Ordinal);
        Assert.Contains("Die Hinweise fehlen gerade", report, StringComparison.Ordinal);
        Assert.Contains("print-only", report, StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"diary-hints\"", report, StringComparison.Ordinal);
        Assert.Contains("Shakshuka", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RecipeDbUnreadable_TheHistamineTestSheet_LosesOnlyItsSuggestions()
    {
        await HistamineTestingAsync();
        _query.Failure = new InvalidOperationException("database is locked");

        var page = await PageAsync();

        Assert.Contains("id=\"diary-test-food\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("diary-test-foods", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RecipeDbUnreadable_AMealIsStillLogged_AsFreeText()
    {
        _query.Failure = new InvalidOperationException("database is locked");

        var resp = await PostAsync("/diary/meal", ("personId", ProfileStore.DefaultId), ("what", "Shakshuka"));

        Assert.EndsWith("added=mahlzeit-text", resp.Headers.Location?.OriginalString, StringComparison.Ordinal);
        var meal = Assert.Single(Diary.For(ProfileStore.DefaultId));
        Assert.Equal(("Shakshuka", null), (meal.Title, meal.RecipeId));
        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(resp.Headers.Location!.OriginalString, UriKind.Relative)));
        Assert.Contains("Mahlzeit als Text eingetragen, ohne ihre Zutaten.", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RecipeDbFailsAfterRender_APlannedChip_IsLoggedWithThePlannedTitle()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        Assert.True(_factory.Services.GetRequiredService<MealPlanStore>().Add(today, MealSlot.Dinner, "shak", "Shakshuka", "alle", today));
        _query.Failure = new InvalidOperationException("database is locked");

        var resp = await PostAsync("/diary/meal", ("personId", ProfileStore.DefaultId), ("recipeId", "shak"), ("what", ""));

        Assert.EndsWith("added=mahlzeit-text", resp.Headers.Location?.OriginalString, StringComparison.Ordinal);
        var meal = Assert.Single(Diary.For(ProfileStore.DefaultId));
        Assert.Equal(("Shakshuka", null), (meal.Title, meal.RecipeId));
    }

    [Fact]
    public async Task RecipeDbUnreadable_NotingASuspect_SaysTheRecipesAreMissing()
    {
        _query.Failure = new InvalidOperationException("database is locked");

        var resp = await PostAsync("/diary/remember", ("personId", ProfileStore.DefaultId), ("word", "Tomate"));

        Assert.EndsWith("added=rezepte-fehlen", resp.Headers.Location?.OriginalString, StringComparison.Ordinal);
        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(resp.Headers.Location!.OriginalString, UriKind.Relative)));
        Assert.Contains("Nichts gespeichert: Die Lebensmittel lassen sich gerade nicht prüfen", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Wähl ein Rezept", page, StringComparison.Ordinal);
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

    [Fact]
    public void AfterTheFirstFailure_TheDbIsNotAskedAgain()
    {
        var inner = new Broken();
        var safe = new FailSafeRecipeQuery(inner, NullLogger.Instance);

        _ = safe.IngredientNames();
        _ = safe.GetById("shak");
        _ = safe.GetById("pasta");
        _ = safe.Query(new RecipeFilter());

        Assert.Equal(1, inner.Calls);
    }

    [Fact]
    public void CancellationAndProgrammingErrors_StillThrow()
    {
        var cancelled = new FailSafeRecipeQuery(new Broken(new OperationCanceledException()), NullLogger.Instance);
        var bug = new FailSafeRecipeQuery(new Broken(new ArgumentException("bug")), NullLogger.Instance);

        _ = Assert.Throws<OperationCanceledException>(() => cancelled.GetById("shak"));
        _ = Assert.Throws<ArgumentException>(() => bug.Query(new RecipeFilter()));
        Assert.False(cancelled.Failed);
    }

    private sealed class Broken(Exception? failure = null) : IRecipeQuery
    {
        public int Calls { get; private set; }

        public RecipeDetail? GetById(string id, ContentLanguage? language = null) => Throw<RecipeDetail?>();

        public IReadOnlyList<RecipeListItem> Query(RecipeFilter filter) => Throw<IReadOnlyList<RecipeListItem>>();

        public IReadOnlyList<string> IngredientNames(int max = 800) => Throw<IReadOnlyList<string>>();

        private T Throw<T>()
        {
            Calls++;
            throw failure ?? new InvalidOperationException("database is locked");
        }
    }
}
