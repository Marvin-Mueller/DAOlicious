using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Household;
using DAOlicious.Web.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Isolation checks between households (ADR 0036 point 8): every household store
/// writes only into its own folder, a request of one household is served the stores of that
/// household, and neither pages nor writes cross over. The second household here is the
/// agent's demo household (ADR 0038), the one that exists in production today; households
/// created by invitation (17c) resolve through the same registry and stores. That the shared
/// recipe DB shows each household only its memberships is checked in RecipeHouseholdsTests.
/// </summary>
public sealed class HouseholdIsolationTests : IDisposable
{
    private const string Marker = "Zuhausegeheimnis";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-isolation-" + Guid.NewGuid().ToString("N"));
    private readonly ManualTimeProvider _time = new();

    public HouseholdIsolationTests()
    {
        _ = Directory.CreateDirectory(_dir);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    /// <summary>All stores of a household: every property of <see cref="HouseholdStores"/> but id, folder and recipe DB.</summary>
    private static IEnumerable<PropertyInfo> StoreProperties() =>
        typeof(HouseholdStores).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.PropertyType != typeof(string) && p.PropertyType != typeof(HouseholdFolder)
                && p.PropertyType != typeof(HouseholdRecipes));

    [Fact]
    public void EveryStoreOfAHouseholdPointsIntoItsOwnFolder()
    {
        var one = new HouseholdStores("one", new HouseholdFolder(Path.Combine(_dir, "one")), _time);
        var two = new HouseholdStores("two", new HouseholdFolder(Path.Combine(_dir, "two")), _time);

        Assert.NotEmpty(StoreProperties());
        foreach (var property in StoreProperties())
        {
            var a = property.GetValue(one)!;
            var b = property.GetValue(two)!;
            Assert.False(ReferenceEquals(a, b), $"{property.Name} is shared between households");

            var paths = PathsIn(a).ToList();
            Assert.True(paths.Count > 0, $"{property.Name}: no file or folder found to check");
            Assert.All(paths, p => Assert.True(
                IsInside(p, one.Folder.Directory), $"{property.Name} reads or writes {p}, outside its household's folder"));
            Assert.All(PathsIn(b), p => Assert.True(
                IsInside(p, two.Folder.Directory), $"{property.Name} reads or writes {p}, outside its household's folder"));
        }
    }

    [Fact]
    public async Task ARequestIsServedTheStoresOfItsOwnHousehold()
    {
        await using var factory = new HostedFactory(_dir);
        var registry = factory.Services.GetRequiredService<HouseholdRegistry>();
        var demo = Demo(registry);
        var accessor = factory.Services.GetRequiredService<IHttpContextAccessor>();

        foreach (var (household, account) in new[] { (registry.Home, null), (demo, HouseholdRegistry.DemoId) })
        {
            using var scope = factory.Services.CreateScope();
            var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
            accessor.HttpContext = context;
            try
            {
                _ = registry.Pin(context, new Account { Id = "x", Name = "X", SecurityStamp = "s", HouseholdId = account });
                foreach (var property in StoreProperties().Append(typeof(HouseholdStores).GetProperty(nameof(HouseholdStores.Folder))!))
                {
                    var served = scope.ServiceProvider.GetRequiredService(property.PropertyType);
                    Assert.True(
                        ReferenceEquals(served, property.GetValue(household)),
                        $"{property.Name} for household {household.Id} comes from another household");
                }
            }
            finally
            {
                accessor.HttpContext = null;
            }
        }
    }

    [Fact]
    public async Task PagesOfOneHouseholdNeverShowTheOthersData()
    {
        var key = KeyOfNewAccount();
        await using var factory = new HostedFactory(_dir);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var registry = factory.Services.GetRequiredService<HouseholdRegistry>();
        var today = DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);
        var home = registry.Home;
        var person = home.People.Save(null, Marker, IntoleranceSettings.Default);
        _ = home.Groups.Save(null, Marker + " Gruppe", [person.Id], isDefault: false);
        Assert.True(home.ShoppingList.AddOwn(Marker + " Milch"));
        Assert.True(home.Pantry.Add(Marker + " Reis", "Vorrat", today));
        Assert.True(home.MealPlan.Add(today, MealSlot.Dinner, "r-home", Marker + " Eintopf", "", today));
        Assert.NotNull(home.Restaurants.Add(Marker + " Beiz", null));
        _ = Demo(registry);

