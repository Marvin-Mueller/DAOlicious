using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Import;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

// ---------------------------------------------------------------------------
// Fakes
// ---------------------------------------------------------------------------

/// <summary>
/// Fake IRecipeQuery backed by an in-memory dictionary.
/// Tracks total GetById call count for assertions.
/// </summary>
internal sealed class FakeRecipeQuery : IRecipeQuery
{
    private readonly Dictionary<string, RecipeDetail?> _db = [with(StringComparer.Ordinal)];

    /// <summary>Gets the total number of GetById calls received.</summary>
    public int GetByIdCallCount { get; private set; }

    /// <summary>Seeds the fake DB with a specific response for <paramref name="id"/>.</summary>
    public void Setup(string id, RecipeDetail? detail) => _db[id] = detail;

    /// <summary>When set, GetById throws it (an unreadable recipe DB).</summary>
    public Exception? Failure { get; set; }

    /// <summary>Language of the last GetById call (null = none given).</summary>
    public ContentLanguage? LastLanguage { get; private set; }

    /// <inheritdoc/>
    public RecipeDetail? GetById(string id, ContentLanguage? language = null)
    {
        GetByIdCallCount++;
        if (Failure is { } failure)
        {
            throw failure;
        }

        LastLanguage = language;
        return _db.TryGetValue(id, out var r) ? r : null;
    }

    /// <inheritdoc/>
    public IReadOnlyList<RecipeListItem> Query(RecipeFilter filter) => Items;

    /// <summary>What <see cref="Query"/> returns, whatever the filter (empty by default).</summary>
    public List<RecipeListItem> Items { get; } = [];

    /// <summary>What <see cref="IngredientDepartments"/> returns (empty by default); throws <see cref="Failure"/> when set.</summary>
    public Dictionary<string, string> Departments { get; } = [with(StringComparer.OrdinalIgnoreCase)];

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, string> IngredientDepartments() => Failure is { } f ? throw f : Departments;
}

/// <summary>
/// Fake IRecipeImporter with a configurable outcome.
/// Tracks how many times ImportAsync was called.
/// </summary>
internal sealed class FakeRecipeImporter : IRecipeImporter
{
    private ImportOutcome _outcome = ImportOutcome.Success("ok");

    /// <summary>Gets the total number of ImportAsync calls received.</summary>
    public int ImportCallCount { get; private set; }

    /// <summary>Configures the outcome returned by the next ImportAsync call.</summary>
    public void SetupOutcome(ImportOutcome outcome) => _outcome = outcome;

    /// <inheritdoc/>
    public Task<ImportOutcome> ImportAsync(
        string url, IProgress<ImportProgress>? progress, CancellationToken ct)
    {
        ImportCallCount++;
        return Task.FromResult(_outcome);
    }

    /// <summary>Gets the number of ReevaluateAsync calls received.</summary>
    public int ReevaluateCallCount { get; private set; }

    /// <inheritdoc/>
    public Task<ImportOutcome> ReevaluateAsync(
        IProgress<ImportProgress>? progress, CancellationToken ct)
    {
        ReevaluateCallCount++;
        return Task.FromResult(ImportOutcome.Success("reevaluated"));
    }

    /// <summary>Gets the draft folders and files the worker handed over.</summary>
    public List<string> DraftCalls { get; } = [];

    /// <inheritdoc/>
    public Task<ImportOutcome> ExtractDraftAsync(string draftFolder, CancellationToken ct)
    {
        DraftCalls.Add(draftFolder);
        return Task.FromResult(_outcome);
    }

    /// <inheritdoc/>
    public Task<ImportOutcome> SaveDraftAsync(string draftFile, CancellationToken ct)
    {
        DraftCalls.Add(draftFile);
        return Task.FromResult(_outcome);
    }
}

/// <summary>
/// Query that returns null on the first GetById call and the supplied detail on all subsequent calls.
/// Models the cache-miss-then-import-success flow.
/// </summary>
internal sealed class TwoPhaseQuery(RecipeDetail afterImport) : IRecipeQuery
{
    private int _callCount;

    /// <inheritdoc/>
    public RecipeDetail? GetById(string id, ContentLanguage? language = null)
    {
        _callCount++;
        return _callCount == 1 ? null : afterImport;
    }

