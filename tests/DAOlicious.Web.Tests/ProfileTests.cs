using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Import;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>Unit tests for the JSON-file profile store and the audience resolution.</summary>
public sealed class ProfileStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-profiles-" + Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(_dir, "profiles.json");

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void MissingFile_YieldsSingleStandardProfile()
    {
        var store = new ProfileStore(FilePath);

        var profile = Assert.Single(store.GetAll());
        Assert.Equal(ProfileStore.DefaultId, profile.Id);
        Assert.Equal(IntoleranceSettings.Default, profile.Settings);
    }

    [Fact]
    public void Save_CreatesAndUpdates_AndPersists()
    {
        var store = new ProfileStore(FilePath);
        var lactoseOnly = new IntoleranceSettings(false, true, true);

        var created = store.Save(null, "  Partner  ", lactoseOnly);
        _ = store.Save(ProfileStore.DefaultId, "Marvin", IntoleranceSettings.Default);

        var reloaded = new ProfileStore(FilePath).GetAll();
        Assert.Equal(["Marvin", "Partner"], reloaded.Select(p => p.Name));
        Assert.Equal(lactoseOnly, reloaded.Single(p => p.Id == created.Id).Settings);
    }

    [Fact]
    public void Delete_RefusesLastProfile()
    {
        var store = new ProfileStore(FilePath);
        Assert.False(store.Delete(ProfileStore.DefaultId));

        var other = store.Save(null, "Zweite Person", IntoleranceSettings.Default);
        Assert.True(store.Delete(other.Id));
        _ = Assert.Single(store.GetAll());
    }

    [Fact]
    public void CorruptFile_FallsBackToStandard()
    {
        _ = Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, "{ kaputt");

        _ = Assert.Single(new ProfileStore(FilePath).GetAll());
        Assert.True(File.Exists(FilePath + ".defekt"), "unreadable file must be kept as backup");
    }

    [Fact]
    public void Resolve_SingleProfile_IsThatPerson_TwoProfiles_DefaultsToEveryone()
    {
        var store = new ProfileStore(FilePath);
        var audiences = AudienceTestData.Resolver(store, new GroupStore(Path.Combine(_dir, "groups.json")));
        Assert.Equal(AudienceResolver.AllKey, audiences.Resolve((string?)null).Key);
        _ = Assert.Single(audiences.Resolve((string?)null).People);

        var partner = store.Save(null, "Partner", new IntoleranceSettings(false, true, true));

        var all = audiences.Resolve((string?)null);
        Assert.Equal(AudienceResolver.AllKey, all.Key);
        Assert.Equal("Alle zusammen", all.Label.ToString());
        Assert.Equal(2, all.Settings.Count);

        var single = audiences.Resolve(partner.Id);
        Assert.Equal("Partner", single.Label.ToString());
        _ = Assert.Single(single.Settings);
    }
}

/// <summary>Host with fakes and a temporary profiles file.</summary>
internal sealed class ProfileTestFactory(IRecipeQuery query, ProfileStore store)
    : WebApplicationFactory<Program>
{
    /// <inheritdoc/>
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _ = builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Daolicious:Api:Token"] = TestData.ApiToken,
                ["Daolicious:DbPath"] = ":memory:",
            }));

        _ = builder.ConfigureServices(services =>
        {
            _ = services.RemoveAll<IRecipeQuery>();
            _ = services.RemoveAll<IRecipeImporter>();
            _ = services.RemoveAll<ProfileStore>();
            _ = services.RemoveAll<GroupStore>();
            _ = services.AddSingleton(query);
            _ = services.AddSingleton(new GroupStore(
                Path.Combine(Path.GetDirectoryName(store.FilePath)!, "groups.json")));
            _ = services.AddScoped<IRecipeImporter>(_ => new FakeRecipeImporter());
            _ = services.AddSingleton(store);
        });
    }
}

