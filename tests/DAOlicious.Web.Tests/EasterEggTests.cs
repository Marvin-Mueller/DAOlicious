using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>The server side of the easter eggs (docs/design/README.md, "Character"): hat, midnight snack, dice, enzyme.</summary>
public sealed class EasterEggTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 6);
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-eggs-" + Guid.NewGuid().ToString("N"));
    private readonly ManualTimeProvider _time = new();
    private readonly DiaryStore _diary;
    private readonly ProfileTestFactory _base;
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public EasterEggTests()
    {
        _diary = new DiaryStore(Path.Combine(_dir, DiaryStore.FileName));
        _base = new ProfileTestFactory(new FakeRecipeQuery(), new ProfileStore(Path.Combine(_dir, "profiles.json")));
        _factory = _base.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            _ = services.AddSingleton(_diary);
            _ = services.AddSingleton<TimeProvider>(_time);
        }));
        _client = _factory.CreateClient();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _base.Dispose();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private static DateOnly Utc(DateTimeOffset at) => DateOnly.FromDateTime(at.UtcDateTime);

    private static DiaryEntry Meal(string? recipe, int daysAgo, DiaryKind kind = DiaryKind.Meal) =>
        new("e", ProfileStore.DefaultId, new DateTimeOffset(Today.AddDays(-daysAgo).ToDateTime(new TimeOnly(11, 0)), TimeSpan.Zero), kind, recipe, recipe ?? "Znüni");

    private async Task<string> Get(string path) =>
        WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(path, UriKind.Relative)));

    [Fact]
    public void Count_TakesEachDishOncePerDay_AndOnlyRecipes()
    {
        DiaryEntry[] entries =
        [
            Meal("curry", 0), Meal("curry", 0), // seconds
            Meal("curry", 1),
            Meal("rösti", 1),
            Meal(null, 2),
            Meal("curry", 3, DiaryKind.Complaint),
        ];

        Assert.Equal(3, CookedDishes.Count(entries, Utc));
    }

    [Fact]
    public async Task Hat_ShowsFromTheHundredthDish()
    {
        for (var i = 1; i < CookedDishes.ForHat; i++)
        {
            Assert.True(_diary.Add(Meal("curry", i), _time.GetUtcNow()));
        }

        Assert.DoesNotContain("chef-hat", await Get("/"), StringComparison.Ordinal);

        Assert.True(_diary.Add(Meal("curry", 0), _time.GetUtcNow()));

        Assert.Contains("class=\"chef-hat\"", await Get("/"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Pill_SaysMidnightSnack_UntilTheChoiceResetsAtFour()
    {
        Assert.Contains("Für <strong>", await Get("/"), StringComparison.Ordinal);

        _time.Advance(TimeSpan.FromHours(11.5)); // 00:30 in Zurich
        Assert.Contains("Mitternachtssnack für <strong>", await Get("/"), StringComparison.Ordinal);

        _time.Advance(TimeSpan.FromHours(3.5)); // 04:00
        Assert.DoesNotContain("Mitternachtssnack", await Get("/"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Enzyme_IsInHelpAndInTheArticleAboutDao_Only()
    {
        Assert.Contains("id=\"dao-enzyme\"", await Get("/help"), StringComparison.Ordinal);
        Assert.Contains("popovertarget=\"dao-enzyme\"", await Get("/knowledge/dao"), StringComparison.Ordinal);
        Assert.DoesNotContain("id=\"dao-enzyme\"", await Get("/knowledge/lactose"), StringComparison.Ordinal);
    }

    [Fact]
    public void Dice_RollsOnlyGreenDinners_AndNotAlwaysTheSame()
    {
        RecipeListItem[] recipes =
        [
            .. Enumerable.Range(0, 8).Select(i => new RecipeListItem($"r{i}", $"r{i}", "manual", Verdict.Green, false, [], Tags: ["hauptgericht"])),
            new("yellow", "yellow", "manual", Verdict.Yellow, false, [], Tags: ["hauptgericht"]),
        ];

        var first = Enumerable.Range(0, 40)
            .Select(roll => WeekFill.Suggest(recipes, new Dictionary<string, RecipeExtras>(), [], MealPlan.WeekStart(Today), Today, mode: WeekFillMode.Dice($"{roll}"))[0].Recipe.Id)
            .ToHashSet();

        Assert.True(first.Count > 3);
        Assert.DoesNotContain("yellow", first);
    }
}
