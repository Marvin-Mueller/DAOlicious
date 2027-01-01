using System.Globalization;
using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Journey;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>The culinary journey (docs/features/journey.md): the week's dish, what counts as cooked, taking a recipe.</summary>
public sealed partial class JourneyTests : IDisposable
{
    private static readonly string[] Countries = [.. WorldMap.Shared.Countries.Select(c => c.Code)];
    private static readonly Dictionary<string, DateOnly> Nothing = [];
    private static readonly DateOnly Monday = new(2026, 12, 21);

    private readonly TestDataDir _dir = new("dao-journey-");
    private readonly Factory _factory;

    public JourneyTests()
    {
        _ = Directory.CreateDirectory(_dir);
        using (var conn = new SqliteConnection($"Data Source={Path.Combine(_dir, "recipes.db")};Pooling=False"))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE recipes (id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL,
                    verdict INTEGER NOT NULL, has_unfixable_core INTEGER NOT NULL, ingredients_json TEXT NOT NULL,
                    flags_json TEXT NOT NULL, instructions_json TEXT NOT NULL DEFAULT '[]',
                    prep_time_minutes INTEGER, cook_time_minutes INTEGER, rest_time_minutes INTEGER,
                    total_time_minutes INTEGER, image_path TEXT, origin TEXT, ingested_at TEXT NOT NULL);
                INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, origin, ingested_at)
                    VALUES ('gratin', 'Gratin', 'manual', 0, 0, '[]', '[]', NULL, '2026-12-08'),
                           ('journey-it', 'Gnocchi', 'manual', 0, 0, '[]', '[]', 'journey', '2026-12-08');
                CREATE TABLE recipe_households (recipe_id TEXT NOT NULL, household_id TEXT NOT NULL, added_at TEXT NOT NULL,
                    PRIMARY KEY (recipe_id, household_id));
                INSERT INTO recipe_households VALUES ('gratin', 'home', 'x'), ('journey-it', 'journey', 'x');
                """;
            _ = cmd.ExecuteNonQuery();
        }

        _factory = new Factory(_dir);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _factory.Dispose();
        SqliteConnection.ClearAllPools();
        _dir.Dispose();
    }

    [Fact]
    public void Map_ListsEveryCountryUnderAKnownRegion() =>
        Assert.All(WorldMap.Shared.Countries, c => Assert.Contains(c.Region, WorldMap.Regions));

    [Fact]
    public void Pick_StaysForTheWeek_AndARoundVisitsEveryCountryOnce()
    {
        _ = Assert.Single(Enumerable.Range(0, 7).Select(d => JourneyWeek.Pick(Countries, Nothing, _ => true, Monday.AddDays(d))).Distinct());

        var start = Monday.AddDays(-7 * (Monday.DayNumber / 7 % Countries.Length));
        var round = Enumerable.Range(0, Countries.Length).Select(w => JourneyWeek.Pick(Countries, Nothing, _ => true, start.AddDays(7 * w)));
        Assert.Equal(Countries.Length, round.Distinct().Count());
    }

    [Fact]
    public void Pick_StepsAsideForCookedAndUnsuitable_ButKeepsADishCookedThisWeek()
    {
        var planned = JourneyWeek.Pick(Countries, Nothing, _ => true, Monday)!;

        Assert.Equal(planned, JourneyWeek.Pick(Countries, new Dictionary<string, DateOnly> { [planned] = Monday }, _ => true, Monday.AddDays(3)));
        var cooked = JourneyWeek.Pick(Countries, new Dictionary<string, DateOnly> { [planned] = Monday.AddDays(-1) }, _ => true, Monday);
        Assert.NotNull(cooked);
        Assert.NotEqual(planned, cooked);
        Assert.NotEqual(planned, JourneyWeek.Pick(Countries, Nothing, c => c != planned, Monday));
        Assert.Null(JourneyWeek.Pick(Countries, Nothing, _ => false, Monday));
        Assert.Null(JourneyWeek.Pick([], Nothing, _ => true, Monday));
    }

    [Fact]
    public void FirstCooked_IsTheEarliestAnswerStarsOrMeal()
    {
        static DateOnly Local(DateTimeOffset at)
        {
            return DateOnly.FromDateTime(at.Date);
        }

        DiaryEntry[] meals =
        [
            new("a", "p", new DateTimeOffset(2026, 12, 3, 19, 0, 0, TimeSpan.Zero), DiaryKind.Meal, "journey-it", "Gnocchi"),
            new("b", "p", new DateTimeOffset(2026, 12, 1, 19, 0, 0, TimeSpan.Zero), DiaryKind.Meal, "gratin", "Gratin"),
        ];
        var extras = new RecipeExtras("journey-it",
            Tried: [new TriedEntry("p", Tolerated: false, new DateOnly(2026, 12, 5))],
            Ratings: [new RatingEntry("p", 4, new DateOnly(2026, 12, 4))]);

        Assert.Equal(new DateOnly(2026, 12, 3), JourneyView.FirstCooked("journey-it", extras, meals, Local));
        Assert.Equal(new DateOnly(2026, 12, 4), JourneyView.FirstCooked("journey-it", extras, [], Local));
        Assert.Null(JourneyView.FirstCooked("journey-it", new RecipeExtras("journey-it", Favorite: true), [], Local));
    }

    [Fact]
    public async Task ARecipe_OpensUntaken_JoinsWithTheFirstAnswer_AndFillsTheMap()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        Assert.DoesNotContain("journey-it", await Get(client, "/recipes"), StringComparison.Ordinal);
        Assert.Contains("nicht probegekocht", await Get(client, "/recipe/journey-it"), StringComparison.Ordinal);
        Assert.False(Taken());
        Assert.DoesNotContain("journey-map__stop--cooked", await Get(client, "/journey"), StringComparison.Ordinal);
        Assert.Contains("Italien · Gnocchi", WebUtility.HtmlDecode(await Get(client, "/recipes")), StringComparison.Ordinal);

        var person = _factory.Services.GetRequiredService<ProfileStore>().GetAll()[0].Id;
        using var resp = await client.PostFormAsync(
            "/recipe/journey-it", "/recipes/stars", [new("recipeId", "journey-it"), new("personId", person), new("stars", "5")]);

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.True(Taken());
        Assert.Contains("journey-map__stop--cooked", await Get(client, "/journey"), StringComparison.Ordinal);
        Assert.Contains("journey-it", await Get(client, "/recipes"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFormWithoutToken_TakesNothing()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var form = new FormUrlEncodedContent([new("recipeId", "journey-it"), new("favorite", "true")]);

        using var resp = await client.PostAsync(new Uri("/recipes/favorite", UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        Assert.False(Taken());
    }

    [Fact]
    public async Task AnAnswerInTheNightToMonday_CountsForTheNewWeek()
    {
        await using var night = AtNight();
        using var client = night.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var person = night.Services.GetRequiredService<ProfileStore>().GetAll()[0].Id;

        foreach (var (path, field, value) in new[] { ("/recipes/stars", "stars", "5"), ("/recipes/tolerated", "tolerated", "true") })
        {
            using var resp = await client.PostFormAsync(
                "/recipe/journey-it", path, [new("recipeId", "journey-it"), new("personId", person), new(field, value)]);
            Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        }

        var extras = night.Services.GetRequiredService<RecipeExtrasStore>().GetAll()["journey-it"];
        Assert.Equal(Monday, Assert.Single(extras.Ratings!).On);
        Assert.Equal(Monday, Assert.Single(extras.Tried!).On);
    }

    [Fact]
    public async Task DidTheSubstituteWork_InTheNight_CarriesTheSameDayAsTheOtherAnswers()
    {
        GiveTheGratinASubstitute();
        await using var night = AtNight();
        using var client = night.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var resp = await client.PostFormAsync("/recipe/gratin", "/recipes/substitute-worked",
            [new("recipeId", "gratin"), new("original", "sahne"), new("substitute", "Haferrahm"), new("worked", "true")]);

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal(Monday, Assert.Single(night.Services.GetRequiredService<SubstituteExperienceStore>().ForRecipe("gratin")).On);
    }

    [Fact]
    public async Task TheWeeksDish_IsNoIdeaOnceItIsPlanned()
    {
        // The day the idea starts with the journey (TodayIdea takes its sources in turn).
        await using var noon = At(new DateTimeOffset(2026, 12, 23, 11, 0, 0, TimeSpan.Zero));
        using var client = noon.CreateClient();
        var before = Idea(await Get(client, "/"));
        Assert.Contains("href=\"/recipe/journey-it\"", before, StringComparison.Ordinal);
        // The journey is named, but no second target sits right above the dish.
        Assert.Contains("<p class=\"hint\">Weltreise · Italien</p>", before, StringComparison.Ordinal);

        _ = new MealPlanStore(new HouseholdFolder(_dir)).Add(Monday.AddDays(2), MealSlot.Dinner, "journey-it", "Gnocchi", "alle", Monday);

        var idea = Idea(await Get(client, "/"));
        Assert.DoesNotContain("journey-it", idea, StringComparison.Ordinal);
        Assert.Contains("href=\"/recipe/gratin\"", idea, StringComparison.Ordinal);

        static string Idea(string page)
        {
            return page[page.IndexOf("today-idea-title", StringComparison.Ordinal)..];
        }
    }

    [Fact]
    public async Task PlanningASavedMenu_TakesItsDishes()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var menu = new SavedMenuStore(new HouseholdFolder(_dir)).Save(
            "Reise", [new PlannedMeal("m", today, MealSlot.Dinner, "journey-it", "Gnocchi", "alle")], []);
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var resp = await client.PostFormAsync(
            "/week/menu", SavedMenuEndpoints.PlanPath, [new("id", menu!.Id), new("day", today.AddDays(3).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))]);

        Assert.EndsWith("planned=1", resp.Headers.Location!.ToString(), StringComparison.Ordinal);
        Assert.True(Taken());
    }

    private void GiveTheGratinASubstitute()
    {
        using var conn = new SqliteConnection($"Data Source={Path.Combine(_dir, "recipes.db")};Pooling=False");
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE recipes SET flags_json = '[{"display_name":"Sahne","canonical_name":"sahne","role":"supporting","histamine_class":"WellTolerated","lactose":"High",
                "suggested_substitution":{"to_display":"Haferrahm","context":"Any","quality":"Acceptable","note":""}}]' WHERE id = 'gratin'
            """;
        _ = cmd.ExecuteNonQuery();
    }

    /// <summary>Monday 00:30 in Zurich, still Sunday in UTC.</summary>
    private WebApplicationFactory<Program> AtNight() => At(new(2026, 12, 20, 23, 30, 0, TimeSpan.Zero));

    private WebApplicationFactory<Program> At(DateTimeOffset now) => _factory.WithWebHostBuilder(b => b
        .UseSetting("Daolicious:TimeZone", "Europe/Zurich")
        .ConfigureServices(s => s.AddSingleton<TimeProvider>(new Clock(now))));

    private bool Taken() =>
        _factory.Services.GetRequiredService<SharedRecipes>().For(HouseholdRegistry.HomeId).Query.GetById("journey-it") is not null;

    private static Task<string> Get(HttpClient client, string path) => client.GetStringAsync(new Uri(path, UriKind.Relative));

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class Factory(string dir) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder
                .UseSetting("Daolicious:DbPath", Path.Combine(dir, "recipes.db"))
                .UseSetting("Daolicious:ProfilesPath", Path.Combine(dir, "profiles.json"));
    }
}
