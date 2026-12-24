using System.IO.Compression;
using System.Net;
using System.Security.Claims;
using DAOlicious.Domain;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Import;
using DAOlicious.Web.Journey;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>What of a household the journey reads, and every way a recipe becomes the household's own.</summary>
public sealed partial class JourneyTests
{
    private const string CookedStop = "journey-map__stop--cooked";

    [Fact]
    public async Task AMealOnlyInSomeoneElsesDiary_StaysPrivate()
    {
        var people = _factory.Services.GetRequiredService<ProfileStore>();
        var mine = people.GetAll()[0];
        var theirs = people.Save(null, "Robin", mine.Settings);
        var now = TimeProvider.System.GetUtcNow();
        Assert.True(_factory.Services.GetRequiredService<DiaryStore>()
            .Add(new DiaryEntry("m", theirs.Id, now.AddHours(-1), DiaryKind.Meal, "journey-it", "Gnocchi"), now));
        var accounts = new AccountStore(Path.Combine(_dir, AccountStore.FileName), TimeProvider.System);
        foreach (var (id, person) in new[] { ("me", mine.Id), ("they", theirs.Id) })
        {
            Assert.True(accounts.TryCreate(new Account
            {
                Id = id,
                Name = id,
                SecurityStamp = "s",
                CreatedAt = DateTimeOffset.UnixEpoch,
                ProfileId = person,
            }));
        }

        Assert.DoesNotContain(CookedStop, await JourneySeenBy("me", accounts), StringComparison.Ordinal);
        Assert.Contains(CookedStop, await JourneySeenBy("they", accounts), StringComparison.Ordinal);
    }

    [Fact]
    public async Task EditingAnUntakenRecipe_TakesIt_SoOurVersionCanBeSaved()
    {
        // Without the background jobs: the ingest is not part of this test.
        await using var host = _factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.RemoveAll<Microsoft.Extensions.Hosting.IHostedService>()));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var resp = await client.PostFormAsync("/recipe/journey-it/edit", "/recipe/journey-it/edit",
            [new("_handler", "recipe-edit"), new("Form.Sent", "1"), new("Form.Title", "Gnocchi"), new("Form.Ingredients", "500 g Kartoffeln")]);

        Assert.Contains("/import/status/", resp.Headers.Location!.ToString(), StringComparison.Ordinal);
        Assert.Equal(ImportJobKind.SaveDraft, Assert.Single(host.Services.GetRequiredService<IImportJobScheduler>().Recent(5)).Kind);
        Assert.True(Taken());
    }

    [Fact]
    public async Task SwappingItIntoTheVote_TakesIt()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var resp = await client.PostFormAsync("/recipe/journey-it", "/today/vote/swap", [new("recipeId", "journey-it")]);

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.True(Taken());
    }

    [Fact]
    public async Task RestoringAnExport_TakesItsJourneyRecipesAgain()
    {
        await using var zip = new MemoryStream();
        await using (var archive = new ZipArchive(zip, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, text) in new[]
            {
                ("export.json", "{}"),
                ("recipes.json", """[{"id":"journey-it","sourceUrl":"manual","title":"Gnocchi","ingredients":["500 g Kartoffeln"]}]"""),
            })
            {
                await using var writer = new StreamWriter(await archive.CreateEntry(name).OpenAsync());
                await writer.WriteAsync(text);
            }
        }

        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var form = new MultipartFormDataContent();
        using var token = new StringContent(await client.TokenAsync("/privacy"));
        using var confirm = new StringContent("ja");
        using var file = new ByteArrayContent(zip.ToArray());
        form.Add(token, "__RequestVerificationToken");
        form.Add(confirm, "confirm");
        form.Add(file, "file", "export.zip");

        using var resp = await client.PostAsync(new Uri("/data/import", UriKind.Relative), form);

        Assert.Contains("restore=ok&recipes=0&own=0&missing=0", resp.Headers.Location!.ToString(), StringComparison.Ordinal);
        Assert.True(Taken());
    }

    [Fact]
    public async Task ATakenDish_ShowsTheHouseholdsOwnVersion()
    {
        await using (var conn = new SqliteConnection($"Data Source={Path.Combine(_dir, "recipes.db")};Pooling=False"))
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO recipe_households VALUES ('journey-it', 'home', 'x');
                CREATE TABLE recipe_variants (recipe_id TEXT NOT NULL, base TEXT NOT NULL, concerns TEXT NOT NULL,
                    ingredients_json TEXT NOT NULL, instructions_json TEXT NOT NULL, flags_json TEXT NOT NULL,
                    changes_json TEXT NOT NULL, verdict INTEGER NOT NULL, prep_time_minutes INTEGER, cook_time_minutes INTEGER,
                    rest_time_minutes INTEGER, total_time_minutes INTEGER, flags_version INTEGER, rules_stamp TEXT,
                    source_hash TEXT NOT NULL, written_at TEXT NOT NULL, techniques_json TEXT, title TEXT, nutrition_json TEXT,
                    servings INTEGER, PRIMARY KEY (recipe_id, base, concerns));
                INSERT INTO recipe_variants (recipe_id, base, concerns, ingredients_json, instructions_json, flags_json,
                        changes_json, verdict, source_hash, written_at, title)
                    VALUES ('journey-it', 'own:home', '', '[]', '[]', '[]', '[]', 0, 'h', 'w', 'Unsere Gnocchi');
                """;
            _ = await cmd.ExecuteNonQueryAsync();
        }

        using var client = _factory.CreateClient();

        Assert.Contains("Unsere Gnocchi", await Get(client, JourneyView.Path), StringComparison.Ordinal);
    }

    private async Task<string> JourneySeenBy(string accountId, AccountStore accounts)
    {
        await using var host = _factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s
            .RemoveAll<AccountStore>().AddSingleton(accounts).AddSingleton<IStartupFilter>(new SignIn(accountId))));
        using var client = host.CreateClient();
        return await Get(client, JourneyView.Path);
    }

    /// <summary>Signs every request in, ahead of the app's own middleware.</summary>
    private sealed class SignIn(string accountId) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            _ = app.Use((context, rest) =>
            {
                context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, accountId)], "Identity.Application"));
                return rest(context);
            });
            next(app);
        };
    }
}
