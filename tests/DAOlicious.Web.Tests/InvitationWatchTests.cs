using DAOlicious.Web.Accounts;

namespace DAOlicious.Web.Tests;

/// <summary>What the phone that shows an invitation's code learns about it.</summary>
public sealed class InvitationWatchTests : IDisposable
{
    private static readonly Account Host = new() { Id = "a1", Name = "Alex" };
    private static readonly Account Stranger = new() { Id = "a2", Name = "Kim", HouseholdId = "abcdefghij" };

    private readonly TestDataDir _dir = new("dao-watch-");
    private readonly MutableClock _clock = new();
    private readonly InvitationWatch _watch = new();
    private readonly AccountStore _accounts;

    public InvitationWatchTests()
    {
        _ = Directory.CreateDirectory(_dir);
        _accounts = new AccountStore(Path.Combine(_dir, "accounts.json"), _clock);
    }

    /// <inheritdoc/>
    public void Dispose() => _dir.Dispose();

    [Fact]
    public void OpenThenUsed()
    {
        var invitation = Invite();
        Assert.Equal(InvitationWatch.Open, State(invitation));

        _ = _accounts.RemoveInvitation(invitation.Id);
        _watch.Add(invitation);

        Assert.Equal(InvitationWatch.Used, State(invitation));
    }

    [Fact]
    public void EndedOrExpired_IsGone()
    {
        var ended = Invite();
        _ = _accounts.RemoveInvitation(ended.Id);
        Assert.Equal(InvitationWatch.Gone, State(ended));

        var expired = Invite();
        _clock.Now += AccountStore.InvitationLifetime;
        Assert.Equal(InvitationWatch.Gone, State(expired));
    }

    [Fact]
    public void AnotherHousehold_LearnsNothing()
    {
        var invitation = Invite();
        Assert.Equal(InvitationWatch.Gone, _watch.StateOf(invitation.Id, Stranger, _accounts));

        _watch.Add(invitation);
        Assert.Equal(InvitationWatch.Gone, _watch.StateOf(invitation.Id, Stranger, _accounts));
    }

    private Invitation Invite() => _accounts.FindInvitation(_accounts.Invite(Host.Id, "Robin"))!;

    private string State(Invitation invitation) => _watch.StateOf(invitation.Id, Host, _accounts);

    private sealed class MutableClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
