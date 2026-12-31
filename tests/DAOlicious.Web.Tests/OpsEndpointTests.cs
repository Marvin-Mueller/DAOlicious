using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using DAOlicious.Web.Operations;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DAOlicious.Web.Tests;

/// <summary>
/// <c>/ops/status</c> and <c>/ops/backup</c>: behind the site password, report
/// recorded errors, and produce a bundle that restore-data.sh can read.
/// </summary>
public sealed class OpsEndpointTests : IDisposable
{
    private readonly TestDataDir _dir = new("dao-ops-");

    public OpsEndpointTests()
    {
        _ = Directory.CreateDirectory(Path.Combine(_dir, "recipe-images"));
        using (var conn = new SqliteConnection($"Data Source={DbPath}"))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "CREATE TABLE recipes (id TEXT PRIMARY KEY); INSERT INTO recipes VALUES ('a'), ('b');";
            _ = cmd.ExecuteNonQuery();
        }

        File.WriteAllText(Path.Combine(_dir, "profiles.json"), "[]");
        _ = Directory.CreateDirectory(Path.Combine(_dir, "ops"));
        File.WriteAllText(Path.Combine(_dir, "ops", "feedback.jsonl"), "{}\n");
        foreach (var name in DataFiles.NextToProfiles)
        {
            File.WriteAllText(Path.Combine(_dir, name), "[]");
        }

