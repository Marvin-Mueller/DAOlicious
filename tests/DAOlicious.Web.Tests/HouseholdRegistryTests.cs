using System.Reflection;
using System.Security.Claims;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Household;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>
/// ADR 0036, decision 3: household stores resolve per request through the registry. With one
/// household every resolution is household one's instance, so nothing changes for the app;
/// an account that names an unknown household gets no household's data.
/// </summary>
public sealed class HouseholdRegistryTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-households-" + Guid.NewGuid().ToString("N"));

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    /// <summary>Every store a household holds, by its type.</summary>
    public static TheoryData<string> StoreProperties() =>
    [
        .. typeof(HouseholdStores).GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(p => p.Name != nameof(HouseholdStores.Id))
            .Select(p => p.Name),
    ];

    [Theory]
    [MemberData(nameof(StoreProperties))]
    public void AppStore_IsHouseholdOnesInstance(string property)
    {
        _ = Directory.CreateDirectory(_dir);
        using var factory = new Factory(_dir);
        var home = factory.Services.GetRequiredService<HouseholdRegistry>().Home;
        var prop = typeof(HouseholdStores).GetProperty(property)!;

        var first = factory.Services.GetRequiredService(prop.PropertyType);
        using var scope = factory.Services.CreateScope();
        var second = scope.ServiceProvider.GetRequiredService(prop.PropertyType);

        Assert.Same(prop.GetValue(home), first);
        Assert.Same(first, second);
    }

    [Fact]
    public void Home_LivesInTheExistingDataDirectory()
    {
        _ = Directory.CreateDirectory(_dir);
        using var factory = new Factory(_dir);

        var home = factory.Services.GetRequiredService<HouseholdRegistry>().Home;

        Assert.Equal(HouseholdRegistry.HomeId, home.Id);
        Assert.Equal(Path.GetFullPath(_dir), home.Folder.Directory);
        Assert.Equal(Path.Combine(Path.GetFullPath(_dir), "profiles.json"), home.People.FilePath);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(HouseholdRegistry.HomeId)]
    public void Find_HomeForEmptyOrHomeId(string? id)
    {
        var registry = Registry();

        Assert.Same(registry.Home, registry.Find(id));
    }

    [Fact]
    public void Find_UnknownId_IsNull() => Assert.Null(Registry().Find("abcdefghij"));

    [Fact]
    public void For_WithoutRequest_IsHome()
    {
        var registry = Registry();

        Assert.Same(registry.Home, registry.For(null));
    }

    [Fact]
    public void For_WithoutAccount_IsHome()
    {
        var registry = Registry();

        Assert.Same(registry.Home, registry.For(Request(new AccountStore(AccountsPath, TimeProvider.System), accountId: null)));
    }

    [Fact]
    public void For_AccountWithoutHousehold_IsHome()
    {
        var registry = Registry();
        var accounts = new AccountStore(AccountsPath, TimeProvider.System);
        Assert.True(accounts.TryCreate(new Account { Id = "a1", Name = "Anna", SecurityStamp = "s" }));

        Assert.Same(registry.Home, registry.For(Request(accounts, "a1")));
    }

    [Fact]
    public void For_AccountOfUnknownHousehold_Throws()
    {
        var registry = Registry();
        var accounts = new AccountStore(AccountsPath, TimeProvider.System);
        Assert.True(accounts.TryCreate(new Account { Id = "a2", Name = "Ben", SecurityStamp = "s", HouseholdId = "abcdefghij" }));

        _ = Assert.Throws<UnknownHouseholdException>(() => registry.For(Request(accounts, "a2")));
    }

    [Fact]
    public void For_RemembersTheHouseholdForTheRequest()
    {
        var registry = Registry();
        var accounts = new AccountStore(AccountsPath, TimeProvider.System);
        Assert.True(accounts.TryCreate(new Account { Id = "a3", Name = "Cleo", SecurityStamp = "s" }));
        var request = Request(accounts, "a3");
        _ = registry.For(request);

        // The account changes mid-request: the request keeps the household it started with.
        var changed = accounts.Find("a3")!;
        changed.HouseholdId = "abcdefghij";
        Assert.True(accounts.TryUpdate(changed));

        Assert.Same(registry.Home, registry.For(request));
    }

    [Fact]
    public void Account_CopyKeepsHousehold()
    {
        var account = new Account { Id = "a4", HouseholdId = "abcdefghij" };

        Assert.Equal("abcdefghij", account.Copy().HouseholdId);
    }

    private string AccountsPath => Path.Combine(_dir, AccountStore.FileName);

    private HouseholdRegistry Registry() =>
        new(new HouseholdStores(HouseholdRegistry.HomeId, new HouseholdFolder(_dir), TimeProvider.System));

    private static DefaultHttpContext Request(AccountStore accounts, string? accountId)
    {
        var services = new ServiceCollection().AddSingleton(accounts).BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        if (accountId is not null)
        {
            context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, accountId)], "test"));
        }

        return context;
    }

    private sealed class Factory(string dir) : WebApplicationFactory<Program>
    {
        /// <summary>UseSetting: Program.cs reads the paths before Build().</summary>
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder
                .UseSetting("Daolicious:DbPath", Path.Combine(dir, "recipes.db"))
                .UseSetting("Daolicious:ProfilesPath", Path.Combine(dir, "profiles.json"));
    }
}
