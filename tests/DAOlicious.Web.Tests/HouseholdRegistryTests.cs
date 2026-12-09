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
            .Where(p => p.Name is not (nameof(HouseholdStores.Id) or nameof(HouseholdStores.Recipes) or nameof(HouseholdStores.ProfilesFileName)))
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
    public void NoAppWideService_HoldsAHouseholdStore()
    {
        // A singleton that keeps a store would pin household one for everyone (ADR 0036).
        _ = Directory.CreateDirectory(_dir);
        IServiceCollection? registered = null;
        using var factory = new Factory(_dir, services => registered = services);
        var root = factory.Services; // builds the host, which runs the callback
        var storeTypes = typeof(HouseholdStores).GetProperties().Select(p => p.PropertyType)
            .Where(t => t != typeof(string) && t != typeof(HouseholdRecipes)).ToHashSet();
        var appWide = registered!
            .Where(d => d.Lifetime == ServiceLifetime.Singleton && !d.ServiceType.IsGenericTypeDefinition
                && d.ServiceType.Namespace?.StartsWith("DAOlicious", StringComparison.Ordinal) == true
                && d.ServiceType != typeof(HouseholdRegistry))
            .Select(d => d.ServiceType)
            .Distinct()
            .ToList();

        Assert.NotEmpty(appWide);
        Assert.All(appWide, type =>
        {
            var instance = root.GetRequiredService(type);
            var held = instance.GetType()
                .GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                .Where(f => storeTypes.Contains(f.FieldType))
                .Select(f => f.Name)
                .ToList();
            Assert.True(held.Count == 0, $"{type.Name} holds {string.Join(", ", held)}");
        });
    }

    [Fact]
    public void HouseholdOne_ReadsTheSharedRecipeDb()
    {
        // Only the agent's demo household brings a recipe DB of its own (ADR 0038).
        _ = Directory.CreateDirectory(_dir);
        using var factory = new Factory(_dir);
        var shared = factory.Services.GetRequiredService<SharedRecipes>().Value;

        Assert.Null(factory.Services.GetRequiredService<HouseholdRegistry>().Home.Recipes);
        // Read through the household's substitute experience (wish 36c) and own versions (wish 43b), over the shared DB.
        var reader = Assert.IsType<DAOlicious.Web.Recipes.RankedRecipeQuery>(factory.Services.GetRequiredService<DAOlicious.Data.IRecipeQuery>());
        var own = Assert.IsType<DAOlicious.Data.OwnVersionRecipeQuery>(reader.Inner);
        Assert.Same(shared.Query, own.Inner);
        Assert.Same(shared.Commands, factory.Services.GetRequiredService<DAOlicious.Data.IRecipeCommands>());
        Assert.Same(shared.Photos, factory.Services.GetRequiredService<DAOlicious.Web.Recipes.RecipePhotoStore>());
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

        // The account is replaced mid-request by one of an unknown household: the request
        // keeps the household it started with, while a new request is refused.
        Assert.True(accounts.Delete("a3"));
        Assert.True(accounts.TryCreate(new Account { Id = "a3", Name = "Cleo", SecurityStamp = "s", HouseholdId = "abcdefghij" }));

        Assert.Same(registry.Home, registry.For(request));
        _ = Assert.Throws<UnknownHouseholdException>(() => registry.For(Request(accounts, "a3")));
    }

    [Fact]
    public void TryUpdate_KeepsTheHousehold()
    {
        // Identity saves name, passkeys and stamp; it never moves an account to another household.
        var accounts = new AccountStore(AccountsPath, TimeProvider.System);
        Assert.True(accounts.TryCreate(new Account { Id = "a5", Name = "Dana", SecurityStamp = "s", HouseholdId = "abcdefghij" }));
        var copy = accounts.Find("a5")!;
        copy.HouseholdId = null;
        copy.Name = "Dana B.";

        Assert.True(accounts.TryUpdate(copy));
        Assert.Equal("abcdefghij", accounts.Find("a5")!.HouseholdId);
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

    private sealed class Factory(string dir, Action<IServiceCollection>? seen = null) : WebApplicationFactory<Program>
    {
        /// <summary>UseSetting: Program.cs reads the paths before Build().</summary>
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder
                .UseSetting("Daolicious:DbPath", Path.Combine(dir, "recipes.db"))
                .UseSetting("Daolicious:ProfilesPath", Path.Combine(dir, "profiles.json"))
                .ConfigureServices(services => seen?.Invoke(services));
    }
}
