using System.Net;
using DAOlicious.Domain;
using DAOlicious.Web.News;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>First-visit setup: card on the list while only "Standard" exists, saving names that person, then the tour.</summary>
public sealed class FirstSetupTests : IDisposable
{
    private const string Card = "class=\"news-hint setup-hint\"";
    private const string NoteSeen = $"{DisclaimerPreference.Cookie}=ok";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-setup-" + Guid.NewGuid().ToString("N"));
    private readonly ProfileStore _store;
    private readonly ProfileTestFactory _factory;
    private readonly HttpClient _client;

    public FirstSetupTests()
    {
        _store = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        _factory = new ProfileTestFactory(new FakeRecipeQuery(), _store);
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
    public void Untouched_OnlyForTheBuiltInStandard()
    {
        var standard = new PersonProfile(ProfileStore.DefaultId, ProfileStore.DefaultName, IntoleranceSettings.Default);

        Assert.True(FirstSetup.Untouched([standard]));
        Assert.False(FirstSetup.Untouched([standard with { Name = "Kim" }]));
        Assert.False(FirstSetup.Untouched([standard, new PersonProfile("x1", "Robin", IntoleranceSettings.Default)]));
        Assert.False(FirstSetup.Untouched([new PersonProfile("x1", ProfileStore.DefaultName, IntoleranceSettings.Default)]));
    }

    [Fact]
    public void Settings_TakeTheTwoSwitches_AndKeepTheStoredDetails()
    {
        var stored = IntoleranceSettings.Default with { Diet = Diet.Vegetarian, Avoid = FoodTraits.Gluten, AssumeFresh = false };

        var settings = FirstSetup.Settings(stored, histamine: false, lactose: true);

        Assert.Equal(stored with { HistamineActive = false }, settings);
    }

    [Fact]
    public void SaveIf_WritesNothing_WhenTheConditionNoLongerHolds()
    {
        Assert.Null(_store.SaveIf(_ => false, ProfileStore.DefaultId, "Kim", s => s));
        Assert.Null(_store.SaveIf(_ => true, "unknown", "Kim", s => s));
        Assert.True(FirstSetup.Untouched(_store.GetAll()));
    }

    [Fact]
    public async Task Save_KeepsDetailsSetUpUnderTheOldName()
    {
        // E.g. a passkey account picked "Standard" as "that's me" and set a diet, keeping the name.
        var stored = IntoleranceSettings.Default with { Diet = Diet.Vegan, Avoid = FoodTraits.Gluten };
        _ = _store.Save(ProfileStore.DefaultId, ProfileStore.DefaultName, stored);

        using var resp = await Post([new("name", "Kim"), new("histamine", "true"), new("returnUrl", "/")]);

        var person = Assert.Single(_store.GetAll());
        Assert.Equal("Kim", person.Name);
        Assert.Equal(stored with { LactoseActive = false }, person.Settings);
    }

    [Fact]
    public async Task Switches_StartFromTheStoredSettings()
    {
        _ = _store.Save(ProfileStore.DefaultId, ProfileStore.DefaultName, IntoleranceSettings.Default with { HistamineActive = false });

        var html = await Get("/", NoteSeen);

        Assert.DoesNotMatch("id=\"setup-histamine\"[^>]*checked", html);
        Assert.Matches("id=\"setup-lactose\"[^>]*checked", html);
    }

    [Fact]
    public async Task FirstVisit_AfterTheNote_AsksForNameAndIntolerances_BeforeTheTour()
    {
        var html = await Get("/", NoteSeen);

        Assert.Contains(Card, html, StringComparison.Ordinal);
        Assert.Contains("action=\"/einrichten\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("tour%3Dstart", html, StringComparison.Ordinal); // one card at a time
    }

    [Fact]
    public async Task BeforeTheNote_NoSetupCard()
    {
        Assert.DoesNotContain(Card, await Get("/", null), StringComparison.Ordinal);
    }

    [Fact]
    public async Task NamedPerson_NoSetupCard_TourFollows()
    {
        _ = _store.Save(ProfileStore.DefaultId, "Kim", IntoleranceSettings.Default);

        var html = await Get("/", NoteSeen);

        Assert.DoesNotContain(Card, html, StringComparison.Ordinal);
        Assert.Contains("tour%3Dstart", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Later_SetsTheCookie_AndHidesTheCard()
    {
        var resp = await _client.GetAsync(new Uri("/einrichten/spaeter?returnUrl=%2F%3Fq%3Dreis", UriKind.Relative));

        Assert.Equal("/?q=reis", resp.Headers.Location?.OriginalString);
        var cookie = Assert.Single(resp.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith($"{FirstSetup.Cookie}=spaeter", cookie, StringComparison.Ordinal);
        Assert.DoesNotContain(Card, await Get("/", $"{NoteSeen}; {FirstSetup.Cookie}=spaeter"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Later_IgnoresForeignReturnUrls()
    {
        var resp = await _client.GetAsync(new Uri("/einrichten/spaeter?returnUrl=https%3A%2F%2Fevil.example", UriKind.Relative));

        Assert.Equal("/", resp.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Save_NamesTheBuiltInPerson_WithTheSwitches()
    {
        using var resp = await Post([new("name", "  Kim "), new("lactose", "true"), new("returnUrl", "/")]);

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("/", resp.Headers.Location?.OriginalString);
        var person = Assert.Single(_store.GetAll());
        Assert.Equal(ProfileStore.DefaultId, person.Id); // groups and cookies keep pointing at it
        Assert.Equal("Kim", person.Name);
        Assert.False(person.Settings.HistamineActive);
        Assert.True(person.Settings.LactoseActive);
    }

    [Fact]
    public async Task Save_WithoutName_ChangesNothing()
    {
        using var resp = await Post([new("name", " "), new("returnUrl", "/")]);

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.True(FirstSetup.Untouched(_store.GetAll()));
    }

    [Fact]
    public async Task Save_NeverOverwritesAPersonSetUpInTheMeantime()
    {
        _ = _store.Save(ProfileStore.DefaultId, "Robin", IntoleranceSettings.Default);

        using var resp = await Post([new("name", "Kim"), new("returnUrl", "/")]);

        Assert.Equal("Robin", Assert.Single(_store.GetAll()).Name);
    }

    [Fact]
    public async Task Save_WithoutAntiforgeryToken_IsRejected()
    {
        using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["name"] = "Mallory" });
        var resp = await _client.PostAsync(new Uri("/einrichten", UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        Assert.True(FirstSetup.Untouched(_store.GetAll()));
    }

    private async Task<HttpResponseMessage> Post(KeyValuePair<string, string>[] fields)
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        using var page = new HttpRequestMessage(HttpMethod.Get, "/");
        page.Headers.Add("Cookie", NoteSeen);
        var html = await (await client.SendAsync(page)).Content.ReadAsStringAsync();
        const string marker = "name=\"__RequestVerificationToken\" value=\"";
        var start = html.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
        var token = WebUtility.HtmlDecode(html[start..html.IndexOf('"', start, StringComparison.Ordinal)]);

        using var form = new FormUrlEncodedContent([new("__RequestVerificationToken", token), .. fields]);
        return await client.PostAsync(new Uri("/einrichten", UriKind.Relative), form);
    }

    private async Task<string> Get(string url, string? cookie)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        if (cookie is not null)
        {
            req.Headers.Add("Cookie", cookie);
        }

        return await (await _client.SendAsync(req)).Content.ReadAsStringAsync();
    }
}
