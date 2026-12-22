using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Api;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>The native app's API: device tokens, sign-in and the read routes.</summary>
public sealed class AppApiTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-appapi-" + Guid.NewGuid().ToString("N"));
    private readonly ManualTimeProvider _time = new();
    private readonly FakeRecipeQuery _query = new();

    public AppApiTests()
    {
        _ = Directory.CreateDirectory(_dir);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    private static Account NewAccount(string id, string name) =>
        new() { Id = id, Name = name, SecurityStamp = "s1", CreatedAt = DateTimeOffset.UnixEpoch };

    private AccountStore NewStore() => new(Path.Combine(_dir, AccountStore.FileName), _time);

    [Fact]
    public void DeviceTokensAreStoredAsHashAndWorkSideBySide()
    {
        var store = NewStore();
        Assert.True(store.TryCreate(NewAccount("a1", "Alex")));
        Assert.Null(store.CreateDeviceToken("missing", "iPhone"));

        var (phone, phoneDevice) = store.CreateDeviceToken("a1", "iPhone")!.Value;
        var (tablet, _) = store.CreateDeviceToken("a1", "iPad")!.Value;
        Assert.StartsWith(AccountStore.AppTokenPrefix, phone, StringComparison.Ordinal);
        Assert.DoesNotContain(phone, File.ReadAllText(store.FilePath), StringComparison.Ordinal);
        Assert.Equal("iPhone", store.FindByDeviceToken(phone)?.Device.Name);
        Assert.Equal("a1", store.FindByDeviceToken(tablet)?.Account.Id);

        store.RevokeDevice("a1", phoneDevice.Id);
        Assert.Null(store.FindByDeviceToken(phone));
        _ = Assert.NotNull(store.FindByDeviceToken(tablet));

        // Neither kind of token opens the other door.
        var extension = store.CreateApiToken("a1");
        Assert.Null(store.FindByDeviceToken(extension));
        Assert.Null(store.FindByApiToken(tablet));
        Assert.Null(store.FindByDeviceToken("daoapp_unbekannt"));
        Assert.Null(store.FindByDeviceToken(null));
    }

    [Fact]
    public void AChangedSecurityStampSignsEveryAppOut()
    {
        var store = NewStore();
        Assert.True(store.TryCreate(NewAccount("a1", "Alex")));
        var (token, _) = store.CreateDeviceToken("a1", "Pixel")!.Value;

        var account = store.Find("a1")!;
        account.SecurityStamp = "s2";
        Assert.True(store.TryUpdate(account));

        Assert.Null(store.FindByDeviceToken(token));
        _ = Assert.Single(store.Find("a1")!.Devices);
    }

    [Fact]
    public void OnlyTheNewestDevicesAreKept()
    {
        var store = NewStore();
        Assert.True(store.TryCreate(NewAccount("a1", "Alex")));
        var first = store.CreateDeviceToken("a1", "erstes")!.Value.Token;
        for (var i = 1; i <= AccountStore.MaxDevices; i++)
        {
            _time.Advance(TimeSpan.FromMinutes(1));
            _ = store.CreateDeviceToken("a1", $"Gerät {i}");
        }

        Assert.Equal(AccountStore.MaxDevices, store.Find("a1")!.Devices.Count);
        Assert.Null(store.FindByDeviceToken(first));
    }

    [Theory]
    [InlineData(null, "App")]
    [InlineData("   ", "App")]
    [InlineData(" iPhone\n", "iPhone")]
    [InlineData("Ein sehr langer Gerätename, der weit über vierzig Zeichen geht", "Ein sehr langer Gerätename, der weit übe")]
    public void DeviceNamesAreCleaned(string? sent, string expected) =>
        Assert.Equal(expected, AccountStore.CleanDeviceName(sent));

    [Fact]
    public async Task RoutesNeedAValidAppToken()
    {
        await using var factory = new AppFactory(_dir, _query);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var store = factory.Services.GetRequiredService<AccountStore>();
        Assert.True(store.TryCreate(NewAccount("a1", "Alex")));
        var extension = store.CreateApiToken("a1");

        foreach (var route in new[] { "/me", "/household", "/recipes", "/recipes/chefkoch-1", "/stored-recipes" })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync(client, route, token: null)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync(client, route, "daoapp_falsch")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync(client, route, extension)).StatusCode);
        }
    }

    [Fact]
    public async Task ASignedInAppReadsTheHouseholdAndStoredRecipes()
    {
        _query.Setup("chefkoch-1", TestData.MakeDetail("chefkoch-1", Verdict.Yellow, ["Tomate"]));
        _query.Items.Add(new RecipeListItem("chefkoch-1", "Shakshuka", TestData.ValidUrl, Verdict.Yellow, false, ["Tomate"], Tags: ["main"]));
        await using var factory = new AppFactory(_dir, _query);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var store = factory.Services.GetRequiredService<AccountStore>();
        Assert.True(store.TryCreate(NewAccount("a1", "Alex")));
        var (token, device) = store.CreateDeviceToken("a1", "iPhone")!.Value;

        using var me = await GetAsync(client, "/me", token);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Equal("1", me.Headers.GetValues("X-DAO-Api").Single());
        var meJson = await me.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Alex", meJson.GetProperty("account").GetProperty("name").GetString());
        Assert.Equal(device.Id, meJson.GetProperty("device").GetProperty("id").GetString());

        using var household = await GetAsync(client, "/household", token);
        var householdJson = await household.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(householdJson.GetProperty("people").GetArrayLength() >= 1);
        Assert.Equal(JsonValueKind.Array, householdJson.GetProperty("groups").ValueKind);

        using var list = await GetAsync(client, "/recipes", token);
        var listJson = await list.Content.ReadFromJsonAsync<JsonElement>();
        var first = listJson.GetProperty("recipes")[0];
        Assert.Equal("Shakshuka", first.GetProperty("title").GetString());
        Assert.Equal("Yellow", first.GetProperty("verdict").GetString());

        // The stored flags, not a verdict rated for someone: the app rates on the device.
        using var recipe = await GetAsync(client, "/recipes/chefkoch-1", token);
        var recipeJson = await recipe.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Tomate", recipeJson.GetProperty("flags")[0].GetProperty("displayName").GetString());

        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync(client, "/recipes/chefkoch-2", token)).StatusCode);
    }

    [Fact]
    public async Task SigningOutEndsTheToken()
    {
        await using var factory = new AppFactory(_dir, _query);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var store = factory.Services.GetRequiredService<AccountStore>();
        Assert.True(store.TryCreate(NewAccount("a1", "Alex")));
        var (token, _) = store.CreateDeviceToken("a1", "iPhone")!.Value;

        using var signOut = new HttpRequestMessage(HttpMethod.Post, AppApi.Prefix + "/sign-out");
        signOut.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(signOut)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync(client, "/me", token)).StatusCode);
        Assert.Empty(store.Find("a1")!.Devices);
    }

    [Fact]
    public async Task SignInNeedsAValidPasskeyAssertion()
    {
        await using var factory = new AppFactory(_dir, _query);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        Assert.True(factory.Services.GetRequiredService<AccountStore>().TryCreate(NewAccount("a1", "Alex")));

        using var options = await client.PostAsync(new Uri(AppApi.Prefix + "/sign-in/options", UriKind.Relative), null);
        Assert.Equal(HttpStatusCode.OK, options.StatusCode);
        var optionsText = await options.Content.ReadAsStringAsync();
        Assert.Contains("\"challenge\"", optionsText, StringComparison.Ordinal);
        Assert.DoesNotContain("Alex", optionsText, StringComparison.Ordinal);

        using var empty = await client.PostAsJsonAsync(new Uri(AppApi.Prefix + "/sign-in", UriKind.Relative), new AppSignInRequest(null, "iPhone"));
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);

        using var forged = await client.PostAsJsonAsync(
            new Uri(AppApi.Prefix + "/sign-in", UriKind.Relative),
            new AppSignInRequest("""{"id":"AAAA","rawId":"AAAA","type":"public-key","response":{}}""", "iPhone"));
        Assert.Equal(HttpStatusCode.Unauthorized, forged.StatusCode);
        Assert.Empty(factory.Services.GetRequiredService<AccountStore>().Find("a1")!.Devices);
    }

    private static async Task<HttpResponseMessage> GetAsync(HttpClient client, string route, string? token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, AppApi.Prefix + route);
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await client.SendAsync(request);
    }

    private sealed class AppFactory(string dir, IRecipeQuery query) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder
                .UseSetting("Daolicious:DbPath", Path.Combine(dir, "recipes.db"))
                .UseSetting("Daolicious:Auth:Password", "geheim")
                .ConfigureServices(services =>
                {
                    _ = services.RemoveAll<IRecipeQuery>();
                    _ = services.AddSingleton(query);
                });
    }
}
