using System.Reflection;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Shopping;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>
/// ADR 0027: every store of the household's folder takes the one <see cref="HouseholdFolder.Gate"/>.
/// The stores keep an optional gate for unit tests, so this pins the app's wiring instead:
/// a store registered with its own lock would let a multi-store step interleave with a
/// single write again.
/// </summary>
public sealed class HouseholdGateTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-gate-" + Guid.NewGuid().ToString("N"));

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    /// <summary>Every singleton the app keeps in the household's folder.</summary>
    public static TheoryData<Type> HouseholdStores() =>
    [
        typeof(ProfileStore), typeof(GroupStore), typeof(AccountStore), typeof(ShoppingListStore),
        typeof(DiaryStore), typeof(MealPlanStore), typeof(MarketStore), typeof(MarketNoteStore),
        typeof(ShoppingPriceStore), typeof(MarketWalkOrderStore), typeof(ShoppingShareStore),
        typeof(RecipeExtrasStore),
    ];

    [Theory]
    [MemberData(nameof(HouseholdStores))]
    public void AppStore_TakesTheHouseholdGate(Type store)
    {
        _ = Directory.CreateDirectory(_dir);
        using var factory = new GateFactory(_dir);
        using var scope = factory.Services.CreateScope();
        var gate = scope.ServiceProvider.GetRequiredService<HouseholdFolder>().Gate;

        var locks = LockFields(scope.ServiceProvider.GetRequiredService(store));

        Assert.NotEmpty(locks);
        Assert.All(locks, l => Assert.True(gate == l, $"{store.Name} has a lock of its own"));
    }

    [Fact]
    public void LockFields_FindsAnOwnLock()
    {
        // Guards the reflection above: a store built without the gate has a lock of its own.
        var own = LockFields(new ShoppingListStore(Path.Combine(_dir, ShoppingListStore.FileName)));

        var single = Assert.Single(own);
        Assert.False(new HouseholdFolder(_dir).Gate == single);
    }

    private static List<Lock> LockFields(object store) =>
        [.. store.GetType()
            .GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
            .Where(f => f.FieldType == typeof(Lock))
            .Select(f => (Lock)f.GetValue(store)!)];

    private sealed class GateFactory(string dir) : WebApplicationFactory<Program>
    {
        /// <summary>UseSetting: Program.cs reads the paths before Build().</summary>
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder
                .UseSetting("Daolicious:DbPath", Path.Combine(dir, "recipes.db"))
                .UseSetting("Daolicious:ProfilesPath", Path.Combine(dir, "profiles.json"));
    }
}