        File.WriteAllText(Path.Combine(_dir, "recipe-images", "a.jpg"), "jpg");
        _ = Directory.CreateDirectory(Path.Combine(_dir, "recipe-photos"));
        File.WriteAllText(Path.Combine(_dir, "recipe-photos", "0123456789abcdef0123456789abcdef.jpg"), "jpg");
    }

    private string DbPath => Path.Combine(_dir, "recipes.db");

    /// <inheritdoc/>
    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        _dir.Dispose();
    }

    [Fact]
    public async Task StatusNeedsThePassword()
    {
        await using var factory = new OpsFactory(DbPath);
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(new Uri("/ops/status", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task StatusReportsHouseholdsAgainstTheLimit_IdsAndSizesOnly()
    {
        await using var factory = new OpsFactory(DbPath);
        using var client = Authorized(factory);
        var index = factory.Services.GetRequiredService<Household.HouseholdRegistry>().Index!;
        var entry = index.Create("Familie Beispiel");
        _ = Directory.CreateDirectory(index.DirectoryOf(entry));
        await File.WriteAllTextAsync(Path.Combine(index.DirectoryOf(entry), "profiles.json"), "[\"Robin\"]");

        var json = await client.GetStringAsync(new Uri("/ops/status", UriKind.Relative));
        using var doc = JsonDocument.Parse(json);
        var households = doc.RootElement.GetProperty("households");

        Assert.Equal(1, households.GetProperty("count").GetInt32());
        Assert.Equal(20, households.GetProperty("limit").GetInt32());
        Assert.Equal(entry.Id, households.GetProperty("largest")[0].GetProperty("id").GetString());
        Assert.True(households.GetProperty("largest")[0].GetProperty("bytes").GetInt64() > 0);
        Assert.Equal(5, doc.RootElement.GetProperty("capacity").GetProperty("householdPercent").GetInt32());
        Assert.DoesNotContain("Familie Beispiel", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StatusReportsVersionHealthAndRecordedErrors()
    {
        await using var factory = new OpsFactory(DbPath);
        using var client = Authorized(factory);
        factory.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Test").Log(LogLevel.Error, default, "Kaputt", null, (s, _) => s);

        using var doc = JsonDocument.Parse(await client.GetStringAsync(new Uri("/ops/status", UriKind.Relative)));
        var root = doc.RootElement;
        Assert.Equal("test-sha", root.GetProperty("version").GetString());
        Assert.Equal("Healthy", root.GetProperty("health").GetString());
        Assert.Equal(1, root.GetProperty("errors").GetProperty("lastHour").GetInt32());
        Assert.Equal("Kaputt", root.GetProperty("recentErrors")[0].GetProperty("message").GetString());
    }

    [Fact]
    public async Task StatusReportsServerTimePerPageArea()
    {
        await using var factory = new OpsFactory(DbPath);
        using var client = Authorized(factory);
        using var page = await client.GetAsync(new Uri("/shopping", UriKind.Relative));

        using var doc = JsonDocument.Parse(await client.GetStringAsync(new Uri("/ops/status", UriKind.Relative)));
        var areas = doc.RootElement.GetProperty("timings").GetProperty("areas");
        var shopping = areas.EnumerateArray().Single(a => a.GetProperty("area").GetString() == "/shopping");
        Assert.Equal(1, shopping.GetProperty("count").GetInt32());
        Assert.DoesNotContain(areas.EnumerateArray(), a => a.GetProperty("area").GetString() == "/ops");
    }

    [Fact]
    public async Task StatusCountsUsePerRoute_TemplatesOnly_AndListsRoutesNeverUsed()
    {
        await using var factory = new OpsFactory(DbPath);
        using var client = Authorized(factory);
        using var page = await client.GetAsync(new Uri("/privacy", UriKind.Relative));
        using var stored = new HttpRequestMessage(HttpMethod.Get, new Uri("/privacy", UriKind.Relative));
        stored.Headers.Add("Purpose", "prefetch");
        using var prefetch = await client.SendAsync(stored);

        using var doc = JsonDocument.Parse(await client.GetStringAsync(new Uri("/ops/status", UriKind.Relative)));
        var usage = doc.RootElement.GetProperty("usage");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var month = usage.GetProperty("months")[0];
        var counts = month.GetProperty("counts").EnumerateArray().ToList();
        Assert.Contains(counts, c => c.GetProperty("key").GetString() == "GET /privacy" && c.GetProperty("count").GetInt64() == 1);
        Assert.DoesNotContain(counts, c => c.GetProperty("key").GetString()!.Contains("/ops", StringComparison.Ordinal));
        var never = usage.GetProperty("neverUsed").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Contains("POST /week/plan", never);
        Assert.DoesNotContain("GET /privacy", never);
        Assert.DoesNotContain(never, k => k!.StartsWith("GET /ops", StringComparison.Ordinal) || k.Contains("/_", StringComparison.Ordinal));
        Assert.DoesNotContain(never, k => k!.Contains(" /sign-in", StringComparison.Ordinal) || k.Contains(" /invite", StringComparison.Ordinal) || k.EndsWith(" /not-found", StringComparison.Ordinal));
    }

    [Fact]
    public async Task VitalsFromTheBrowserShowPerAreaInTheStatus()
    {
        await using var factory = new OpsFactory(DbPath);
        using var client = Authorized(factory);
        using var posted = await PostVitalsAsync(client, """{"path":"/week/2026-12-21","lcp":812.5,"inp":64,"cls":0.004}""");
        Assert.Equal(HttpStatusCode.NoContent, posted.StatusCode);

        using var doc = JsonDocument.Parse(await client.GetStringAsync(new Uri("/ops/status", UriKind.Relative)));
        var week = doc.RootElement.GetProperty("vitals").GetProperty("areas").EnumerateArray().Single();
        Assert.Equal("/week", week.GetProperty("area").GetString());
        Assert.Equal(812.5, week.GetProperty("lcp").GetProperty("p75").GetDouble());
        Assert.Equal(1, week.GetProperty("inp").GetProperty("count").GetInt32());
    }

    [Fact]
    public async Task ALoadThatWaitedForTheMachineIsMarkedAndKeptApart()
    {
        await using var factory = new OpsFactory(DbPath);
        await using var open = Open(factory);
        using var client = open.CreateClient();
        using var first = await client.GetAsync(new Uri("/week", UriKind.Relative));
        Assert.Equal([MachineWake.Mark], first.Headers.GetValues("Server-Timing"));
        using var posted = await PostVitalsAsync(client, """{"path":"/week","lcp":4200,"cold":true}""");

        using var doc = JsonDocument.Parse(await client.GetStringAsync(new Uri("/ops/status", UriKind.Relative)));
        var week = doc.RootElement.GetProperty("vitals").GetProperty("areas").EnumerateArray().Single();
        Assert.Equal(JsonValueKind.Null, week.GetProperty("lcp").ValueKind);
        Assert.Equal(4200, week.GetProperty("coldLcp").GetProperty("p75").GetDouble());
    }

    [Fact]
    public async Task WhatNobodyOpenedLeavesTheMarkToTheFirstPageAPersonGets()
    {
        var clock = new ManualTimeProvider();
        var wake = new MachineWake(clock);
        await using var factory = new OpsFactory(DbPath);
        await using var guarded = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton(wake)));
        await using var open = Open(guarded);
        using var anonymous = guarded.CreateClient(new() { AllowAutoRedirect = false });
        using var client = open.CreateClient();
        using var ahead = new HttpRequestMessage(HttpMethod.Get, "/shopping");
        ahead.Headers.Add("Purpose", "prefetch");

        // The deploy's smoke test, a page behind the sign-in, a copy stored ahead, a page that does not exist.
        foreach (var response in new[]
        {
            await anonymous.GetAsync(new Uri("/sign-in", UriKind.Relative)),
            await anonymous.GetAsync(new Uri("/week", UriKind.Relative)),
            await client.SendAsync(ahead),
            await client.GetAsync(new Uri("/no-such-page", UriKind.Relative)),
        })
        {
            Assert.False(response.Headers.Contains("Server-Timing"));
            response.Dispose();
        }

        clock.Advance(MachineWake.WakeWindow + TimeSpan.FromSeconds(1));
        using var first = await client.GetAsync(new Uri("/week", UriKind.Relative));
        using var second = await client.GetAsync(new Uri("/week", UriKind.Relative));

        Assert.Equal([MachineWake.Mark], first.Headers.GetValues("Server-Timing"));
        Assert.False(second.Headers.Contains("Server-Timing"));
    }

    [Fact]
    public async Task AnOpeningOfTheAppShowsAsLaunchNotAsPageVitals()
    {
        await using var factory = new OpsFactory(DbPath);
        using var client = Authorized(factory);
        using var posted = await PostVitalsAsync(client, """{"path":"/","launch":{"ttfb":2400,"fcp":2650,"ready":3100,"type":"navigate"}}""");
        Assert.Equal(HttpStatusCode.NoContent, posted.StatusCode);

        using var doc = JsonDocument.Parse(await client.GetStringAsync(new Uri("/ops/status", UriKind.Relative)));
        var vitals = doc.RootElement.GetProperty("vitals");
        Assert.Empty(vitals.GetProperty("areas").EnumerateArray());
        var launch = Assert.Single(vitals.GetProperty("launches").EnumerateArray());
        Assert.Equal("/", launch.GetProperty("area").GetString());
        Assert.Equal(2400, launch.GetProperty("ttfb").GetDouble());
        Assert.Equal(2650, launch.GetProperty("fcp").GetDouble());
        Assert.Equal("navigate", launch.GetProperty("type").GetString());
    }

    [Fact]
    public async Task StatusNamesTheAreasThatAreSlowInTheBrowser()
    {
        await using var factory = new OpsFactory(DbPath);
        using var client = Authorized(factory);
        for (var i = 0; i < WebVitals.MinViews; i++)
        {
            using var posted = await PostVitalsAsync(client, """{"path":"/week","lcp":900,"inp":350}""");
        }

        using var doc = JsonDocument.Parse(await client.GetStringAsync(new Uri("/ops/status", UriKind.Relative)));
        var vitals = doc.RootElement.GetProperty("vitals");
        // The names the watch (scripts/watch-live.py) and scripts/scorecard.py read.
        var slow = Assert.Single(vitals.GetProperty("slow").EnumerateArray());
        Assert.Equal("/week", slow.GetProperty("area").GetString());
        Assert.Equal("inp", slow.GetProperty("measure").GetString());
        Assert.Equal(350, slow.GetProperty("p75").GetDouble());
        Assert.Equal(200, slow.GetProperty("limit").GetDouble());
        Assert.Equal(WebVitals.MinViews, slow.GetProperty("count").GetInt32());
        var limits = vitals.GetProperty("limits");
        Assert.Equal(WebVitals.MinViews, limits.GetProperty("minViews").GetInt32());
        Assert.Equal(2500, limits.GetProperty("lcpMs").GetDouble());
        Assert.Equal(200, limits.GetProperty("inpMs").GetDouble());
    }

    [Theory]
    [InlineData("""{"path":"/ops/status","lcp":100}""", HttpStatusCode.NoContent)]
    [InlineData("""{"path":"week","lcp":100}""", HttpStatusCode.NoContent)]
    [InlineData("""{"path":"/made-up","lcp":100}""", HttpStatusCode.NoContent)]
    [InlineData("""{"path":"/api/recipes","lcp":100}""", HttpStatusCode.NoContent)]
    [InlineData("""{"path":"/week","lcp":"fast"}""", HttpStatusCode.BadRequest)]
    public async Task VitalsWithoutAPageOrNumbersAreNotKept(string json, HttpStatusCode expected)
    {
        await using var factory = new OpsFactory(DbPath);
        using var client = Authorized(factory);
        using var posted = await PostVitalsAsync(client, json);
        Assert.Equal(expected, posted.StatusCode);
        Assert.Empty(factory.Services.GetRequiredService<WebVitals>().Areas());
    }

    [Fact]
    public async Task VitalsRefuseALargeBodyBeforeReadingIt()
    {
        await using var factory = new OpsFactory(DbPath);
        using var client = Authorized(factory);
        var json = $$"""{"path":"/week","lcp":100,"pad":"{{new string('x', 2000)}}"}""";
        using var posted = await PostVitalsAsync(client, json);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, posted.StatusCode);
        Assert.Empty(factory.Services.GetRequiredService<WebVitals>().Areas());
    }

    [Fact]
    public async Task VitalsNeedThePassword()
    {
        await using var factory = new OpsFactory(DbPath);
        using var client = factory.CreateClient();
        using var posted = await PostVitalsAsync(client, """{"path":"/","lcp":1}""");
        Assert.Equal(HttpStatusCode.Unauthorized, posted.StatusCode);
    }

    [Fact]
    public async Task StatusReportsTheSchemaVersionOfTheDbAndTheApp()
    {
        await using var factory = new OpsFactory(DbPath);
        using var client = Authorized(factory);

        using var doc = JsonDocument.Parse(await client.GetStringAsync(new Uri("/ops/status", UriKind.Relative)));
        var schema = doc.RootElement.GetProperty("schema");
        // The test DB is made by hand, without the ingest's stamp: version 0.
        Assert.Equal(0, schema.GetProperty("db").GetInt32());
        Assert.Equal(Data.RecipeDbSchema.KnownVersion, schema.GetProperty("app").GetInt32());
    }

    [Fact]
    public async Task StatusNamesTheSearchForRecipes_AlsoBeforeTheFirst()
    {
        await using (var conn = new SqliteConnection($"Data Source={DbPath}"))
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE discoveries (id TEXT, source_url TEXT, portal TEXT, title TEXT, total_time_minutes INTEGER,
                  lines_json TEXT, flags_json TEXT, flags_version INTEGER, found_on TEXT);
                INSERT INTO discoveries VALUES ('f1', 'https://example.org/1', 'Portal', 'Suppe', NULL, '[]', '[]', $version, '2026-12-23');
                """;
            _ = cmd.Parameters.AddWithValue("$version", Data.RecipeDbSchema.FlagsVersion);
            _ = await cmd.ExecuteNonQueryAsync();
        }

        await using var factory = new OpsFactory(DbPath);
        using var client = Authorized(factory);

        using var doc = JsonDocument.Parse(await client.GetStringAsync(new Uri("/ops/status", UriKind.Relative)));
        var discover = doc.RootElement.GetProperty("discover");
        Assert.Equal(JsonValueKind.Null, discover.GetProperty("state").ValueKind);
        Assert.Equal(1, discover.GetProperty("finds").GetInt32());
        Assert.Equal("2026-12-23", discover.GetProperty("newestFind").GetString());
    }

    [Fact]
    public async Task StatusShowsTheKnowledgeCoverageOnceTheIngestWroteIt()
    {
        await using var factory = new OpsFactory(DbPath);
        using var client = Authorized(factory);

        using (var before = JsonDocument.Parse(await client.GetStringAsync(new Uri("/ops/status", UriKind.Relative))))
        {
            // No ingest_meta table yet (no import since the count existed): null, not an error.
            Assert.Equal(JsonValueKind.Null, before.RootElement.GetProperty("knowledgeCoverage").ValueKind);
        }

        await using (var conn = new SqliteConnection($"Data Source={DbPath}"))
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE ingest_meta (key TEXT PRIMARY KEY, value TEXT);
                INSERT INTO ingest_meta VALUES ('knowledge_coverage',
                  '{"recipes":2,"gap_lines":{"unknown":3,"histamine":1},"top_gaps":[{"kind":"unknown","name":"yuzu","count":2}]}');
                """;
            _ = await cmd.ExecuteNonQueryAsync();
        }

        SqliteConnection.ClearAllPools();
        using var doc = JsonDocument.Parse(await client.GetStringAsync(new Uri("/ops/status", UriKind.Relative)));
        var coverage = doc.RootElement.GetProperty("knowledgeCoverage");
        Assert.Equal(3, coverage.GetProperty("gap_lines").GetProperty("unknown").GetInt32());
        Assert.Equal("yuzu", coverage.GetProperty("top_gaps")[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task ClientErrorsAreNotCounted()
    {
        await using var factory = new OpsFactory(DbPath);
        using var client = Authorized(factory);
        factory.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Test")
            .Log(LogLevel.Error, default, "Bad", new BadHttpRequestException("no form"), (s, _) => s);

        using var doc = JsonDocument.Parse(await client.GetStringAsync(new Uri("/ops/status", UriKind.Relative)));
        Assert.Equal(0, doc.RootElement.GetProperty("errors").GetProperty("lastHour").GetInt32());
    }

    [Fact]
    public async Task BackupContainsConsistentDbAndUserFiles()
    {
        await using var factory = new OpsFactory(DbPath);
        using var client = Authorized(factory);

        using var response = await client.GetAsync(new Uri("/ops/backup?images=1", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("2", response.Headers.GetValues("X-Recipe-Count").Single());

        var entries = await ReadTarGzAsync(await response.Content.ReadAsStreamAsync());
        Assert.Contains("recipes.db", entries);
        Assert.Contains("profiles.json", entries);
        Assert.Contains("ops/feedback.jsonl", entries);
        Assert.All(DataFiles.NextToProfiles, name => Assert.Contains(name, entries));
        Assert.Contains("shopping-share.json", entries);
        Assert.Contains("recipe-images/a.jpg", entries);
        Assert.Contains("recipe-photos/0123456789abcdef0123456789abcdef.jpg", entries);
    }

    [Fact]
    public async Task DailyBackup_LeavesPhotosToTheVolumeSnapshots()
    {
        await using var factory = new OpsFactory(DbPath);
        using var client = Authorized(factory);

        using var response = await client.GetAsync(new Uri("/ops/backup", UriKind.Relative));
        var entries = await ReadTarGzAsync(await response.Content.ReadAsStreamAsync());

        Assert.Contains("recipe-extras.json", entries);
        Assert.DoesNotContain(entries, e => e.StartsWith("recipe-photos/", StringComparison.Ordinal));
    }

    [Fact]
    public async Task StatusTellsWhenTheCheckLastCame_AndMemoryAndRestarts()
    {
        await using var factory = new OpsFactory(DbPath);
        using var client = Authorized(factory);
        await File.WriteAllTextAsync(Path.Combine(_dir, "ops", "restarts.log"), $"{DateTimeOffset.UtcNow.ToUnixTimeSeconds()} 21000\n");
        _ = await client.GetStringAsync(new Uri("/ops/feedback", UriKind.Relative));

        using var doc = JsonDocument.Parse(await client.GetStringAsync(new Uri("/ops/status", UriKind.Relative)));
        var checks = doc.RootElement.GetProperty("outsideChecks");
        Assert.Equal(JsonValueKind.String, checks.GetProperty("lastCheckAt").ValueKind);
        Assert.Equal(1, doc.RootElement.GetProperty("restarts").GetProperty("last24Hours").GetInt32());
        Assert.False(doc.RootElement.GetProperty("memory").GetProperty("low").GetBoolean());
    }

    [Fact]
    public async Task AFeedbackFetchThatFails_DoesNotCountAsFetched()
    {
        await using var factory = new OpsFactory(DbPath);
        using var client = Authorized(factory);
        var pending = Path.Combine(_dir, "ops", "feedback.jsonl");
        await File.WriteAllTextAsync(pending, "\n");
        await using (new FileStream(pending, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            using var failed = await client.GetAsync(new Uri("/ops/feedback", UriKind.Relative));
            Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        }

        using var doc = JsonDocument.Parse(await client.GetStringAsync(new Uri("/ops/status", UriKind.Relative)));
        Assert.Equal(JsonValueKind.Null, doc.RootElement.GetProperty("outsideChecks").GetProperty("lastCheckAt").ValueKind);
    }

    [Fact]
    public async Task TheWatchdogsProbeAnswersWithoutSignIn()
    {
        await using var factory = new OpsFactory(DbPath);
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(new Uri("/alive", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task BackupWithoutImagesLeavesThemOut()
    {
        await using var factory = new OpsFactory(DbPath);
        using var client = Authorized(factory);
        using var response = await client.GetAsync(new Uri("/ops/backup", UriKind.Relative));
        var entries = await ReadTarGzAsync(await response.Content.ReadAsStreamAsync());
        Assert.DoesNotContain(entries, e => e.StartsWith("recipe-images/", StringComparison.Ordinal));
    }

    [Fact]
    public void JournalKeepsOnlyTheNewestEntriesAndSkipsBrokenLines()
    {
        var path = Path.Combine(_dir, "ops", "errors.jsonl");
        var journal = new ErrorJournal(path, TimeProvider.System);
        journal.Record("c", "first", null);
        File.AppendAllText(path, "{kaputt\n");
        for (var i = 0; i < ErrorJournal.MaxEntries + 60; i++)
        {
            journal.Record("c", $"m{i}", new InvalidOperationException("x"));
        }

        var all = journal.Since(DateTimeOffset.MinValue);
        Assert.InRange(all.Count, ErrorJournal.MaxEntries, ErrorJournal.MaxEntries + 50);
        Assert.DoesNotContain(all, e => e.Message == "first");
        Assert.Equal("InvalidOperationException: x", all[0].Exception);
    }

    /// <summary>Without a site password and accounts the pages are open, as on a developer's machine.</summary>
    private static WebApplicationFactory<Program> Open(WebApplicationFactory<Program> factory) =>
        factory.WithWebHostBuilder(b => b.UseSetting("Daolicious:Auth:Password", ""));

    private static HttpClient Authorized(WebApplicationFactory<Program> factory)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes("dao:geheim")));
        return client;
    }

    private static async Task<HttpResponseMessage> PostVitalsAsync(HttpClient client, string json)
    {
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        return await client.PostAsync(new Uri("/ops/vitals", UriKind.Relative), content);
    }

    private static async Task<List<string>> ReadTarGzAsync(Stream stream)
    {
        var names = new List<string>();
        await using var gzip = new GZipStream(stream, CompressionMode.Decompress);
        await using var tar = new TarReader(gzip);
        while (await tar.GetNextEntryAsync() is { } entry)
        {
            names.Add(entry.Name);
        }

        return names;
    }

    private sealed class OpsFactory(string dbPath) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder
                .UseSetting("Daolicious:DbPath", dbPath)
                .UseSetting("Daolicious:Auth:Password", "geheim")
                .UseSetting("DAOLICIOUS_VERSION", "test-sha");
    }
}