    /// <inheritdoc/>
    public IReadOnlyList<RecipeListItem> Query(RecipeFilter filter) => Items;

    /// <summary>What <see cref="Query"/> returns, whatever the filter (empty by default).</summary>
    public List<RecipeListItem> Items { get; } = [];
}

/// <summary>Query that always returns null — for testing import_inconsistent.</summary>
internal sealed class AlwaysMissingQuery : IRecipeQuery
{
    /// <inheritdoc/>
    public RecipeDetail? GetById(string id, ContentLanguage? language = null) => null;

    /// <inheritdoc/>
    public IReadOnlyList<RecipeListItem> Query(RecipeFilter filter) => Items;

    /// <summary>What <see cref="Query"/> returns, whatever the filter (empty by default).</summary>
    public List<RecipeListItem> Items { get; } = [];
}

// ---------------------------------------------------------------------------
// Factory
// ---------------------------------------------------------------------------

/// <summary>
/// WebApplicationFactory that replaces real DI services with fakes and injects a test token.
/// </summary>
internal sealed class VerdictTestFactory(
    IRecipeQuery query,
    FakeRecipeImporter importer,
    string apiToken = "test-secret",
    string sitePassword = "")
    : WebApplicationFactory<Program>
{
    /// <inheritdoc/>
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _ = builder.ConfigureAppConfiguration((ctx, config) =>
        {
            _ = ctx; // suppress unused-variable warning
            _ = config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Daolicious:Api:Token"] = apiToken,
                ["Daolicious:Auth:Password"] = sitePassword,
                ["Daolicious:DbPath"] = ":memory:",
            });
        });

        _ = builder.ConfigureServices(services =>
        {
            // Remove production registrations first so the fake is the only implementation
            // — explicit replacement rather than relying on last-registration-wins order.
            _ = services.RemoveAll<IRecipeQuery>();
            _ = services.RemoveAll<IRecipeImporter>();
            _ = services.AddSingleton<IRecipeQuery>(query);
            _ = services.AddScoped<IRecipeImporter>(_ => importer);
        });
    }
}

// ---------------------------------------------------------------------------
// Test data helpers
// ---------------------------------------------------------------------------

/// <summary>Shared constants and factory methods for test data.</summary>
internal static class TestData
{
    /// <summary>A valid Chefkoch recipe URL used across tests.</summary>
    public const string ValidUrl = "https://www.chefkoch.de/rezepte/4432551781096876/Shakshuka.html";

    /// <summary>The expected recipe ID derived from <see cref="ValidUrl"/>.</summary>
    public const string ValidId = "chefkoch-4432551781096876";

    /// <summary>The shared secret token used in test requests.</summary>
    public const string ApiToken = "test-secret";

    /// <summary>
    /// Creates a <see cref="RecipeDetail"/> whose persisted flags evaluate to <paramref name="verdict"/>
    /// for the default profile (the API evaluates flags per person, it does not echo the stored verdict).
    /// Green => no flags; Yellow => omittable histamine flags; Red => defining, irreplaceable flags.
    /// </summary>
    public static RecipeDetail MakeDetail(
        string id,
        Verdict verdict,
        IReadOnlyList<string>? flagDisplayNames = null)
    {
        var names = verdict == Verdict.Green
            ? []
            : flagDisplayNames ?? ["Tomate"];
        IReadOnlyList<FlaggedIngredientDto> flags =
            [.. names.Select(name => new FlaggedIngredientDto(
                    DisplayName: name,
                    Role: verdict == Verdict.Red ? "defining" : "garnish",
                    HistamineClass: "Avoid",
                    Mechanisms: [],
                    FreshnessDependent: false,
                    Lactose: "None",
                    SuggestedSubstitution: null))];

        return new RecipeDetail(
            id,
            "Test Recipe",
            ValidUrl,
            verdict,
            HasUnfixableCore: false,
            Ingredients: [],
            Flags: flags,
            Instructions: []);
    }
}

// ---------------------------------------------------------------------------
// Tests
// ---------------------------------------------------------------------------

