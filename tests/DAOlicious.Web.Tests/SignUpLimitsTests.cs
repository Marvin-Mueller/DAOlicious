using DAOlicious.Web.Accounts;
using DAOlicious.Web.Household;
using Microsoft.Extensions.Configuration;

namespace DAOlicious.Web.Tests;

/// <summary>Sign-up limits on the one machine (wish 17f, ADR 0036 decision 10).</summary>
public sealed class SignUpLimitsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-limits-" + Guid.NewGuid().ToString("N"));

    public SignUpLimitsTests()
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

    [Theory]
    [InlineData(0, 0, 0, true)]
    [InlineData(1, 0, 0, false)]
    [InlineData(0, 1, 0, false)]
    public void StartLink_CountsOpenLinksAsTakenSlots(int households, int open, int mine, bool may) =>
        Assert.Equal(may, new SignUpLimits(Households: 1).MayCreateStartLink(households, open, mine));

    [Fact]
    public void StartLink_IsLimitedPerAccount()
    {
        var limits = new SignUpLimits(Households: 10, OpenStartLinks: 2);

        Assert.True(limits.MayCreateStartLink(0, 1, 1));
        Assert.False(limits.MayCreateStartLink(0, 2, 2));
    }

    [Theory]
    [InlineData(0, 0, 0, SignUpLimit.None)]
    [InlineData(0, 3, 3, SignUpLimit.OpenLinksOfAccount)]
    [InlineData(17, 3, 3, SignUpLimit.Households)]
    [InlineData(20, 0, 0, SignUpLimit.Households)]
    public void StartLinkLimit_NamesTheLimitThatStopsTheLink(int households, int open, int mine, SignUpLimit expected) =>
        Assert.Equal(expected, new SignUpLimits().StartLinkLimit(households, open, mine));

    [Fact]
    public void StartLinkLimit_TellsTheAccountsOwnLimit_FromTheAppsLimit()
    {
        var registry = Registry();
        var accounts = Accounts();
        var me = new Account { Id = "a1" };
        var limits = new SignUpLimits(Households: 5, OpenStartLinks: 1);

        _ = accounts.Invite("a1", newHousehold: "Nachbarn");
        Assert.Equal(SignUpLimit.OpenLinksOfAccount, HouseholdInvites.StartLinkLimit(me, accounts, registry, limits));
        Assert.Equal(SignUpLimit.None, HouseholdInvites.StartLinkLimit(new Account { Id = "a2" }, accounts, registry, limits));
        Assert.Equal(SignUpLimit.NotAllowed, HouseholdInvites.StartLinkLimit(new Account { Id = "a3", HouseholdId = "abcdefghij" }, accounts, registry, limits));
        for (var i = 0; i < 4; i++)
        {
            _ = registry.Index!.Create($"H{i}");
        }

        Assert.Equal(SignUpLimit.Households, HouseholdInvites.StartLinkLimit(me, accounts, registry, limits));
    }

    [Fact]
    public void Accounts_CountOpenInvitations()
    {
        var limits = new SignUpLimits(AccountsPerHousehold: 3);

        Assert.True(limits.MayInviteAccount(2, 0));
        Assert.False(limits.MayInviteAccount(2, 1));
    }

    [Fact]
    public void From_ReadsTheSection_AndKeepsDefaultsForMissingOrInvalidValues()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SignUp:Households"] = "5",
            ["SignUp:OpenStartLinks"] = "-1",
        }).Build();

        var limits = SignUpLimits.From(config);

        Assert.Equal(new SignUpLimits(Households: 5), limits);
    }

    [Fact]
    public void Join_CreatesNoHousehold_OnceTheLimitIsReached()
    {
        var registry = Registry();
        _ = registry.Index!.Create("Erster");
        var invitation = new Invitation("i", "h", "Kim", null, "a1", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(7), NewHousehold: "Zweiter");

        Assert.Null(HouseholdInvites.Join(invitation, registry, new SignUpLimits(Households: 1)));
        _ = Assert.Single(registry.Index.All());
        Assert.NotNull(HouseholdInvites.Join(invitation, registry, new SignUpLimits(Households: 2)));
    }

    [Fact]
    public void MayCreateStartLink_ChecksHouseholdOne_TheIndexAndTheOpenLinks()
    {
        var registry = Registry();
        var accounts = Accounts();
        var me = new Account { Id = "a1" };
        var limits = new SignUpLimits(Households: 2, OpenStartLinks: 1);

        Assert.True(HouseholdInvites.MayCreateStartLink(me, accounts, registry, limits));
        _ = accounts.Invite("a1", newHousehold: "Nachbarn");
        Assert.False(HouseholdInvites.MayCreateStartLink(me, accounts, registry, limits));
        Assert.True(HouseholdInvites.MayCreateStartLink(new Account { Id = "a2" }, accounts, registry, limits));
        _ = registry.Index!.Create("Zweiter");
        Assert.False(HouseholdInvites.MayCreateStartLink(new Account { Id = "a2" }, accounts, registry, limits));
        Assert.False(HouseholdInvites.MayCreateStartLink(new Account { Id = "a3", HouseholdId = "abcdefghij" }, accounts, registry, new SignUpLimits()));
    }

    [Fact]
    public void MayInviteAccount_CountsTheHouseholdsAccountsAndOpenLinks_NotDeviceLinks()
    {
        var accounts = Accounts();
        Assert.True(accounts.TryCreate(new Account { Id = "a1", Name = "Robin" }));
        var me = accounts.All().Single();
        var limits = new SignUpLimits(AccountsPerHousehold: 2);

        _ = accounts.Invite("a1", forAccountId: "a1");
        Assert.True(HouseholdInvites.MayInviteAccount(me, accounts, limits));
        _ = accounts.Invite("a1", "Sam");
        Assert.False(HouseholdInvites.MayInviteAccount(me, accounts, limits));
        // Another household's links do not count against this one.
        Assert.True(HouseholdInvites.MayInviteAccount(new Account { Id = "a9", HouseholdId = "abcdefghij" }, accounts, limits));
    }

    private HouseholdRegistry Registry() =>
        new(new HouseholdStores(HouseholdRegistry.HomeId, new HouseholdFolder(Path.Combine(_dir, "home")), TimeProvider.System),
            new HouseholdIndex(_dir, TimeProvider.System),
            (entry, dir) => new HouseholdStores(entry.Id, new HouseholdFolder(dir), TimeProvider.System));

    private AccountStore Accounts() => new(Path.Combine(_dir, AccountStore.FileName), TimeProvider.System);
}
