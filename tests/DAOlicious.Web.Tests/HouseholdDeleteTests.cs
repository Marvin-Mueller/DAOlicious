using System.Security.Claims;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Operations;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Wish 17f stage 2: a further household is deleted for good (accounts, index entry, stores,
/// photos, folder), household one and other households stay untouched.
/// </summary>
public sealed class HouseholdDeleteTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-household-delete-" + Guid.NewGuid().ToString("N"));

    public HouseholdDeleteTests()
    {
        _ = Directory.CreateDirectory(_dir);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void Delete_RemovesTheHousehold_AndLeavesTheOthers()
    {
        var registry = Registry();
        var accounts = Accounts();
        var gone = registry.Index!.Create("Nachbarn");
        var stays = registry.Index.Create("Familie");
        Assert.True(accounts.TryCreate(new Account { Id = "home", Name = "Alex", SecurityStamp = "s" }));
        Assert.True(accounts.TryCreate(new Account { Id = "kim", Name = "Kim", SecurityStamp = "s", HouseholdId = gone.Id }));
        Assert.True(accounts.TryCreate(new Account { Id = "sam", Name = "Sam", SecurityStamp = "s", HouseholdId = stays.Id }));
        _ = accounts.Invite("kim", "Robin", householdId: gone.Id);
        _ = accounts.Invite("sam", "Lou", householdId: stays.Id);
        var goneStores = registry.Find(gone.Id)!;
        _ = goneStores.People.Save(null, "Kim", DAOlicious.Domain.IntoleranceSettings.Default);
        _ = registry.Find(stays.Id)!.People.Save(null, "Sam", DAOlicious.Domain.IntoleranceSettings.Default);
        var photo = Path.Combine(_dir, "photos", "0123456789abcdef0123456789abcdef.jpg");
        _ = Directory.CreateDirectory(Path.GetDirectoryName(photo)!);
        File.WriteAllText(photo, "x");
        goneStores.Extras.AddPhotos("r1", ["0123456789abcdef0123456789abcdef.jpg"]);
        var stepPhoto = Path.Combine(_dir, "photos", "fedcba9876543210fedcba9876543210.jpg");
        File.WriteAllText(stepPhoto, "x");
        _ = goneStores.Extras.SetStepPhoto("r1", 2, "fedcba9876543210fedcba9876543210.jpg");

        Assert.Equal(HouseholdDeleteResult.Deleted, Deletion(registry, accounts).Delete(gone.Id));

        Assert.Null(registry.Find(gone.Id));
        Assert.Equal([stays], registry.Index.All());
        Assert.False(Directory.Exists(goneStores.Folder.Directory));
        Assert.False(File.Exists(photo));
        Assert.False(File.Exists(stepPhoto));
        Assert.Equal(["home", "sam"], accounts.All().Select(a => a.Id).Order(StringComparer.Ordinal));
        Assert.Equal(["Lou"], accounts.OpenInvitations().Select(i => i.Name));
        Assert.Contains(registry.Find(stays.Id)!.People.GetAll(), p => p.Name == "Sam");
        Assert.True(File.Exists(Path.Combine(_dir, HouseholdIndex.FileName)));
    }

    [Fact]
    public void Delete_WhenTheRecipeDbFails_KeepsEverything_AndCanBeRetried()
    {
        var registry = Registry();
        var accounts = Accounts();
        var household = registry.Index!.Create("Nachbarn");
        Assert.True(accounts.TryCreate(new Account { Id = "kim", Name = "Kim", SecurityStamp = "s", HouseholdId = household.Id }));
        var folder = registry.Find(household.Id)!.Folder.Directory;
        _ = registry.Find(household.Id)!.People.Save(null, "Kim", DAOlicious.Domain.IntoleranceSettings.Default);
        // A directory where the DB should be: opening it fails like a broken or busy DB.
        var db = Directory.CreateDirectory(Path.Combine(_dir, "recipes.db"));

        Assert.Equal(HouseholdDeleteResult.Failed, Deletion(registry, accounts).Delete(household.Id));

        Assert.NotNull(registry.Find(household.Id));
        Assert.True(Directory.Exists(folder));
        Assert.Equal(["kim"], accounts.All().Select(a => a.Id));

        db.Delete();
        Assert.Equal(HouseholdDeleteResult.Deleted, Deletion(registry, accounts).Delete(household.Id));
        Assert.False(Directory.Exists(folder));
        Assert.Empty(accounts.All());
    }

    [Fact]
    public async Task QueuedImport_OfADeletedHousehold_AddsNothing()
    {
        var registry = Registry();
        var household = registry.Index!.Create("Nachbarn");
        var importer = new FakeRecipeImporter();
        var services = new ServiceCollection().AddLogging().AddSingleton(registry).AddScoped<IRecipeImporter>(_ => importer);
        await using var provider = services.BuildServiceProvider();
        var jobs = new ImportJobScheduler(TimeProvider.System, () => household.Id);
        using var worker = new ImportJobWorker(
            jobs, provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<ImportJobWorker>.Instance);
        var job = jobs.EnqueueRecipe(TestData.ValidUrl);
        Assert.Equal(HouseholdDeleteResult.Deleted, Deletion(registry, Accounts()).Delete(household.Id));

        await worker.RunJobAsync(job.Id, CancellationToken.None);

        Assert.Equal(ImportJobState.Failed, jobs.Find(job.Id)!.State);
        Assert.Equal(0, importer.ImportCallCount);
    }

    [Theory]
    [InlineData(HouseholdRegistry.HomeId)]
    [InlineData(HouseholdRegistry.DemoId)]
    [InlineData("zzzzzzzzzz")]
    public void Delete_RefusesHouseholdOne_TheDemo_AndUnknownIds(string id)
    {
        var registry = Registry();
        var accounts = Accounts();
        Assert.True(accounts.TryCreate(new Account { Id = "home", Name = "Alex", SecurityStamp = "s" }));

        Assert.Equal(HouseholdDeleteResult.NotListed, Deletion(registry, accounts).Delete(id));

        _ = Assert.Single(accounts.All());
        Assert.True(Directory.Exists(_dir));
    }

    [Fact]
    public void MayDelete_OwnFurtherHousehold_OrAnyForHouseholdOne()
    {
        var operatorAccount = new Account { Id = "a1" };
        var invited = new Account { Id = "b1", HouseholdId = "abcdefghij" };

        Assert.True(HouseholdDeletion.MayDelete(invited, "abcdefghij"));
        Assert.False(HouseholdDeletion.MayDelete(invited, "klmnopqrst"));
        Assert.True(HouseholdDeletion.MayDelete(operatorAccount, "abcdefghij"));
        Assert.False(HouseholdDeletion.MayDelete(operatorAccount, HouseholdRegistry.HomeId));
        Assert.False(HouseholdDeletion.MayDelete(operatorAccount, HouseholdRegistry.DemoId));
        Assert.False(HouseholdDeletion.MayDelete(invited, HouseholdRegistry.HomeId));
        Assert.False(HouseholdDeletion.MayDelete(operatorAccount, ""));
    }

    [Theory]
    [InlineData("Nachbarn", "Nachbarn", true)]
    [InlineData("Nachbarn", "  nachbarn ", true)]
    [InlineData("Nachbarn", "Nachbar", false)]
    [InlineData("Nachbarn", null, false)]
    [InlineData("", "abcdefghij", true)]
    public void IsConfirmed_NeedsTheName_OrTheIdWithoutOne(string name, string? typed, bool expected)
    {
        var entry = new HouseholdEntry("abcdefghij", name, "households/abcdefghij", DateTimeOffset.UtcNow);

        Assert.Equal(expected, HouseholdDeletion.IsConfirmed(entry, typed));
    }

    [Fact]
    public async Task SignInOfADeletedAccount_IsSignedOut_InsteadOfReadingHouseholdOne()
    {
        var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(TimeProvider.System)
            .AddAccounts(Path.Combine(_dir, AccountStore.FileName), isDevelopment: true)
            .BuildServiceProvider();
        var context = new DefaultHttpContext
        {
            RequestServices = services,
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "kim")], "test")),
        };
        services.GetRequiredService<IHttpContextAccessor>().HttpContext = context;
        var reached = false;

        await new UnknownHouseholdMiddleware(_ => { reached = true; return Task.CompletedTask; })
            .InvokeAsync(context, Registry(), services.GetRequiredService<AccountStore>());

        Assert.True(reached);
        Assert.False(context.User.Identity?.IsAuthenticated);
        Assert.Contains(AccountSetup.CookieName, context.Response.Headers.SetCookie.ToString(), StringComparison.Ordinal);
    }

    private HouseholdDeletion Deletion(HouseholdRegistry registry, AccountStore accounts) => new(
        registry,
        accounts,
        new SharedRecipes(Path.Combine(_dir, "recipes.db"), Path.Combine(_dir, "photos")),
        new OpsPaths(Path.Combine(_dir, "recipes.db"), "", "", Path.Combine(_dir, "recipe-images"), "test", DateTimeOffset.UtcNow),
        NullLogger<HouseholdDeletion>.Instance);

    private HouseholdRegistry Registry() =>
        new(
            new HouseholdStores(HouseholdRegistry.HomeId, new HouseholdFolder(_dir), TimeProvider.System),
            new HouseholdIndex(_dir, TimeProvider.System),
            (entry, dir) => new HouseholdStores(entry.Id, new HouseholdFolder(dir), TimeProvider.System));

    private AccountStore Accounts() => new(Path.Combine(_dir, AccountStore.FileName), TimeProvider.System);
}