/// <summary>
/// Integration tests for POST /api/recipe-verdict and POST /api/verdicts/batch.
/// Uses in-process WebApplicationFactory with fake IRecipeQuery and IRecipeImporter.
/// No real Python subprocess is started.
/// </summary>
public sealed class VerdictEndpointsTests : IDisposable
{
    private static readonly string[] ThreeKnownIds = ["chefkoch-1", "chefkoch-2", "chefkoch-3"];
    private static readonly string[] ThreeMixedIds = ["chefkoch-100", "chefkoch-200", "chefkoch-999"];
    private static readonly string[] InvalidAndValidIds =
        ["chefkoch-123", "invalid-id", "chefkoch-abc", "https://bad.com", ""];

    private readonly FakeRecipeQuery _query = new();
    private readonly FakeRecipeImporter _importer = new();
    private readonly VerdictTestFactory _factory;
    private readonly HttpClient _client;

    /// <summary>Initialises the test host with fakes and a shared HttpClient.</summary>
    public VerdictEndpointsTests()
    {
        _factory = new VerdictTestFactory(_query, _importer, TestData.ApiToken);
        _client = _factory.CreateClient();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    // -----------------------------------------------------------------------
    // Helpers
    // -----------------------------------------------------------------------

    private static async Task<JsonElement> ParseJsonAsync(HttpResponseMessage resp)
    {
        var json = await resp.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<JsonElement>(json);
    }

    // -----------------------------------------------------------------------
    // Token checks — /api/recipe-verdict
    // -----------------------------------------------------------------------

    [Fact]
    public async Task RecipeVerdict_MissingToken_Returns401()
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/recipe-verdict")
        {
            Content = JsonContent.Create(new { url = TestData.ValidUrl }),
        };

        var resp = await _client.SendAsync(req);

        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
        var body = await ParseJsonAsync(resp);
        Assert.Equal("unauthorized", body.GetProperty("error").GetString());
    }

    [Fact]
    public async Task RecipeVerdict_WrongToken_Returns401()
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/recipe-verdict")
        {
            Headers = { { "X-DAO-Token", "wrong-token" } },
            Content = JsonContent.Create(new { url = TestData.ValidUrl }),
        };

        var resp = await _client.SendAsync(req);

        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    // -----------------------------------------------------------------------
    // Token checks — /api/verdicts/batch
    // -----------------------------------------------------------------------

    [Fact]
    public async Task Batch_MissingToken_Returns401()
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/verdicts/batch")
        {
            Content = JsonContent.Create(new { ids = new[] { TestData.ValidId } }),
        };