/// <summary>Integration tests: profile switcher endpoint, form protection, per-person API verdicts.</summary>
public sealed class ProfileEndpointsTests : IDisposable
{
    private static readonly string[] ShakshukaIds = [TestData.ValidId];

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-profiles-" + Guid.NewGuid().ToString("N"));
    private readonly FakeRecipeQuery _query = new();
    private readonly ProfileStore _store;
    private readonly PersonProfile _lactoseOnly;
    private readonly ProfileTestFactory _factory;
    private readonly HttpClient _client;

    public ProfileEndpointsTests()
    {
        _store = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        _lactoseOnly = _store.Save(null, "Nur Laktose", new IntoleranceSettings(false, true, true));
        // Shakshuka: defining tomato (histamine) => Red for the standard profile.
        _query.Setup(TestData.ValidId, TestData.MakeDetail(TestData.ValidId, Verdict.Red, ["Tomate"]));
        _factory = new ProfileTestFactory(_query, _store);
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public async Task Choose_SetsCookie_AndRedirectsBack()
    {
        var resp = await _client.GetAsync(new Uri($"/profil/waehlen?id={_lactoseOnly.Id}&returnUrl=%2Frecipe%2Fx%3Fa%3D1", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("/recipe/x?a=1", resp.Headers.Location?.OriginalString);
        var cookie = Assert.Single(resp.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith($"{AudienceResolver.CookieName}={_lactoseOnly.Id}", cookie, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("%2F%2Fevil.example")]
    [InlineData("https%3A%2F%2Fevil.example")]
    [InlineData("%2F%5Cevil.example")]
    public async Task Choose_RejectsForeignReturnUrl(string returnUrl)
    {
        var resp = await _client.GetAsync(new Uri($"/profil/waehlen?id=alle&returnUrl={returnUrl}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("/", resp.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task SaveProfile_WithoutAntiforgeryToken_IsRejected()
    {
        using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["name"] = "Hacker" });
        var resp = await _client.PostAsync(new Uri("/profile/speichern", UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        Assert.DoesNotContain(_store.GetAll(), p => p.Name == "Hacker");
    }

    [Fact]
    public async Task SaveProfile_StoresDietAllergiesAndRennet()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        var html = await client.GetStringAsync(new Uri("/profile/person/neu", UriKind.Relative));
        const string marker = "name=\"__RequestVerificationToken\" value=\"";
        var start = html.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
        var token = html[start..html.IndexOf('"', start, StringComparison.Ordinal)];

        using var form = new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", token),
            new("id", ""),
            new("name", "Mia"),
            new("diet", "Vegetarian"),
            new("avoid", "Gluten"),
            new("avoid", "Sesame"),
            new("avoid", "Fructose"),
            new("avoid", "Unicorn"),
            new("allowRennet", "true"),
        ]);
        using var resp = await client.PostAsync(new Uri("/profile/speichern", UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        var mia = Assert.Single(_store.GetAll(), p => p.Name == "Mia").Settings;
        Assert.Equal(Diet.Vegetarian, mia.Diet);
        Assert.Equal(FoodTraits.Gluten | FoodTraits.Sesame | FoodTraits.Fructose, mia.Avoid);
        Assert.True(mia.AllowAnimalRennet);
        Assert.False(mia.EffectiveAvoid.HasFlag(FoodTraits.AnimalRennet));
        Assert.True(mia.EffectiveAvoid.HasFlag(FoodTraits.Meat));
        Assert.Contains("\"Vegetarian\"", await File.ReadAllTextAsync(Path.Combine(_dir, "profiles.json")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SaveProfile_Vegan_DropsHiddenRennetSwitch_AndDietOnlyTraits()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        var html = await client.GetStringAsync(new Uri("/profile/person/neu", UriKind.Relative));
        const string marker = "name=\"__RequestVerificationToken\" value=\"";
        var start = html.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
        var token = html[start..html.IndexOf('"', start, StringComparison.Ordinal)];

        using var form = new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", token),
            new("id", ""),
            new("name", "Vero"),
            new("diet", "Vegan"),
            new("avoid", "Gluten"),
            new("avoid", "Meat"),
            new("avoid", "AnimalRennet"),
            new("allowRennet", "true"),
        ]);
        using var resp = await client.PostAsync(new Uri("/profile/speichern", UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        var vero = Assert.Single(_store.GetAll(), p => p.Name == "Vero").Settings;
        Assert.False(vero.AllowAnimalRennet);
        Assert.Equal(FoodTraits.Gluten, vero.Avoid);
        Assert.True(vero.EffectiveAvoid.HasFlag(FoodTraits.AnimalRennet));
    }

    [Fact]
    public void Store_ReadsOlderFiles_WithoutDietFields()
    {
        var path = Path.Combine(_dir, "old-profiles.json");
        File.WriteAllText(path, """[ { "id": "a", "name": "Alt", "settings": { "histamineActive": true, "lactoseActive": false, "assumeFresh": true } } ]""");

        var old = Assert.Single(new ProfileStore(path).GetAll()).Settings;

        Assert.Equal(Diet.Omnivore, old.Diet);
        Assert.Equal(FoodTraits.None, old.Avoid);
        Assert.True(old.HistamineActive);
    }

    [Fact]
    public async Task PersonPage_OffersDietAndAllergyChoices()
    {
        var html = await _client.GetStringAsync(new Uri("/profile/person/neu", UriKind.Relative));

        Assert.Contains("name=\"diet\" value=\"Vegan\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"avoid\" value=\"Gluten\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"avoid\" value=\"Lupin\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"avoid\" value=\"Fructose\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"avoid\" value=\"Sorbitol\"", html, StringComparison.Ordinal);
        Assert.Contains("Milcheiweiß", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DeletingAPerson_UnlinksTheirAccount_SoItsAccessStaysOnTheOverview()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        var html = await client.GetStringAsync(new Uri("/profile/person/neu", UriKind.Relative));
        const string marker = "name=\"__RequestVerificationToken\" value=\"";
        var start = html.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
        var token = html[start..html.IndexOf('"', start, StringComparison.Ordinal)];
        var accounts = _factory.Services.GetRequiredService<AccountStore>();
        var gone = _store.Save(null, "Weg", new IntoleranceSettings(true, false, true));
        Assert.True(accounts.TryCreate(LinkedAccount("acc-weg", null)));
        accounts.SetPerson("acc-weg", gone.Id);
        Assert.Equal(gone.Id, AccountEndpoints.KnownPerson(accounts.Find("acc-weg"), _store));

        using var form = new FormUrlEncodedContent([new("__RequestVerificationToken", token), new("id", gone.Id)]);
        using var resp = await client.PostAsync(new Uri("/profile/loeschen", UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Null(accounts.Find("acc-weg")?.ProfileId);
        _ = accounts.Delete("acc-weg");
    }

    [Fact]
    public void KnownPerson_IgnoresALinkToAPersonThatIsGone()
    {
        Assert.Null(AccountEndpoints.KnownPerson(LinkedAccount("a", "not-there"), _store));
        Assert.Equal(_lactoseOnly.Id, AccountEndpoints.KnownPerson(LinkedAccount("b", _lactoseOnly.Id), _store));
    }

    private static Account LinkedAccount(string id, string? profileId) =>
        new() { Id = id, Name = id, SecurityStamp = "s", CreatedAt = DateTimeOffset.UnixEpoch, ProfileId = profileId };

    [Fact]
    public async Task SaveProfile_HouseholdSwitch_MovesThePersonBetweenHouseholdAndOthers()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        var html = await client.GetStringAsync(new Uri("/profile/person/neu", UriKind.Relative));
        Assert.Contains("name=\"household\"", html, StringComparison.Ordinal);
        const string marker = "name=\"__RequestVerificationToken\" value=\"";
        var start = html.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
        var token = html[start..html.IndexOf('"', start, StringComparison.Ordinal)];
        var groups = _factory.Services.GetRequiredService<GroupStore>();

        async Task Save(string id, bool household)
        {
            List<KeyValuePair<string, string>> fields =
                [new("__RequestVerificationToken", token), new("id", id), new("name", "Kim"), new("householdShown", "true")];
            if (household)
            {
                fields.Add(new("household", "true"));
            }

            using var form = new FormUrlEncodedContent(fields);
            using var resp = await client.PostAsync(new Uri("/profile/speichern", UriKind.Relative), form);
            Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        }

        await Save("", household: false);
        var kim = Assert.Single(_store.GetAll(), p => p.Name == "Kim");
        Assert.False(groups.InHousehold(kim.Id));
        Assert.True(groups.InHousehold(_lactoseOnly.Id));
        var overview = await client.GetStringAsync(new Uri("/profile", UriKind.Relative));
        var others = overview[overview.IndexOf("id=\"weitere\"", StringComparison.Ordinal)..];
        Assert.Contains($"href=\"/profile/person/{kim.Id}\"", others, StringComparison.Ordinal);

        await Save(kim.Id, household: true);
        Assert.True(groups.InHousehold(kim.Id));
        Assert.DoesNotContain("id=\"weitere\"", await client.GetStringAsync(new Uri("/profile", UriKind.Relative)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ProfilePage_ListsProfiles_AsRowsToTheirOwnPage()
    {
        var html = await _client.GetStringAsync(new Uri("/profile", UriKind.Relative));
        var person = _store.GetAll().First(p => p.Name == "Nur Laktose");

        Assert.Contains("Nur Laktose", html, StringComparison.Ordinal);
        Assert.Contains($"href=\"/profile/person/{person.Id}\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/profile/person/neu\"", html, StringComparison.Ordinal);
        // The overview holds no person form any more: each person has their own page.
        Assert.DoesNotContain("name=\"diet\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PersonPage_ShowsThePerson_AndUnknownIdsSayNotFound()
    {
        var person = _store.GetAll().First(p => p.Name == "Nur Laktose");

        var html = await _client.GetStringAsync(new Uri($"/profile/person/{person.Id}", UriKind.Relative));
        Assert.Contains($"name=\"id\" value=\"{person.Id}\"", html, StringComparison.Ordinal);
        Assert.Contains("__RequestVerificationToken", html, StringComparison.Ordinal);

        var missing = await _client.GetStringAsync(new Uri("/profile/person/gibtsnicht", UriKind.Relative));
        Assert.DoesNotContain("action=\"/profile/speichern\"", missing, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, "Red")]            // everyone together => strictest
    [InlineData("standard", "Red")]
    [InlineData("LACTOSE", "Green")]     // placeholder replaced with the lactose-only id
    public async Task Batch_EvaluatesPerProfile(string? profile, string expected)
    {
        var query = profile switch
        {
            null => "",
            "LACTOSE" => $"?profile={_lactoseOnly.Id}",
            _ => $"?profile={profile}",
        };
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/verdicts/batch" + query)
        {
            Headers = { { "X-DAO-Token", TestData.ApiToken } },
            Content = JsonContent.Create(new { ids = ShakshukaIds }),
        };

        var resp = await _client.SendAsync(req);

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var body = JsonSerializer.Deserialize<JsonElement>(await resp.Content.ReadAsStringAsync());
        Assert.Equal(expected, body.GetProperty("verdicts").GetProperty(TestData.ValidId).GetString());
    }

    [Fact]
    public async Task HomePage_UsesCookieProfile()
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, "/");
        req.Headers.Add("Cookie", $"{AudienceResolver.CookieName}={_lactoseOnly.Id}");

        var html = await (await _client.SendAsync(req)).Content.ReadAsStringAsync();

        Assert.Matches(@"aria-pressed=""true""[^>]*>\s*<svg[\s\S]*?</svg>\s*Nur Laktose", html);
        Assert.DoesNotMatch(@"aria-pressed=""true""[^>]*>\s*<svg[\s\S]*?</svg>\s*Standard", html);
    }
}
