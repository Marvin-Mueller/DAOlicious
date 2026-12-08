using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Shopping;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>Stores per household (ADR 0036 stage 17b): no household store is a root singleton.</summary>
public sealed class HouseholdRegistryTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-households-" + Guid.NewGuid().ToString("N"));

    public HouseholdRegistryTests()
    {
        _ = Directory.CreateDirectory(_dir);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void EveryHouseholdStoreIsScopedInTheApp()
    {
        IServiceCollection? captured = null;
        using var factory = new RegistryFactory(_dir, s => captured = s);
        _ = factory.Services;

        Assert.NotNull(captured);
        foreach (var type in HouseholdServices.Types)
        {
            var registrations = captured.Where(d => d.ServiceType == type).ToList();
            Assert.NotEmpty(registrations);
            Assert.All(registrations, d => Assert.True(d.Lifetime == ServiceLifetime.Scoped, $"{type.Name} is {d.Lifetime}"));
        }
    }

    [Fact]
    public void ARequestOutsideTheAgentWorksOnHome_AndHouseholdsKeepTheirOwnStores()
    {
        using var factory = new RegistryFactory(_dir, _ => { });
        var registry = factory.Services.GetRequiredService<HouseholdRegistry>();
        var otherDir = Path.Combine(_dir, "households", "x");
        registry.UseDemo(new HouseholdSetup(
            HouseholdRegistry.DemoId, new HouseholdFolder(otherDir), Path.Combine(otherDir, "profiles.json"),
            Path.Combine(otherDir, "recipes.db"), Path.Combine(otherDir, "recipe-photos")));

        var homeList = factory.Services.OfHome<ShoppingListStore>();
        Assert.Same(registry.Home.Get<ShoppingListStore>(), homeList);
        Assert.Same(homeList, factory.Services.OfHome<ShoppingListStore>());

        var demo = registry.Demo!;
        _ = demo.Get<ProfileStore>().Save(null, "Sam", DAOlicious.Domain.IntoleranceSettings.Default);
        Assert.NotSame(registry.Home.Get<ProfileStore>(), demo.Get<ProfileStore>());
        Assert.DoesNotContain(registry.Home.Get<ProfileStore>().GetAll(), p => p.Name == "Sam");
        Assert.True(File.Exists(Path.Combine(otherDir, "profiles.json")));
        Assert.False(registry.Home.Get<HouseholdFolder>().Gate == demo.Get<HouseholdFolder>().Gate);

        // Deleting a person unlinks accounts of the same household only: the demo has its own.
        Assert.True(registry.Home.Get<DAOlicious.Web.Accounts.AccountStore>().TryCreate(new DAOlicious.Web.Accounts.Account
        {
            Id = "a1", Name = "Alex", SecurityStamp = "s", CreatedAt = DateTimeOffset.UnixEpoch, ProfileId = ProfileStore.DefaultId,
        }));
        Assert.Empty(demo.Get<DAOlicious.Web.Accounts.AccountStore>().All());
    }

    private sealed class RegistryFactory(string dir, Action<IServiceCollection> capture) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder
                .UseSetting("Daolicious:DbPath", Path.Combine(dir, "recipes.db"))
                .ConfigureServices(capture);
    }
}
