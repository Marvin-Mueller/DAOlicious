using System.Security.Claims;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Household;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Wish 17c (ADR 0036, decisions 2, 4 and 7): further households in <c>households.json</c>,
/// invitations that join the inviter's household or start a new one.
/// </summary>
public sealed class HouseholdInviteTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-invite-" + Guid.NewGuid().ToString("N"));

    public HouseholdInviteTests()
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
    public void Create_ListsTheHouseholdWithItsOwnFolder()
    {
        var index = new HouseholdIndex(_dir, TimeProvider.System);

        var entry = index.Create("  Familie Muster  ");

        Assert.True(HouseholdIndex.IsId(entry.Id));
        Assert.Equal("Familie Muster", entry.Name);
        Assert.Equal($"households/{entry.Id}", entry.Directory);
        Assert.True(Directory.Exists(Path.Combine(_dir, "households", entry.Id)));
        Assert.Equal(entry, Assert.Single(new HouseholdIndex(_dir, TimeProvider.System).All()));
    }

    [Fact]
    public void Registry_FindsAListedHousehold_OnceAndInItsFolder()
    {
        var registry = Registry();
        var entry = registry.Index!.Create("Zweiter");

        var stores = registry.Find(entry.Id);

        Assert.NotNull(stores);
        Assert.Equal(entry.Id, stores.Id);
        Assert.Equal(Path.GetFullPath(Path.Combine(_dir, "households", entry.Id)), stores.Folder.Directory);
        Assert.Same(stores, registry.Find(entry.Id));
        Assert.Equal([registry.Home, stores], registry.Kept);
    }

    [Fact]
    public void Drafts_StayInTheirHousehold()
    {
        var registry = Registry();
        var other = registry.Find(registry.Index!.Create("Zweiter").Id)!;

        var id = other.Drafts.CreateBlank();

        Assert.Equal(Path.Combine(other.Folder.Directory, HouseholdStores.DraftsFolderName), other.Drafts.Root);
        Assert.NotNull(other.Drafts.Read(id));
        Assert.Null(registry.Home.Drafts.Read(id));
    }

    [Fact]
    public void Registry_IgnoresAnEntryThatPointsAtAnotherFolder()
    {
        // A hand-edited index must not make a "household" out of household one's folder.
        File.WriteAllText(
            Path.Combine(_dir, HouseholdIndex.FileName),
            """[{"id": "abcdefghij", "name": "x", "directory": ".", "createdAt": "2026-12-08T10:00:00Z"}]""");
        var registry = Registry();

        Assert.Null(registry.Find("abcdefghij"));
        Assert.Equal([registry.Home], registry.Kept);
    }

    [Fact]
    public void Registry_WithoutIndex_KnowsOnlyHouseholdOne()
    {
        var registry = new HouseholdRegistry(Home());

        Assert.Null(registry.Find("abcdefghij"));
        Assert.Null(HouseholdInvites.Join(new Invitation("i", "h", "", null, "a", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, NewHousehold: "Neu"), registry));
    }

    [Fact]
    public void Invite_JoinsTheInvitersHousehold()
    {
        var accounts = Accounts();

        _ = accounts.Invite("a1", "Robin", forProfileId: "p1", householdId: "abcdefghij");
        _ = accounts.Invite("a2", "Sam", householdId: HouseholdRegistry.HomeId);

        var open = accounts.OpenInvitations();
        Assert.Equal("abcdefghij", open.Single(i => i.Name == "Robin").HouseholdId);
        Assert.Equal("p1", open.Single(i => i.Name == "Robin").ForProfileId);
        // Household one is written as no household, like accounts (existing links stay valid).
        Assert.Null(open.Single(i => i.Name == "Sam").HouseholdId);
    }

    [Fact]
    public void Invite_ForANewHousehold_CarriesOnlyItsName()
    {
        var accounts = Accounts();

        _ = accounts.Invite("a1", forProfileId: "p1", householdId: "abcdefghij", newHousehold: " Nachbarn ");

        var invitation = Assert.Single(accounts.OpenInvitations());
        Assert.True(invitation.StartsHousehold);
        Assert.Equal("Nachbarn", invitation.NewHousehold);
        Assert.Null(invitation.ForProfileId);
        Assert.Null(invitation.HouseholdId);
    }

    [Fact]
    public void Join_StartsAFreshHousehold_OnlyWhenThePasskeyIsSaved()
    {
        var registry = Registry();
        var invitation = new Invitation("i", "h", "Kim", null, "a1", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(7), NewHousehold: "Nachbarn");

        Assert.Empty(registry.Index!.All());
        var joined = HouseholdInvites.Join(invitation, registry);

        Assert.NotNull(joined);
        Assert.NotEqual(HouseholdRegistry.HomeId, joined.Id);
        Assert.Equal("Nachbarn", Assert.Single(registry.Index.All()).Name);
        Assert.DoesNotContain(joined.People.GetAll(), p => p.Name == "Kim");
    }

    [Fact]
    public void Join_UsesTheInvitationsHousehold_AndNoneThatIsGone()
    {
        var registry = Registry();
        var entry = registry.Index!.Create("Zweiter");
        static Invitation For(string? household)
        {
            return new("i", "h", "Kim", null, "a1", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(7), HouseholdId: household);
        }

        Assert.Same(registry.Home, HouseholdInvites.Join(For(null), registry));
        Assert.Same(registry.Find(entry.Id), HouseholdInvites.Join(For(entry.Id), registry));
        Assert.Null(HouseholdInvites.Join(For("zzzzzzzzzz"), registry));
        Assert.Same(registry.Home, HouseholdInvites.Join(null, registry));
    }

    [Fact]
    public void OnlyHouseholdOne_StartsHouseholds_AndInvitationsStayInTheirHousehold()
    {
        var home = new Account { Id = "a1" };
        var other = new Account { Id = "a2", HouseholdId = "abcdefghij" };
        var homeLink = new Invitation("i1", "h", "", null, "a1", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
        var otherLink = new Invitation("i2", "h", "", null, "a2", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, HouseholdId: "abcdefghij");

        Assert.True(HouseholdInvites.MayStartHousehold(home));
        Assert.False(HouseholdInvites.MayStartHousehold(other));
        Assert.True(HouseholdInvites.BelongsTo(homeLink, home));
        Assert.False(HouseholdInvites.BelongsTo(homeLink, other));
        Assert.True(HouseholdInvites.BelongsTo(otherLink, other));
        Assert.False(HouseholdInvites.BelongsTo(otherLink, home));
    }

    [Fact]
    public void Remove_OnlyReachesAccountsOfTheSameHousehold()
    {
        var home = new Account { Id = "a1" };
        var homeOther = new Account { Id = "a2" };
        var invited = new Account { Id = "b1", HouseholdId = "abcdefghij" };
        var invitedOther = new Account { Id = "b2", HouseholdId = "abcdefghij" };

        Assert.True(HouseholdInvites.MayRemove(home, homeOther));
        Assert.True(HouseholdInvites.MayRemove(invited, invitedOther));
        Assert.False(HouseholdInvites.MayRemove(invited, home));
        Assert.False(HouseholdInvites.MayRemove(home, invited));
        Assert.False(HouseholdInvites.MayRemove(home, home));
        Assert.False(HouseholdInvites.MayRemove(home, null));
    }

    [Fact]
    public void AgentKey_BelongsToHouseholdOneOnly()
    {
        Assert.True(HouseholdInvites.IsOperator(new Account { Id = "a1" }));
        Assert.False(HouseholdInvites.IsOperator(new Account { Id = "b1", HouseholdId = "abcdefghij" }));
    }

    [Fact]
    public void For_AccountOfACreatedHousehold_GetsThatHousehold()
    {
        var registry = Registry();
        var entry = registry.Index!.Create("Zweiter");
        var accounts = Accounts();
        Assert.True(accounts.TryCreate(new Account { Id = "a9", Name = "Kim", SecurityStamp = "s", HouseholdId = entry.Id }));
        var services = new ServiceCollection().AddSingleton(accounts).BuildServiceProvider();
        var context = new DefaultHttpContext
        {
            RequestServices = services,
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "a9")], "test")),
        };

        Assert.Same(registry.Find(entry.Id), registry.For(context));
    }

    [Theory]
    [InlineData("/api/verdicts/batch", true)]
    [InlineData("/shopping", false)]
    public async Task ExtensionToken_WorksOnItsAccountsHousehold(string path, bool pinned)
    {
        var registry = Registry();
        var entry = registry.Index!.Create("Zweiter");
        var accounts = Accounts();
        Assert.True(accounts.TryCreate(new Account { Id = "a7", Name = "Kim", SecurityStamp = "s", HouseholdId = entry.Id }));
        var token = accounts.CreateApiToken("a7");
        var context = new DefaultHttpContext { RequestServices = new ServiceCollection().AddSingleton(accounts).BuildServiceProvider() };
        context.Request.Path = path;
        context.Request.Headers["X-DAO-Token"] = token;
        var reached = false;

        await new UnknownHouseholdMiddleware(_ => { reached = true; return Task.CompletedTask; }).InvokeAsync(context, registry, accounts);

        Assert.True(reached);
        Assert.Same(pinned ? registry.Find(entry.Id) : registry.Home, registry.For(context));
    }

    [Fact]
    public async Task Token_OfAGoneHousehold_IsRefused()
    {
        var registry = Registry();
        var accounts = Accounts();
        Assert.True(accounts.TryCreate(new Account { Id = "a8", Name = "Kim", SecurityStamp = "s", HouseholdId = "zzzzzzzzzz" }));
        var token = accounts.CreateApiToken("a8");
        var context = new DefaultHttpContext { RequestServices = new ServiceCollection().AddSingleton(accounts).BuildServiceProvider() };
        context.Request.Path = "/api/recipe-verdict";
        context.Request.Headers["X-DAO-Token"] = token;
        var reached = false;

        await new UnknownHouseholdMiddleware(_ => { reached = true; return Task.CompletedTask; }).InvokeAsync(context, registry, accounts);

        Assert.False(reached);
        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
    }

    [Fact]
    public void ShareLink_FindsTheHouseholdItBelongsTo()
    {
        var registry = Registry();
        var other = registry.Find(registry.Index!.Create("Zweiter").Id)!;
        var homeLink = registry.Home.Share.Activate().Token;
        var otherLink = other.Share.Activate().Token;

        Assert.Same(registry.Home, registry.OwnerOfShareLink(homeLink));
        Assert.Same(other, registry.OwnerOfShareLink(otherLink));
        Assert.Null(registry.OwnerOfShareLink("nope"));
        Assert.Null(registry.OwnerOfShareLink(null));
    }

    private HouseholdStores Home() => new(HouseholdRegistry.HomeId, new HouseholdFolder(_dir), TimeProvider.System);

    private HouseholdRegistry Registry() =>
        new(Home(), new HouseholdIndex(_dir, TimeProvider.System), (entry, dir) => new HouseholdStores(entry.Id, new HouseholdFolder(dir), TimeProvider.System));

    private AccountStore Accounts() => new(Path.Combine(_dir, AccountStore.FileName), TimeProvider.System);
}
