using System.Net;
using DAOlicious.Data;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Journey;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>What an untaken dish shows, what taking one sets off, and what a deleted or changed one does to the week.</summary>
public sealed partial class JourneyTests
{
    [Fact]
    public async Task AnUntakenDish_ShowsItsStoredWrittenVersion_AndAsksForNone()
    {
        await RunSqlAsync("""
            UPDATE recipes SET verdict = 1,
                ingredients_json = '[{"raw":"200 ml Sahne","canonical_name":"sahne","amount":200,"unit":"ml","role":"Supporting"}]',
                flags_json = '[{"display_name":"Sahne","canonical_name":"sahne","role":"Supporting","histamine_class":"WellTolerated","lactose":"High",
                    "suggested_substitution":{"to_display":"Laktosefreie Sahne","context":"Any","quality":"Good","note":"Schmeckt gleich."}}]',
                instructions_json = '["Sahne erhitzen."]'
            WHERE id = 'journey-it';
            CREATE TABLE recipe_variants (recipe_id TEXT NOT NULL, base TEXT NOT NULL, concerns TEXT NOT NULL,
                ingredients_json TEXT NOT NULL, instructions_json TEXT NOT NULL, flags_json TEXT NOT NULL,
                changes_json TEXT NOT NULL, verdict INTEGER NOT NULL, prep_time_minutes INTEGER, cook_time_minutes INTEGER,
                rest_time_minutes INTEGER, total_time_minutes INTEGER, flags_version INTEGER,
                source_hash TEXT NOT NULL, written_at TEXT NOT NULL, PRIMARY KEY (recipe_id, base, concerns));
            INSERT INTO recipe_variants (recipe_id, base, concerns, ingredients_json, instructions_json, flags_json,
                    changes_json, verdict, source_hash, written_at)
                VALUES ('journey-it', 'original', '0=Laktosefreie Sahne',
                    '[{"raw":"200 ml Laktosefreie Sahne","canonical_name":"laktosefreie sahne","amount":200,"unit":"ml","role":"Supporting","replaces":0}]',
                    '["Nur leicht erwärmen."]', '[]', '[]', 0, 'h', 'w');
            """);
        await using var host = WithoutBackgroundJobs(s => s.RemoveAll<DraftReading>().AddSingleton(new DraftReading(true)));
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await Get(client, "/recipe/journey-it"));

        Assert.Contains("Nur leicht erwärmen.", page, StringComparison.Ordinal);
        Assert.Empty(host.Services.GetRequiredService<IImportJobScheduler>().Recent(5));
        Assert.False(Taken());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TakingADish_RatesTheHouseholdsHomemadePartsIntoIt(bool linked)
    {
        await RunSqlAsync("CREATE TABLE homemade_links (household_id TEXT NOT NULL, canonical_name TEXT NOT NULL, recipe_id TEXT NOT NULL);"
            + (linked ? "INSERT INTO homemade_links VALUES ('home', 'bouillon', 'gratin');" : ""));
        await using var host = WithoutBackgroundJobs();
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var resp = await client.PostFormAsync("/recipe/journey-it", "/recipes/favorite", [new("recipeId", "journey-it"), new("favorite", "true")]);

        Assert.True(Taken());
        var refresh = host.Services.GetRequiredService<IImportJobScheduler>().Recent(5).SingleOrDefault(j => j.Kind == ImportJobKind.Homemade);
        Assert.Equal(linked, refresh is { Ingredient: null, HomemadeRecipe: null });
    }

    [Fact]
    public async Task ADeletedDish_IsNeitherTheWeeksDishNorListed()
    {
        await RunSqlAsync("INSERT INTO recipe_households VALUES ('journey-it', 'home', 'x');");
        using var client = _factory.CreateClient();
        Assert.Contains("Gnocchi", await Get(client, JourneyView.Path), StringComparison.Ordinal);

        _factory.Services.GetRequiredService<RecipeExtrasStore>().SetDeleted("journey-it", TimeProvider.System.GetUtcNow());

        Assert.DoesNotContain("Gnocchi", await Get(client, JourneyView.Path), StringComparison.Ordinal);
        Assert.DoesNotContain("Gnocchi", await Get(client, "/week"), StringComparison.Ordinal);
    }

    [Fact]
    public void ChangingAnAnswerOrStars_KeepsTheFirstCookedDay()
    {
        var store = new RecipeExtrasStore(Path.Combine(_dir, "answers.json"));
        for (var week = 0; week < 3; week++)
        {
            Assert.True(store.SetTried("journey-it", "p", tolerated: true, null, Monday.AddDays(7 * week)));
            Assert.True(store.SetRating("journey-se", "p", 3 + week, Monday.AddDays(7 * week)));
        }

        Assert.All(["journey-it", "journey-se"], id =>
            Assert.Equal(Monday, JourneyView.FirstCooked(id, store.Get(id), [], at => DateOnly.FromDateTime(at.Date))));
    }

    [Fact]
    public async Task WhileTheRecipesCannotBeRead_APlannedDishStillReachesTheDiary()
    {
        await using var host = WithoutBackgroundJobs();
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var person = host.Services.GetRequiredService<ProfileStore>().GetAll()[0].Id;
        var today = DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().Date);
        Assert.NotNull(host.Services.GetRequiredService<MealPlanStore>().Add(today, MealSlot.Dinner, "journey-it", "Gnocchi", "alle", today));
        var token = await client.TokenAsync("/diary");
        SqliteConnection.ClearAllPools();
        await File.WriteAllTextAsync(Path.Combine(_dir, "recipes.db"), "not a database");
        using var form = new FormUrlEncodedContent(
            [new("__RequestVerificationToken", token), new("personId", person), new("recipeId", "journey-it")]);

        using var resp = await client.PostAsync(new Uri("/diary/meal", UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("Gnocchi", Assert.Single(host.Services.GetRequiredService<DiaryStore>().For(person)).Title);
    }

    /// <summary>The app without its background jobs: they stay queued, so a test can read them.</summary>
    private WebApplicationFactory<Program> WithoutBackgroundJobs(Action<IServiceCollection>? more = null) =>
        _factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            _ = s.RemoveAll<Microsoft.Extensions.Hosting.IHostedService>();
            more?.Invoke(s);
        }));

    private async Task RunSqlAsync(string sql)
    {
        await using var conn = new SqliteConnection($"Data Source={Path.Combine(_dir, "recipes.db")};Pooling=False");
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
#pragma warning disable CA2100 // fixed test statements
        cmd.CommandText = sql;
#pragma warning restore CA2100
        _ = await cmd.ExecuteNonQueryAsync();
    }
}
