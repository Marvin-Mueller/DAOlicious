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

    /// <summary>Originals next to a household's own version, by id.</summary>
    public Dictionary<string, RecipeDetail> Originals { get; } = [with(StringComparer.Ordinal)];

    /// <inheritdoc/>
    public RecipeDetail? GetOriginal(string id, ContentLanguage? language = null) => Originals.GetValueOrDefault(id) ?? GetById(id, language);

    /// <summary>When set, GetById and Query throw it (an unreadable recipe DB).</summary>
    public Exception? Failure { get; set; }

    /// <summary>Language of the last GetById call (null = none given).</summary>
    public ContentLanguage? LastLanguage { get; private set; }

    /// <summary>Languages of all GetById calls, in order.</summary>
    public List<ContentLanguage?> Languages { get; } = [];

    /// <inheritdoc/>
    public RecipeDetail? GetById(string id, ContentLanguage? language = null)
    {
        GetByIdCallCount++;
        if (Failure is { } failure)
        {
            throw failure;
        }

        LastLanguage = language;
        Languages.Add(language);
        var recipe = _db.GetValueOrDefault(id);
        return language?.Chain.Select(l => TranslatedTitles.GetValueOrDefault((id, l))).FirstOrDefault(t => t is not null) is { } title
            ? recipe! with { Title = title }
            : recipe;
    }

    /// <summary>Titles <see cref="GetById"/> gives a recipe in another language, by id and language code.</summary>
    public Dictionary<(string Id, string Language), string> TranslatedTitles { get; } = [];

    /// <inheritdoc/>
    public IReadOnlyList<RecipeListItem> Query(RecipeFilter filter) =>
        Failure is { } failure ? throw failure : [.. Items.Where(i => !(HidesRed && filter.HideRed && i.Verdict == Verdict.Red))];

    /// <summary>Whether <see cref="Query"/> leaves out red recipes when asked to.</summary>
    public bool HidesRed { get; set; }

    /// <summary>What <see cref="Query"/> returns; only <see cref="HidesRed"/> filters it (empty by default).</summary>
    public List<RecipeListItem> Items { get; } = [];

    /// <summary>What <see cref="IngredientDepartments"/> returns (empty by default); throws <see cref="Failure"/> when set.</summary>
    public Dictionary<string, string> Departments { get; } = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>What <see cref="TranslatedIngredients"/> returns.</summary>
    public Dictionary<string, IReadOnlyList<string>> Translated { get; } = [with(StringComparer.OrdinalIgnoreCase)];

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> TranslatedIngredients() => Translated;

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, string> IngredientDepartments() => Failure is { } f ? throw f : Departments;

    /// <summary>Written variants per recipe id (none by default).</summary>
    public Dictionary<string, List<StoredVariant>> WrittenVariants { get; } = [with(StringComparer.Ordinal)];

    /// <inheritdoc/>
    public IReadOnlyList<StoredVariant> Variants(string recipeId) => WrittenVariants.GetValueOrDefault(recipeId) ?? [];

    /// <summary>Recipes another household has too (none by default).</summary>
    public HashSet<string> Shared { get; } = [with(StringComparer.Ordinal)];

    /// <inheritdoc/>
    public bool IsShared(string id) => Shared.Contains(id);

    /// <summary>The household's homemade links (none by default).</summary>
    public List<StoredHomemadeLink> Links { get; } = [];

    /// <inheritdoc/>
    public IReadOnlyList<StoredHomemadeLink> HomemadeLinks() => Links;

    /// <summary>Recipe ids per ingredient key: with a line of it, and being it by title (none by default).</summary>
    public Dictionary<string, (string[] With, string[] Named)> ByIngredient { get; } = [with(StringComparer.Ordinal)];

    /// <inheritdoc/>
    public IReadOnlyList<string> RecipesWith(string ingredient) => ByIngredient.GetValueOrDefault(StoredHomemadeLink.Key(ingredient)).With ?? [];

    /// <inheritdoc/>
    public IReadOnlyList<string> RecipesNamed(string ingredient) => ByIngredient.GetValueOrDefault(StoredHomemadeLink.Key(ingredient)).Named ?? [];

    /// <summary>The ingredient names the recipes use (none by default).</summary>
    public List<string> Names { get; } = [];

    /// <inheritdoc/>
    public IReadOnlyList<string> IngredientNames(int max = 800) => [.. Names.Take(max)];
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

    /// <summary>What the ingest would store in the recipe DB.</summary>
    public Action? OnImport { get; set; }

    /// <summary>Configures the outcome returned by the next ImportAsync call.</summary>
    public void SetupOutcome(ImportOutcome outcome) => _outcome = outcome;

    /// <inheritdoc/>
    public Task<ImportOutcome> ImportAsync(
        string url, string? householdId, IProgress<ImportProgress>? progress, CancellationToken ct)
    {
        ImportCallCount++;
        OnImport?.Invoke();
        return Task.FromResult(_outcome);
    }

    /// <summary>What rating a host's list writes as <c>rated.json</c>; null = rating fails.</summary>
    public string? RatedList { get; set; }

    /// <summary>What reading a host's photo, link or whole recipe would leave in the folder besides the rating.</summary>
    public Action<string>? OnRateHostList { get; set; }

    /// <inheritdoc/>
    public async Task<ImportOutcome> RateHostListAsync(string draftFolder, CancellationToken ct)
    {
        if (RatedList is null)
        {
            return ImportOutcome.Failed("failed");
        }

        OnRateHostList?.Invoke(draftFolder);
        await File.WriteAllTextAsync(Path.Combine(draftFolder, "rated.json"), RatedList, ct).ConfigureAwait(false);
        return ImportOutcome.Success("ok");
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

    /// <summary>Days passed to <see cref="DiscoverAsync"/>, in call order.</summary>
    public List<DateOnly> DiscoverCalls { get; } = [];

    /// <inheritdoc/>
    public Task<ImportOutcome> DiscoverAsync(DateOnly day, CancellationToken ct)
    {
        DiscoverCalls.Add(day);
        return Task.FromResult(_outcome);
    }

    /// <summary>What the ingest would leave in a draft folder.</summary>
    public Action<string>? OnExtract { get; set; }

    /// <summary>Gets the draft folders and files the worker handed over.</summary>
    public List<string> DraftCalls { get; } = [];

    /// <inheritdoc/>
    public Task<ImportOutcome> ExtractDraftAsync(string draftFolder, CancellationToken ct)
    {
        DraftCalls.Add(draftFolder);
        OnExtract?.Invoke(draftFolder);
        return Task.FromResult(_outcome);
    }

    /// <summary>When set, a save runs until this task ends.</summary>
    public Task? SaveUntil { get; set; }

    /// <inheritdoc/>
    public Task<ImportOutcome> LayOutCookbookAsync(string folder, CancellationToken ct) => ExtractDraftAsync(folder, ct);

    /// <inheritdoc/>
    public async Task<ImportOutcome> SaveDraftAsync(string draftFile, string? householdId, CancellationToken ct)
    {
        DraftCalls.Add(draftFile);
        await (SaveUntil ?? Task.CompletedTask).WaitAsync(ct);
        return _outcome;
    }

    /// <summary>Barcodes passed to <see cref="ImportProductAsync"/>, in call order.</summary>
    public List<string> ProductCalls { get; } = [];

    /// <inheritdoc/>
    public Task<ImportOutcome> ImportProductAsync(string barcode, CancellationToken ct)
    {
        ProductCalls.Add(barcode);
        return Task.FromResult(_outcome);
    }

    /// <summary>Menu folders handed over, with "read:" or "rate:" in front, in call order.</summary>
    public List<string> MenuCalls { get; } = [];

    /// <inheritdoc/>
    public Task<ImportOutcome> ReadMenuAsync(string draftFolder, CancellationToken ct)
    {
        MenuCalls.Add("read:" + draftFolder);
        return Task.FromResult(_outcome);
    }

    /// <inheritdoc/>
    public Task<ImportOutcome> RateMenuAsync(string draftFolder, CancellationToken ct)
    {
        MenuCalls.Add("rate:" + draftFolder);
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

    /// <summary>Asserts the status and the <c>error</c> code of an error response.</summary>
    private static async Task AssertErrorAsync(HttpResponseMessage resp, HttpStatusCode status, string error)
    {
        Assert.Equal(status, resp.StatusCode);
        var body = await ParseJsonAsync(resp);
        Assert.Equal(error, body.GetProperty("error").GetString());
    }

    /// <summary>POSTs <paramref name="body"/> to the single verdict route, with the test token unless told otherwise.</summary>
    private static Task<HttpResponseMessage> PostVerdictAsync(HttpClient client, object body, string? token = TestData.ApiToken) =>
        PostAsync(client, "/api/recipe-verdict", body, token);

    /// <summary>POSTs <paramref name="body"/> to the batch route, with the test token unless told otherwise.</summary>
    private static Task<HttpResponseMessage> PostBatchAsync(HttpClient client, object body, string? token = TestData.ApiToken) =>
        PostAsync(client, "/api/verdicts/batch", body, token);

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string path, object body, string? token)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
        if (token is not null)
        {
            req.Headers.Add("X-DAO-Token", token);
        }

        return await client.SendAsync(req);
    }

    // -----------------------------------------------------------------------
    // Token checks — /api/recipe-verdict
    // -----------------------------------------------------------------------

    [Fact]
    public async Task RecipeVerdict_MissingToken_Returns401()
    {
        var resp = await PostVerdictAsync(_client, new { url = TestData.ValidUrl }, token: null);

        await AssertErrorAsync(resp, HttpStatusCode.Unauthorized, "unauthorized");
    }

    [Fact]
    public async Task RecipeVerdict_WrongToken_Returns401()
    {
        var resp = await PostVerdictAsync(_client, new { url = TestData.ValidUrl }, token: "wrong-token");

        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    // -----------------------------------------------------------------------
    // Token checks — /api/verdicts/batch
    // -----------------------------------------------------------------------

    [Fact]
    public async Task Batch_MissingToken_Returns401()
    {
        var resp = await PostBatchAsync(_client, new { ids = new[] { TestData.ValidId } }, token: null);

        await AssertErrorAsync(resp, HttpStatusCode.Unauthorized, "unauthorized");
    }

    [Fact]
    public async Task Batch_WrongToken_Returns401()
    {
        var resp = await PostBatchAsync(_client, new { ids = new[] { TestData.ValidId } }, token: "wrong");

        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    // -----------------------------------------------------------------------
    // URL validation
    // -----------------------------------------------------------------------

    [Fact]
    public async Task RecipeVerdict_InvalidUrl_Returns400_ImporterNotCalled()
    {
        var resp = await PostVerdictAsync(_client, new { url = "not a link" });

        await AssertErrorAsync(resp, HttpStatusCode.BadRequest, "invalid_url");
        Assert.Equal(0, _importer.ImportCallCount);
    }

    [Fact]
    public async Task RecipeVerdict_NullUrl_Returns400_ImporterNotCalled()
    {
        var resp = await PostVerdictAsync(_client, new { url = (string?)null });

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        Assert.Equal(0, _importer.ImportCallCount);
    }

    // -----------------------------------------------------------------------
    // Other recipe portals (web-<hash> IDs, same as the ingest)
    // -----------------------------------------------------------------------

    private const string PortalUrl = "https://fooby.ch/de/rezepte/21359/risotto-mit-kuerbis";

    /// <summary>Pinned by ingest/tests/fixtures/web_recipe_ids.json.</summary>
    private const string PortalId = "web-8e68742b8d816e1c";

    [Fact]
    public async Task RecipeVerdict_PortalCacheHit_FindsTheWebId_ImporterNotCalled()
    {
        _query.Setup(PortalId, TestData.MakeDetail(PortalId, Verdict.Yellow, ["Rahm (Laktose)"]));

        var resp = await PostVerdictAsync(_client, new { url = PortalUrl + "?utm_source=x#zubereitung" });

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var body = await ParseJsonAsync(resp);
        Assert.Equal(PortalId, body.GetProperty("id").GetString());
        Assert.Equal("Yellow", body.GetProperty("verdict").GetString());
        Assert.Equal(0, _importer.ImportCallCount);
    }

    [Fact]
    public async Task RecipeVerdict_PortalCacheMiss_ImportsAndReadsTheWrittenId()
    {
        const string writtenId = "web-0123456789abcdef";
        _importer.SetupOutcome(ImportOutcome.Success(DAOlicious.Web.Localization.TextRef.Raw("ok"), writtenId));
        var twoPhase = new TwoPhaseQuery(TestData.MakeDetail(writtenId, Verdict.Green));
        await using var factory = new VerdictTestFactory(twoPhase, _importer, TestData.ApiToken);
        using var client = factory.CreateClient();

        var resp = await PostVerdictAsync(client, new { url = PortalUrl });

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var body = await ParseJsonAsync(resp);
        Assert.Equal(writtenId, body.GetProperty("id").GetString());
        Assert.True(body.GetProperty("imported").GetBoolean());
        Assert.Equal(1, _importer.ImportCallCount);
    }

    [Theory]
    [InlineData("https://www.instagram.com/p/abc123/")]
    [InlineData("https://www.tiktok.com/@koch/video/123")]
    public async Task RecipeVerdict_SocialPost_Returns400_ImporterNotCalled(string url)
    {
        var resp = await PostVerdictAsync(_client, new { url });

        await AssertErrorAsync(resp, HttpStatusCode.BadRequest, "invalid_url");
        Assert.Equal(0, _importer.ImportCallCount);
    }

    [Theory]
    [InlineData("http://www.chefkoch.de/rezepte/123456/Shakshuka.html")]
    [InlineData("https://chefkoch.de/rezepte/123456/Shakshuka.html")]
    [InlineData("https://m.chefkoch.de/rezepte/123456/Shakshuka.html")]
    public async Task RecipeVerdict_NonCanonicalChefkochLink_FindsTheChefkochRow(string url)
    {
        _query.Setup("chefkoch-123456", TestData.MakeDetail("chefkoch-123456", Verdict.Green));

        var resp = await PostVerdictAsync(_client, new { url });

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Equal("chefkoch-123456", (await ParseJsonAsync(resp)).GetProperty("id").GetString());
        Assert.Equal(0, _importer.ImportCallCount);
    }

    [Fact]
    public async Task RecipeVerdict_ChefkochPageWithoutRecipe_Returns400_ImporterNotCalled()
    {
        var resp = await PostVerdictAsync(_client, new { url = "https://www.chefkoch.de/rezepte/kategorien/" });

        await AssertErrorAsync(resp, HttpStatusCode.BadRequest, "invalid_url");
        Assert.Equal(0, _importer.ImportCallCount);
    }

    [Fact]
    public async Task Batch_AcceptsWebIds()
    {
        _query.Setup(PortalId, TestData.MakeDetail(PortalId, Verdict.Green));

        var resp = await PostBatchAsync(_client, new { ids = new[] { PortalId, "web-XYZ" } });

        var verdicts = (await ParseJsonAsync(resp)).GetProperty("verdicts");
        Assert.Equal("Green", verdicts.GetProperty(PortalId).GetString());
        _ = Assert.Single(verdicts.EnumerateObject());
    }

    [Fact]
    public async Task Batch_Urls_AreKeyedByTheAddressAsSent_ImporterNeverCalled()
    {
        _query.Setup(PortalId, TestData.MakeDetail(PortalId, Verdict.Yellow));
        _query.Setup(TestData.ValidId, TestData.MakeDetail(TestData.ValidId, Verdict.Red));
        const string portalLink = "https://www.fooby.ch/de/rezepte/21359/risotto-mit-kuerbis/?utm_source=x";
        const string unknownLink = "https://fooby.ch/de/rezepte/1/unbekannt";

        var resp = await PostBatchAsync(_client,
            new { urls = new[] { portalLink, unknownLink, TestData.ValidUrl, "not a link", "" } });

        var body = await ParseJsonAsync(resp);
        var verdicts = body.GetProperty("verdicts");
        Assert.Equal("Yellow", verdicts.GetProperty(portalLink).GetString());
        Assert.Equal(PortalId, body.GetProperty("urlIds").GetProperty(portalLink).GetString());
        Assert.Equal("Red", verdicts.GetProperty(TestData.ValidUrl).GetString());
        Assert.Equal(2, verdicts.EnumerateObject().Count());
        Assert.Equal(0, _importer.ImportCallCount);
    }

    [Fact]
    public async Task Batch_ChefkochUrlInAnyForm_FindsTheChefkochRecipe()
    {
        // Same rule as /api/recipe-verdict: http, no www or the mobile site never become a web- ID.
        _query.Setup(TestData.ValidId, TestData.MakeDetail(TestData.ValidId, Verdict.Yellow));
        const string mobile = "http://m.chefkoch.de/rezepte/4432551781096876/Shakshuka.html";

        var body = await ParseJsonAsync(await PostBatchAsync(_client, new { urls = new[] { mobile } }));

        Assert.Equal("Yellow", body.GetProperty("verdicts").GetProperty(mobile).GetString());
        Assert.Equal(TestData.ValidId, body.GetProperty("urlIds").GetProperty(mobile).GetString());
    }

    [Fact]
    public async Task Batch_IdsAndUrlsTogether_OverTheCap_Returns400()
    {
        var ids = Enumerable.Range(0, 60).Select(i => $"chefkoch-{i}").ToArray();
        var urls = Enumerable.Range(0, 41).Select(i => $"https://fooby.ch/de/rezepte/{i}/x").ToArray();

        var resp = await PostBatchAsync(_client, new { ids, urls });

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [Fact]
    public async Task Batch_OverlongUrl_IsSkipped()
    {
        var longLink = PortalUrl + "?q=" + new string('a', 2100);
        _query.Setup(WebRecipeIdOf(longLink), TestData.MakeDetail(PortalId, Verdict.Green));

        var resp = await PostBatchAsync(_client, new { urls = new[] { longLink } });

        Assert.Empty((await ParseJsonAsync(resp)).GetProperty("verdicts").EnumerateObject());
    }

    private static string WebRecipeIdOf(string address) =>
        DAOlicious.Web.Import.WebRecipeId.RecipeIdFor(address)!;

    // -----------------------------------------------------------------------
    // Cache hit — no import
    // -----------------------------------------------------------------------

    [Fact]
    public async Task RecipeVerdict_CacheHit_Returns200_KnownTrue_ImportedFalse_ImporterNotCalled()
    {
        _query.Setup(TestData.ValidId,
            TestData.MakeDetail(TestData.ValidId, Verdict.Yellow, ["Tomate (Histamin)", "Sahne (Laktose)"]));

        var resp = await PostVerdictAsync(_client, new { url = TestData.ValidUrl });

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

        var resp = await PostVerdictAsync(_client, new { url = TestData.ValidUrl });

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

        var resp = await PostVerdictAsync(client, new { url = TestData.ValidUrl });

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

        var resp = await PostVerdictAsync(_client, new { url = TestData.ValidUrl });

        await AssertErrorAsync(resp, HttpStatusCode.BadRequest, "invalid_url");
        Assert.Equal("URL rejected by server", (await ParseJsonAsync(resp)).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task RecipeVerdict_ImportFailed_Returns502_WithDetail()
    {
        _importer.SetupOutcome(ImportOutcome.Failed("Python process crashed"));

        var resp = await PostVerdictAsync(_client, new { url = TestData.ValidUrl });

        await AssertErrorAsync(resp, HttpStatusCode.BadGateway, "import_failed");
        Assert.Equal("Python process crashed", (await ParseJsonAsync(resp)).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task RecipeVerdict_ImportSuccessButNoRowAfterward_Returns502Inconsistent()
    {
        await using var factory = new VerdictTestFactory(new AlwaysMissingQuery(), _importer, TestData.ApiToken);
        using var client = factory.CreateClient();

        var resp = await PostVerdictAsync(client, new { url = TestData.ValidUrl });

        await AssertErrorAsync(resp, HttpStatusCode.BadGateway, "import_inconsistent");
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

        var resp = await PostVerdictAsync(_client, new { url = TestData.ValidUrl });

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
        var resp = await PostBatchAsync(_client, new { ids = Array.Empty<string>() });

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

        var resp = await PostBatchAsync(_client, new { ids });

        await AssertErrorAsync(resp, HttpStatusCode.BadRequest, "bad_request");
    }

    // -----------------------------------------------------------------------
    // Batch — invalid ID formats ignored
    // -----------------------------------------------------------------------

    [Fact]
    public async Task Batch_InvalidIdFormats_AreIgnored_OnlyValidKnownOnesInResult()
    {
        const string validId = "chefkoch-123";
        _query.Setup(validId, TestData.MakeDetail(validId, Verdict.Green));

        var resp = await PostBatchAsync(_client, new { ids = InvalidAndValidIds });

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

        var resp = await PostBatchAsync(_client, new { ids = ThreeMixedIds });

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
        var resp = await PostBatchAsync(_client, new { ids = ThreeKnownIds });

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