        var resp = await _client.SendAsync(req);

        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
        var body = await ParseJsonAsync(resp);
        Assert.Equal("unauthorized", body.GetProperty("error").GetString());
    }

    [Fact]
    public async Task Batch_WrongToken_Returns401()
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/verdicts/batch")
        {
            Headers = { { "X-DAO-Token", "wrong" } },
            Content = JsonContent.Create(new { ids = new[] { TestData.ValidId } }),
        };

        var resp = await _client.SendAsync(req);

        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    // -----------------------------------------------------------------------
    // URL validation
    // -----------------------------------------------------------------------

    [Fact]
    public async Task RecipeVerdict_InvalidUrl_Returns400_ImporterNotCalled()
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/recipe-verdict")
        {
            Headers = { { "X-DAO-Token", TestData.ApiToken } },
            Content = JsonContent.Create(new { url = "https://www.google.com/not-a-recipe" }),
        };

        var resp = await _client.SendAsync(req);

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        var body = await ParseJsonAsync(resp);
        Assert.Equal("invalid_url", body.GetProperty("error").GetString());
        Assert.Equal(0, _importer.ImportCallCount);
    }

    [Fact]
    public async Task RecipeVerdict_NullUrl_Returns400_ImporterNotCalled()
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/recipe-verdict")
        {
            Headers = { { "X-DAO-Token", TestData.ApiToken } },
            Content = JsonContent.Create(new { url = (string?)null }),
        };

        var resp = await _client.SendAsync(req);

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        Assert.Equal(0, _importer.ImportCallCount);
    }

    // -----------------------------------------------------------------------
    // Cache hit — no import
    // -----------------------------------------------------------------------

    [Fact]
    public async Task RecipeVerdict_CacheHit_Returns200_KnownTrue_ImportedFalse_ImporterNotCalled()
    {
        _query.Setup(TestData.ValidId,
            TestData.MakeDetail(TestData.ValidId, Verdict.Yellow, ["Tomate (Histamin)", "Sahne (Laktose)"]));

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/recipe-verdict")
        {
            Headers = { { "X-DAO-Token", TestData.ApiToken } },
            Content = JsonContent.Create(new { url = TestData.ValidUrl }),
        };
        var resp = await _client.SendAsync(req);

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var body = await ParseJsonAsync(resp);
        Assert.Equal(TestData.ValidId, body.GetProperty("id").GetString());
        Assert.Equal("Yellow", body.GetProperty("verdict").GetString());
        Assert.True(body.GetProperty("known").GetBoolean());
        Assert.False(body.GetProperty("imported").GetBoolean());
        Assert.Equal(0, _importer.ImportCallCount);
    }

    [Fact]
    public async Task RecipeVerdict_CacheHit_FlagSummary_ContainsDisplayNames_NotRawSighi()
    {
        _query.Setup(TestData.ValidId,
            TestData.MakeDetail(TestData.ValidId, Verdict.Red, ["Tomate (Histamin)", "Parmesan (Laktose)"]));

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/recipe-verdict")
        {
            Headers = { { "X-DAO-Token", TestData.ApiToken } },
            Content = JsonContent.Create(new { url = TestData.ValidUrl }),
        };
        var resp = await _client.SendAsync(req);

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var body = await ParseJsonAsync(resp);
        var flagSummary = body.GetProperty("flagSummary")
            .EnumerateArray()
            .Select(static e => e.GetString()!)
            .ToList();
        Assert.Contains("Tomate (Histamin)", flagSummary);
        Assert.Contains("Parmesan (Laktose)", flagSummary);
        Assert.DoesNotContain(flagSummary,
            static f => f.StartsWith("Class:", StringComparison.OrdinalIgnoreCase));
    }

    // -----------------------------------------------------------------------
    // Cache miss → import success
    // -----------------------------------------------------------------------

    [Fact]
    public async Task RecipeVerdict_CacheMissThenImportSuccess_Returns200_ImportedTrue()
    {
        var twoPhase = new TwoPhaseQuery(TestData.MakeDetail(TestData.ValidId, Verdict.Green));
        await using var factory = new VerdictTestFactory(twoPhase, _importer, TestData.ApiToken);
        using var client = factory.CreateClient();

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/recipe-verdict")
        {
            Headers = { { "X-DAO-Token", TestData.ApiToken } },
            Content = JsonContent.Create(new { url = TestData.ValidUrl }),
        };
        var resp = await client.SendAsync(req);

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var body = await ParseJsonAsync(resp);
        Assert.Equal("Green", body.GetProperty("verdict").GetString());
        Assert.True(body.GetProperty("known").GetBoolean());
        Assert.True(body.GetProperty("imported").GetBoolean());
        Assert.Equal(1, _importer.ImportCallCount);
    }

    // -----------------------------------------------------------------------
    // Cache miss → import outcomes
    // -----------------------------------------------------------------------

    [Fact]
    public async Task RecipeVerdict_ImportInvalid_Returns400_WithDetail()
    {
        _importer.SetupOutcome(ImportOutcome.Invalid("URL rejected by server"));

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/recipe-verdict")
        {
            Headers = { { "X-DAO-Token", TestData.ApiToken } },
            Content = JsonContent.Create(new { url = TestData.ValidUrl }),
        };
        var resp = await _client.SendAsync(req);

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        var body = await ParseJsonAsync(resp);
        Assert.Equal("invalid_url", body.GetProperty("error").GetString());
        Assert.Equal("URL rejected by server", body.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task RecipeVerdict_ImportFailed_Returns502_WithDetail()
    {
        _importer.SetupOutcome(ImportOutcome.Failed("Python process crashed"));

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/recipe-verdict")
        {
            Headers = { { "X-DAO-Token", TestData.ApiToken } },
            Content = JsonContent.Create(new { url = TestData.ValidUrl }),
        };
        var resp = await _client.SendAsync(req);

        Assert.Equal(HttpStatusCode.BadGateway, resp.StatusCode);
        var body = await ParseJsonAsync(resp);
        Assert.Equal("import_failed", body.GetProperty("error").GetString());
        Assert.Equal("Python process crashed", body.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task RecipeVerdict_ImportSuccessButNoRowAfterward_Returns502Inconsistent()
    {
        await using var factory = new VerdictTestFactory(new AlwaysMissingQuery(), _importer, TestData.ApiToken);
        using var client = factory.CreateClient();

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/recipe-verdict")
        {
            Headers = { { "X-DAO-Token", TestData.ApiToken } },
            Content = JsonContent.Create(new { url = TestData.ValidUrl }),
        };
        var resp = await client.SendAsync(req);

        Assert.Equal(HttpStatusCode.BadGateway, resp.StatusCode);
        var body = await ParseJsonAsync(resp);
        Assert.Equal("import_inconsistent", body.GetProperty("error").GetString());
    }

    // -----------------------------------------------------------------------
    // Verdict serialized as string name (not integer)
    // -----------------------------------------------------------------------

    [Theory]
    [InlineData(Verdict.Green, "Green")]
    [InlineData(Verdict.Yellow, "Yellow")]
    [InlineData(Verdict.Red, "Red")]
    public async Task RecipeVerdict_VerdictSerializedAsStringName(Verdict verdict, string expectedName)
    {
        _query.Setup(TestData.ValidId, TestData.MakeDetail(TestData.ValidId, verdict));

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/recipe-verdict")
        {
            Headers = { { "X-DAO-Token", TestData.ApiToken } },
            Content = JsonContent.Create(new { url = TestData.ValidUrl }),
        };
        var resp = await _client.SendAsync(req);

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var body = await ParseJsonAsync(resp);
        Assert.Equal(expectedName, body.GetProperty("verdict").GetString());
        Assert.Equal(JsonValueKind.String, body.GetProperty("verdict").ValueKind);
    }

    // -----------------------------------------------------------------------
    // Batch — empty list
    // -----------------------------------------------------------------------

    [Fact]
    public async Task Batch_EmptyList_Returns200_EmptyMap()
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/verdicts/batch")
        {
            Headers = { { "X-DAO-Token", TestData.ApiToken } },
            Content = JsonContent.Create(new { ids = Array.Empty<string>() }),
        };
        var resp = await _client.SendAsync(req);

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var body = await ParseJsonAsync(resp);
        var verdicts = body.GetProperty("verdicts");
        Assert.Equal(JsonValueKind.Object, verdicts.ValueKind);
        Assert.Empty(verdicts.EnumerateObject());
    }

    // -----------------------------------------------------------------------
    // Batch — >100 IDs
    // -----------------------------------------------------------------------

    [Fact]
    public async Task Batch_Over100Ids_Returns400()
    {
        var ids = Enumerable.Range(1, 101).Select(static i => $"chefkoch-{i}").ToArray();

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/verdicts/batch")
        {
            Headers = { { "X-DAO-Token", TestData.ApiToken } },
            Content = JsonContent.Create(new { ids }),
        };
        var resp = await _client.SendAsync(req);

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        var body = await ParseJsonAsync(resp);
        Assert.Equal("bad_request", body.GetProperty("error").GetString());
    }

    // -----------------------------------------------------------------------
    // Batch — invalid ID formats ignored
    // -----------------------------------------------------------------------

    [Fact]
    public async Task Batch_InvalidIdFormats_AreIgnored_OnlyValidKnownOnesInResult()
    {
        const string validId = "chefkoch-123";
        _query.Setup(validId, TestData.MakeDetail(validId, Verdict.Green));

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/verdicts/batch")
        {
            Headers = { { "X-DAO-Token", TestData.ApiToken } },
            Content = JsonContent.Create(new { ids = InvalidAndValidIds }),
        };
        var resp = await _client.SendAsync(req);

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var body = await ParseJsonAsync(resp);
        var verdicts = body.GetProperty("verdicts");
        Assert.True(verdicts.TryGetProperty(validId, out _));
        _ = Assert.Single(verdicts.EnumerateObject());
    }

    // -----------------------------------------------------------------------
    // Batch — known/unknown mix, importer never called
    // -----------------------------------------------------------------------

    [Fact]
    public async Task Batch_MixedKnownUnknown_OnlyKnownInMap_ImporterNeverCalled()
    {
        _query.Setup("chefkoch-100", TestData.MakeDetail("chefkoch-100", Verdict.Green));
        _query.Setup("chefkoch-200", TestData.MakeDetail("chefkoch-200", Verdict.Red));

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/verdicts/batch")
        {
            Headers = { { "X-DAO-Token", TestData.ApiToken } },
            Content = JsonContent.Create(new { ids = ThreeMixedIds }),
        };
        var resp = await _client.SendAsync(req);

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var body = await ParseJsonAsync(resp);
        var verdicts = body.GetProperty("verdicts");

        Assert.True(verdicts.TryGetProperty("chefkoch-100", out var v1));
        Assert.Equal("Green", v1.GetString());
        Assert.True(verdicts.TryGetProperty("chefkoch-200", out var v2));
        Assert.Equal("Red", v2.GetString());
        Assert.False(verdicts.TryGetProperty("chefkoch-999", out _));

        // Structural guarantee: batch route NEVER calls importer, even for unknown IDs.
        Assert.Equal(0, _importer.ImportCallCount);
    }

    [Fact]
    public async Task Batch_AllUnknown_ReturnsEmptyMap_ImporterNeverCalled()
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/verdicts/batch")
        {
            Headers = { { "X-DAO-Token", TestData.ApiToken } },
            Content = JsonContent.Create(new { ids = ThreeKnownIds }),
        };
        var resp = await _client.SendAsync(req);

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var body = await ParseJsonAsync(resp);
        Assert.Empty(body.GetProperty("verdicts").EnumerateObject());

        // Critical: batch NEVER imports.
        Assert.Equal(0, _importer.ImportCallCount);
    }
}

/// <summary>
/// API auth on the hosted instance: the Verdict API takes only <c>X-DAO-Token</c>
/// (config token or a personal token, ADR 0015); the site password is for /ops.
/// </summary>
public sealed class VerdictEndpointsSiteAuthTests
{
    private static readonly string[] OneId = ["chefkoch-1"];

    private static string Basic(string userAndPassword) =>
        "Basic " + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(userAndPassword));

    private static async Task<HttpStatusCode> PostBatchAsync(
        string apiToken, string sitePassword, string? token, string? authorization)
    {
        var query = new FakeRecipeQuery();
        query.Setup("chefkoch-1", TestData.MakeDetail("chefkoch-1", Verdict.Green));
        await using var factory = new VerdictTestFactory(query, new FakeRecipeImporter(), apiToken, sitePassword);
        using var client = factory.CreateClient();
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/verdicts/batch")
        {
            Content = JsonContent.Create(new { ids = OneId }),
        };
        if (token is not null)
        {
            req.Headers.Add("X-DAO-Token", token);
        }

        if (authorization is not null)
        {
            _ = req.Headers.TryAddWithoutValidation("Authorization", authorization);
        }

        using var resp = await client.SendAsync(req);
        return resp.StatusCode;
    }

    [Fact]
    public async Task SitePasswordDoesNotAuthorizeApi()
    {
        var status = await PostBatchAsync("tok", "geheim", token: null, Basic("dao:geheim"));
        Assert.Equal(HttpStatusCode.Unauthorized, status);
    }

    [Fact]
    public async Task WrongSitePasswordIsRejected()
    {
        var status = await PostBatchAsync("", "geheim", token: null, Basic("dao:falsch"));
        Assert.Equal(HttpStatusCode.Unauthorized, status);
    }

    [Fact]
    public async Task BasicAuthIsIgnoredWhenNoSitePasswordConfigured()
    {
        var status = await PostBatchAsync("tok", "", token: null, Basic("dao:"));
        Assert.Equal(HttpStatusCode.Unauthorized, status);
    }

    [Fact]
    public async Task WrongTokenWithCorrectSitePasswordIsRejected()
    {
        var status = await PostBatchAsync("tok", "geheim", token: "falsch", Basic("dao:geheim"));
        Assert.Equal(HttpStatusCode.Unauthorized, status);
    }

    [Fact]
    public async Task TokenStillWorksWhenSitePasswordConfigured()
    {
        var status = await PostBatchAsync("tok", "geheim", token: "tok", authorization: null);
        Assert.Equal(HttpStatusCode.OK, status);
    }

    [Fact]
    public async Task NothingConfiguredRejectsEverything()
    {
        var status = await PostBatchAsync("", "", token: "", Basic("dao:"));
        Assert.Equal(HttpStatusCode.Unauthorized, status);
    }
}