        foreach (var path in new[] { "/", "/profile", "/week", "/shopping", "/shopping/receipt", "/diary", "/help", "/eating-out/restaurants" })
        {
            using var page = await AgentSendAsync(client, HttpMethod.Get, path, key);
            var html = await page.Content.ReadAsStringAsync();
            Assert.True(page.StatusCode == HttpStatusCode.OK, $"{path}: {page.StatusCode}");
            Assert.DoesNotContain(Marker, html, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task WritesOfOneHouseholdLeaveTheOthersFilesAlone()
    {
        var key = KeyOfNewAccount();
        await using var factory = new HostedFactory(_dir);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var registry = factory.Services.GetRequiredService<HouseholdRegistry>();
        var demo = Demo(registry);
        _ = registry.Home.People.Save(null, Marker, IntoleranceSettings.Default);
        Assert.True(registry.Home.ShoppingList.AddOwn(Marker + " Milch"));
        var before = Snapshot(registry.Home.Folder.Directory);

        // The demo household's own data changes, through the same stores the pages use.
        Assert.True(demo.ShoppingList.AddOwn("Demohafer"));
        demo.ShoppingList.Toggle(demo.ShoppingList.GetAll().Single(e => e.Name == "Demohafer").Id);
        Assert.True(demo.Pantry.Add("Demoreis", "Vorrat", DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime)));
        _ = demo.Groups.Save(null, "Demogruppe", [demo.People.GetAll()[0].Id], isDefault: false);
        using (var page = await AgentSendAsync(client, HttpMethod.Get, "/shopping", key))
        {
            var html = await page.Content.ReadAsStringAsync();
            Assert.Contains("Demohafer", html, StringComparison.Ordinal);
            Assert.DoesNotContain(Marker, html, StringComparison.Ordinal);
        }

        Assert.Equal(before, Snapshot(registry.Home.Folder.Directory));
        Assert.DoesNotContain(registry.Home.ShoppingList.GetAll(), e => e.Name == "Demohafer");
        Assert.DoesNotContain(demo.ShoppingList.GetAll(), e => e.Name.Contains(Marker, StringComparison.Ordinal));
    }

    private HouseholdStores Demo(HouseholdRegistry registry)
    {
        var demo = new HouseholdStores(
            HouseholdRegistry.DemoId, new HouseholdFolder(AgentDemoHousehold.DirectoryOf(registry.Home.Folder)), _time);
        AgentDemoHousehold.Fill(demo);
        registry.UseDemo(demo);
        return demo;
    }

    private string KeyOfNewAccount()
    {
        var store = new AccountStore(Path.Combine(_dir, AccountStore.FileName), _time);
        Assert.True(store.TryCreate(new Account { Id = "a1", Name = "Alex", SecurityStamp = "s", CreatedAt = DateTimeOffset.UnixEpoch }));
        return store.CreateAgentKey("a1")!;
    }

    /// <summary>Hash per file of household one's folder, without the folders of other households inside it.</summary>
    private static SortedDictionary<string, string> Snapshot(string dir)
    {
        var others = Path.Combine(dir, "households") + Path.DirectorySeparatorChar;
        // The machine's free memory, written by the clock and not by anything a household does.
        var memory = Path.Combine(dir, "ops", "memory.json");
        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(dir, "*.json", SearchOption.AllDirectories)
            .Where(f => !f.StartsWith(others, StringComparison.Ordinal) && f != memory))
        {
            result[Path.GetRelativePath(dir, file)] = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
        }

        return result;
    }

    /// <summary>Rooted file and folder paths a store holds, also one level down in its helpers.</summary>
    private static IEnumerable<string> PathsIn(object store, int depth = 0)
    {
        for (var type = store.GetType(); type is not null && type != typeof(object); type = type.BaseType)
        {
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly))
            {
                var value = field.GetValue(store);
                if (value is string s && Path.IsPathFullyQualified(s))
                {
                    yield return s;
                }
                else if (value is HouseholdFolder folder)
                {
                    yield return folder.Directory;
                }
                else if (value is not null && depth < 2 && value.GetType().Assembly == typeof(HouseholdStores).Assembly)
                {
                    foreach (var p in PathsIn(value, depth + 1))
                    {
                        yield return p;
                    }
                }
            }
        }
    }

    private static bool IsInside(string path, string folder) =>
        Path.GetFullPath(path).StartsWith(Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.Ordinal);

    private static async Task<HttpResponseMessage> AgentSendAsync(HttpClient client, HttpMethod method, string path, string key)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Accept.ParseAdd("text/html");
        request.Headers.Add(AgentAccessMiddleware.Header, key);
        return await client.SendAsync(request);
    }

    private sealed class HostedFactory(string dir) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder
                .UseSetting("Daolicious:DbPath", Path.Combine(dir, "recipes.db"))
                .UseSetting("Daolicious:Auth:Password", "geheim");
    }
}
