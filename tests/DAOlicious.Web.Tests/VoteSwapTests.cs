using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;
using Microsoft.AspNetCore.Http;

namespace DAOlicious.Web.Tests;

/// <summary>Swapping a candidate of tonight's vote (docs/features/dish-vote.md, decision 3): the store and the pick mode.</summary>
public sealed class VoteSwapTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 9);
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 17, 0, 0, TimeSpan.Zero);
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-swap-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private static DefaultHttpContext WithCookie(string? value)
    {
        var ctx = new DefaultHttpContext();
        if (value is not null)
        {
            ctx.Request.Headers.Cookie = $"{VoteSwap.Cookie}={Uri.EscapeDataString(value)}";
        }

        return ctx;
    }

    [Fact]
    public void Swap_ReplacesInPlace_AndClearsOnlyThatCandidatesBallots()
    {
        var store = new DishVoteStore(new HouseholdFolder(_dir));
        var vote = store.Start(Today, MealSlot.Dinner, "alle", ["a", "b", "c"], null, Now, Today);
        _ = store.Cast(vote.Id, "p1", "b", Today);
        _ = store.Cast(vote.Id, "p2", "c", Today);

        var swapped = store.Swap(vote.Id, "b", "d", Today);

        Assert.NotNull(swapped);
        Assert.Equal(["a", "d", "c"], swapped.Candidates);
        Assert.False(swapped.Ballots.ContainsKey("p1"));
        Assert.Equal("c", swapped.Ballots["p2"]);
        Assert.Equal(swapped.Candidates, new DishVoteStore(new HouseholdFolder(_dir)).Find(Today, MealSlot.Dinner, Today)!.Candidates);
    }

    [Fact]
    public void Swap_RefusesUnknownCandidates_Duplicates_AndEndedVotes()
    {
        var store = new DishVoteStore(new HouseholdFolder(_dir));
        var vote = store.Start(Today, MealSlot.Dinner, "alle", ["a", "b"], null, Now, Today);

        Assert.Null(store.Swap(vote.Id, "x", "d", Today));
        Assert.Null(store.Swap(vote.Id, "a", "b", Today));
        Assert.Null(store.Swap("other", "a", "d", Today));

        _ = store.End(vote.Id, _ => new VoteSettlement(true, null), Now, Today);
        Assert.Null(store.Swap(vote.Id, "a", "d", Today));
        Assert.Equal(["a", "b"], store.Find(Today, MealSlot.Dinner, Today)!.Candidates);
    }

    [Fact]
    public void Active_NeedsTheOpenVoteAndAStillListedCandidate()
    {
        var store = new DishVoteStore(new HouseholdFolder(_dir));
        var vote = store.Start(Today, MealSlot.Dinner, "alle", ["a", "b"], null, Now, Today);

        Assert.Null(VoteSwap.Active(WithCookie(null), store, Today));
        Assert.Null(VoteSwap.Active(WithCookie("other|a"), store, Today));
        Assert.Null(VoteSwap.Active(WithCookie($"{vote.Id}|x"), store, Today));
        Assert.Equal((vote.Id, "a"), VoteSwap.Active(WithCookie($"{vote.Id}|a"), store, Today) is var (v, r) ? (v.Id, r) : default);

        // Once swapped, the cookie's candidate is gone: the pick mode ends by itself.
        _ = store.Swap(vote.Id, "a", "d", Today);
        Assert.Null(VoteSwap.Active(WithCookie($"{vote.Id}|a"), store, Today));
    }

    [Fact]
    public void MaySwap_OnlyTheStarter_OrAnyoneWithoutAccounts()
    {
        var anonymous = new DishVote("v", Today, MealSlot.Dinner, "alle", ["a", "b"], new Dictionary<string, string>(), null, Now);
        var byAccount = anonymous with { StartedBy = "acc-1" };

        Assert.True(VoteSwap.MaySwap(new DefaultHttpContext(), anonymous));
        Assert.False(VoteSwap.MaySwap(new DefaultHttpContext(), byAccount));
        Assert.False(VoteSwap.MaySwap(new DefaultHttpContext(), anonymous with { EndedAt = Now }));
    }
}
