using System.Net;
using System.Text.RegularExpressions;
using DAOlicious.Domain;
using DAOlicious.Web.EatingOut;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>The restaurants half of "Auswärts essen" over HTTP.</summary>
public sealed class RestaurantEndpointTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("dao-restaurant-web-").FullName;
    private readonly ProfileStore _people;
    private readonly RestaurantStore _restaurants;
    private readonly MenuStore _menus;
    private readonly Factory _factory;
    private readonly HttpClient _client;
    private readonly PersonProfile _robin;

    public RestaurantEndpointTests()
    {
        _people = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        _ = _people.Save(ProfileStore.DefaultId, "Luca", IntoleranceSettings.Default);
        _robin = _people.Save(null, "Robin", new IntoleranceSettings(false, true, true));
        _restaurants = new RestaurantStore(new HouseholdFolder(_dir));
        _menus = new MenuStore(Path.Combine(_dir, MenuStore.FileName));
        _factory = new Factory(_people, _restaurants, _menus);
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        Directory.Delete(_dir, recursive: true);
    }

    private Task<HttpResponseMessage> PostAsync(string action, Dictionary<string, string> fields) =>
        _client.PostFormAsync(RestaurantEndpoints.PagePath, action, fields);

    private async Task<string> PageAsync(string path) =>
        WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(path, UriKind.Relative)));

    [Fact]
    public async Task List_Empty_ShowsTheEmptyStateAndTheSecondSegment()
    {
        var html = await PageAsync(RestaurantEndpoints.PagePath);

        Assert.Contains("Noch keine Restaurants", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/eating-out/restaurants\" class=\"segmented__item\" aria-current=\"page\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"segmented__item\" href=\"/eating-out/menu\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task KeptMenus_AreFoldedHere_AndAMenuLeadsToTheCardInItsLanguage()
    {
        Assert.DoesNotContain("Letzte Speisekarten", await PageAsync(RestaurantEndpoints.PagePath), StringComparison.Ordinal); // no Claude key, no menu
        _ = _menus.Add("m1", "it", """{"v": 1, "dishes": [{"name": "Risotto", "lines": [], "flags": []}]}""", DateTimeOffset.UtcNow);

        var list = await PageAsync(RestaurantEndpoints.PagePath);
        Assert.Contains("Letzte Speisekarten", list, StringComparison.Ordinal);
        Assert.Contains("href=\"/eating-out/menu?menu=m1\"", list, StringComparison.Ordinal);
        var menu = await PageAsync("/eating-out/menu?menu=m1");
        Assert.Contains("href=\"/eating-out?language=it\"", menu, StringComparison.Ordinal);
        Assert.Contains("href=\"/eating-out/restaurants\" class=\"back-link\"", menu, StringComparison.Ordinal);

        var removed = await PostAsync("/eating-out/menu/delete", new() { ["id"] = "m1" });
        Assert.Equal("/eating-out/restaurants?deleted-menu=m1", removed.Headers.Location?.OriginalString);
        Assert.Contains("Speisekarte gelöscht.", await PageAsync(removed.Headers.Location!.OriginalString), StringComparison.Ordinal);
        var restored = await PostAsync("/eating-out/menu/restore", new() { ["id"] = "m1" });
        Assert.Equal("/eating-out/menu?menu=m1", restored.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Add_Visit_Answer_ShowsNotToleratedFirst()
    {
        var added = await PostAsync(RestaurantEndpoints.PagePath + "/new", new() { ["name"] = "Da Mario", ["place"] = "Zürich" });
        var place = Assert.Single(_restaurants.All());
        Assert.Equal(RestaurantEndpoints.PathOf(place.Id), added.Headers.Location?.OriginalString);

        var visit = await PostAsync($"{RestaurantEndpoints.PathOf(place.Id)}/visit", new()
        {
            ["on"] = "2026-11-28",
            [RestaurantEndpoints.DishField + ProfileStore.DefaultId] = "Risotto",
            [RestaurantEndpoints.DishField + _robin.Id] = "Fischsuppe",
            [RestaurantEndpoints.DishField + "stranger"] = "Pizza",
        });
        Assert.Equal(HttpStatusCode.Redirect, visit.StatusCode);
        var stored = Assert.Single(_restaurants.Find(place.Id)!.Visits);
        Assert.Equal(new DateOnly(2026, 11, 28), stored.On);
        Assert.DoesNotContain(stored.Orders, o => o.PersonId == "stranger");

        _ = await PostAsync($"{RestaurantEndpoints.PathOf(place.Id)}/tolerated", new() { ["visitId"] = stored.Id, ["personId"] = _robin.Id, ["tolerated"] = "false" });
        _ = await PostAsync($"{RestaurantEndpoints.PathOf(place.Id)}/tolerated", new() { ["visitId"] = stored.Id, ["personId"] = ProfileStore.DefaultId, ["tolerated"] = "true" });

        var answers = _restaurants.Find(place.Id)!.Visits[0].Orders.ToDictionary(o => o.PersonId, o => o.Tolerated);
        Assert.Equal(false, answers[_robin.Id]);
        Assert.Equal(true, answers[ProfileStore.DefaultId]);
        var list = await PageAsync(RestaurantEndpoints.PagePath);
        Assert.Contains("1 nicht vertragen", list, StringComparison.Ordinal);
        var detail = await PageAsync(RestaurantEndpoints.PathOf(place.Id));
        Assert.Contains("Fischsuppe", detail, StringComparison.Ordinal);
        Assert.Contains("Nur für euren Haushalt.", detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Visit_WithoutDishes_IsRefused()
    {
        var place = _restaurants.Add("Da Mario", null)!;

        var resp = await PostAsync($"{RestaurantEndpoints.PathOf(place.Id)}/visit", new() { [RestaurantEndpoints.DishField + _robin.Id] = " " });

        Assert.Equal($"{RestaurantEndpoints.PathOf(place.Id)}?problem=leer", resp.Headers.Location?.OriginalString);
        Assert.Empty(_restaurants.Find(place.Id)!.Visits);
    }

    [Fact]
    public async Task Delete_ThenUndo_PutsItBack()
    {
        var place = _restaurants.Add("Da Mario", null)!;

        var deleted = await PostAsync(RestaurantEndpoints.PagePath + "/delete", new() { ["id"] = place.Id });
        Assert.Empty(_restaurants.All());
        Assert.Contains("Restaurant gelöscht", await PageAsync(deleted.Headers.Location!.OriginalString), StringComparison.Ordinal);

        _ = await PostAsync(RestaurantEndpoints.PagePath + "/restore", new() { ["id"] = place.Id });
        Assert.NotNull(_restaurants.Find(place.Id));
    }

    [Fact]
    public async Task Post_WithoutAntiforgery_IsRefused()
    {
        using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["name"] = "Da Mario" });

        var resp = await _client.PostAsync(new Uri(RestaurantEndpoints.PagePath + "/new", UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        Assert.Empty(_restaurants.All());
    }

    [Fact]
    public async Task Detail_UnknownRestaurant_IsNotFound()
    {
        var resp = await _client.GetAsync(new Uri(RestaurantEndpoints.PathOf("nope"), UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
    }

    [Fact]
    public async Task Menu_LinkedToARestaurant_ShowsLastTimeUnderTheSameDish()
    {
        var place = _restaurants.Add("Da Mario", null)!;
        var visit = _restaurants.AddVisit(place.Id, new DateOnly(2026, 11, 28), [(_robin.Id, "risotto ai funghi"), (ProfileStore.DefaultId, "Tiramisu")])!;
        _ = _restaurants.Answer(place.Id, visit.Id, _robin.Id, false);
        _ = _menus.Add("m1", "it", """{"v": 1, "dishes": [{"name": "Risotto ai Funghi", "lines": [], "flags": []}, {"name": "Tiramisù", "lines": [], "flags": []}]}""", DateTimeOffset.UtcNow);
        Assert.DoesNotContain("Letztes Mal", await PageAsync("/eating-out/menu?menu=m1"), StringComparison.Ordinal);

        var linked = await PostAsync("/eating-out/menu/restaurant", new() { ["id"] = "m1", ["restaurant"] = place.Id });

        Assert.Equal("/eating-out/menu?menu=m1", linked.Headers.Location?.OriginalString);
        Assert.Equal(place.Id, _menus.Find("m1")!.RestaurantId);
        _ = await _client.GetAsync(new Uri($"/profile/choose?id={AudienceResolver.AllKey}", UriKind.Relative));
        var html = await PageAsync("/eating-out/menu?menu=m1");
        Assert.Contains("Letztes Mal: Robin nicht vertragen", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Letztes Mal: Luca", html, StringComparison.Ordinal);

        _ = await PostAsync("/eating-out/menu/restaurant", new() { ["id"] = "m1", ["restaurant"] = "" });
        Assert.Null(_menus.Find("m1")!.RestaurantId);
    }

    private sealed class Factory(ProfileStore people, RestaurantStore restaurants, MenuStore menus) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            _ = builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?> { ["Daolicious:DbPath"] = ":memory:" }));

            _ = builder.ConfigureServices(services =>
            {
                _ = services.RemoveAll<IRecipeImporter>();
                _ = services.RemoveAll<ProfileStore>();
                _ = services.RemoveAll<GroupStore>();
                _ = services.RemoveAll<RestaurantStore>();
                _ = services.RemoveAll<MenuStore>();
                _ = services.AddSingleton(menus);
                _ = services.AddSingleton(people);
                _ = services.AddSingleton(new GroupStore(Path.Combine(Path.GetDirectoryName(people.FilePath)!, "groups.json")));
                _ = services.AddSingleton(restaurants);
                _ = services.AddScoped<IRecipeImporter>(_ => new FakeRecipeImporter());
            });
        }
    }
}
