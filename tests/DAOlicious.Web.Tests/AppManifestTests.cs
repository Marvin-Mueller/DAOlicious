using System.Net;
using System.Text.Json;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Pwa;

namespace DAOlicious.Web.Tests;

/// <summary>Web app manifest: install data unchanged, shortcuts on the app icon in the reader's language.</summary>
public sealed class AppManifestTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-manifest-" + Guid.NewGuid().ToString("N"));
    private readonly ProfileTestFactory _factory;
    private readonly HttpClient _client;

    public AppManifestTests()
    {
        _factory = new ProfileTestFactory(new FakeRecipeQuery(), new ProfileStore(Path.Combine(_dir, "profiles.json")));
        _client = _factory.CreateClient();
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

    [Theory]
    [InlineData(null, "de-DE", "de", "Einkaufsliste", "Wochenplan", "Rezept importieren", "Tagebuch", "Produkt prüfen", "Auswärts essen")]
    [InlineData("en", "de-DE", "en", "Shopping list", "Week plan", "Import recipe", "Diary", "Check a product", "Eating out")]
    [InlineData(null, "es-ES", "es", "Lista de la compra", "Plan semanal", "Importar receta", "Diario", "Comprobar un producto", "Comer fuera")]
    [InlineData("gsw-zh", "en", "gsw-CH", "Iichaufsliste", "Wuchenplan", "Rezäpt importiere", "Tagebuech", "Produkt prüefe", "Uswärts ässe")]
    public async Task Shortcuts_FollowTheUiLanguage(string? cookie, string acceptLanguage, string lang, params string[] names)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, AppManifest.Path);
        req.Headers.AcceptLanguage.ParseAdd(acceptLanguage);
        if (cookie is not null)
        {
            req.Headers.Add("Cookie", $"{LanguagePreference.CookieName}={cookie}");
        }

        using var resp = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Equal("application/manifest+json", resp.Content.Headers.ContentType?.MediaType);

        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
        var root = doc.RootElement;
        Assert.Equal(lang, root.GetProperty("lang").GetString());
        var shortcuts = root.GetProperty("shortcuts").EnumerateArray().ToList();
        Assert.Equal(names, shortcuts.Select(s => s.GetProperty("name").GetString()));
        Assert.Equal(["/einkauf", "/woche", "/import", "/tagebuch", "/einkauf?scan=1", "/auswaerts"], shortcuts.Select(s => s.GetProperty("url").GetString()));
    }

    [Fact]
    public async Task InstallData_StaysTheSame()
    {
        using var doc = JsonDocument.Parse(await _client.GetStringAsync(new Uri(AppManifest.Path, UriKind.Relative)));
        var root = doc.RootElement;

        Assert.Equal("/", root.GetProperty("id").GetString());
        Assert.Equal("standalone", root.GetProperty("display").GetString());
        Assert.Equal(3, root.GetProperty("icons").GetArrayLength());
        Assert.Equal("/teilen", root.GetProperty("share_target").GetProperty("action").GetString());
        Assert.Equal("files", root.GetProperty("share_target").GetProperty("params").GetProperty("files")[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task Description_SaysWhatTheAppIs_InTheUiLanguage()
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, AppManifest.Path);
        req.Headers.Add("Cookie", $"{LanguagePreference.CookieName}=en");

        using var resp = await _client.SendAsync(req);
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());

        Assert.StartsWith("Recipes, week plan and shopping list", doc.RootElement.GetProperty("description").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task EveryShortcut_OpensAPage()
    {
        foreach (var (url, _) in AppManifest.Shortcuts)
        {
            using var resp = await _client.GetAsync(new Uri(url, UriKind.Relative));
            Assert.True(resp.StatusCode == HttpStatusCode.OK, $"{url} answered {(int)resp.StatusCode}");
        }
    }

    [Fact]
    public void EveryLanguage_HasTheShortcutTexts()
    {
        foreach (var language in UiLanguage.All)
        {
            var json = AppManifest.For(language);
            Assert.DoesNotContain("Shopping.Title", json, StringComparison.Ordinal);
            Assert.DoesNotContain("Plan.Title", json, StringComparison.Ordinal);
            Assert.DoesNotContain("Import.Title", json, StringComparison.Ordinal);
        }
    }
}
