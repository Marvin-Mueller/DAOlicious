using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Guests;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>Guest invitations (docs/features/guests.md): link store, dated guests, party of the meal, deletion.</summary>
public sealed class GuestInviteTests : IDisposable
{
    /// <summary>12:00 in Zurich on Saturday 2026-12-12.</summary>
    private static readonly DateTimeOffset Noon = new(2026, 12, 12, 11, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Day = new(2026, 12, 12);

    private readonly TestDataDir _dir = new("dao-guests-");
    private readonly HouseholdFolder _folder;
    private readonly ProfileStore _people;
    private readonly GroupStore _groups;
    private readonly MealPlanStore _plan;
    private readonly GuestInviteStore _invites;
    private readonly DishVoteStore _votes;
    private readonly PersonProfile _luca;
    private readonly PersonProfile _robin;

    public GuestInviteTests()
    {
        _folder = new HouseholdFolder(_dir);
        _people = new ProfileStore(_folder.PathOf("profiles.json"), _folder.Gate, () => Day);
        _groups = new GroupStore(_folder.PathOf("groups.json"), _folder.Gate);
        _plan = new MealPlanStore(_folder);
        _invites = new GuestInviteStore(_folder.PathOf(GuestInviteStore.FileName), TimeProvider.System, _folder.Gate);
        _votes = new DishVoteStore(_folder);
        _luca = _people.Save(ProfileStore.DefaultId, "Luca", IntoleranceSettings.Default);
        _robin = _people.Save(null, "Robin", IntoleranceSettings.Default);
    }

    /// <inheritdoc/>
    public void Dispose() => _dir.Dispose();

    private GuestHost Host(DateTimeOffset? now = null) =>
        new(_invites, _people, _plan, _votes, AudienceTestData.Resolver(_people, _groups, now ?? Noon));

    private static readonly string[] GuestIds = ["g1", "g2"];

    private static IntoleranceSettings Histamine => IntoleranceSettings.Default with { HistamineActive = true };

    [Fact]
    public void Open_StoresOnlyTheHash_AndANewLinkReplacesTheOldToken()
    {
        var (invite, token) = _invites.Open(Day, MealSlot.Dinner, "Robin", "de");

        Assert.DoesNotContain(token, File.ReadAllText(_invites.FilePath), StringComparison.Ordinal);
        Assert.Equal(invite.Id, _invites.Find(token)?.Id);
        Assert.Null(_invites.Find(token[..^1]));
        Assert.Null(_invites.Find(null));

        var (again, newToken) = _invites.Open(Day, MealSlot.Dinner, "Robin", "de");
        Assert.Equal(invite.Id, again.Id);
        Assert.Null(_invites.Find(token));
        Assert.Equal(invite.Id, _invites.Find(newToken)?.Id);
        _ = Assert.Single(_invites.GetAll());
    }

    [Fact]
    public void PlanMenu_AddsTheCourses_ForTheHostsPeopleAndTheGuests_AndGivesThemBackWhenGuestsLeave()
    {
        var (invite, _) = _invites.Open(Day, MealSlot.Dinner, "Robin", "de");
        var host = Host();
        var lena = host.Answer(invite, null, "Lena", Histamine, [], keep: false, "hash")!;

        var planned = host.PlanMenu(invite, [("starter", "Salat"), ("main", "Risotto"), ("dessert", "Sorbet")], _luca.Id);

        Assert.Equal(3, planned);
        var dishes = _plan.GetAll().Where(m => m.Day == Day && m.Meal == MealSlot.Dinner).ToList();
        Assert.Equal(["starter", "main", "dessert"], dishes.Select(d => d.RecipeId));
        Assert.All(dishes, d => Assert.Equal($"{_luca.Id},{lena.Id}", d.AudienceKey));

        Assert.True(host.Remove(_invites.GetAll().Single(), lena.Id));
        Assert.All(_plan.GetAll(), d => Assert.Equal(_luca.Id, d.AudienceKey));
        Assert.Null(Host(Noon.AddDays(1)).PlanMenu(_invites.GetAll().Single(), [("late", "Zu spät")], _luca.Id));
    }

    [Fact]
    public void Answer_SavesADatedGuest_AndAddsThemToTheDishesOfThatMeal()
    {
        Assert.True(_plan.Add(Day, MealSlot.Dinner, "r1", "Risotto", AudienceResolver.AllKey, Day));
        Assert.True(_plan.Add(Day, MealSlot.Lunch, "r2", "Suppe", AudienceResolver.AllKey, Day));
        var (invite, _) = _invites.Open(Day, MealSlot.Dinner, "Robin", "de");

        var lena = Host().Answer(invite, null, "Lena", Histamine, ["Oliven"], keep: false, "hash");

        Assert.NotNull(lena);
        Assert.Equal(new GuestVisit(invite.Id, Day, false, "hash"), lena.Guest);
        var dinner = _plan.GetAll().Single(m => m.Meal == MealSlot.Dinner);
        Assert.Equal($"{_luca.Id},{_robin.Id},{lena.Id}", dinner.AudienceKey);
        Assert.Equal(AudienceResolver.AllKey, _plan.GetAll().Single(m => m.Meal == MealSlot.Lunch).AudienceKey);
        Assert.Equal([lena.Id], _invites.GetAll().Single().Answers);
    }

    [Fact]
    public void LastGuestLeaving_GivesTheDishItsOwnPartyBack_UnlessTheHostChangedIt()
    {
        Assert.True(_plan.Add(Day, MealSlot.Dinner, "r1", "Risotto", AudienceResolver.AllKey, Day));
        Assert.True(_plan.Add(Day, MealSlot.Dinner, "r3", "Dessert", AudienceResolver.AllKey, Day));
        var (invite, _) = _invites.Open(Day, MealSlot.Dinner, "Robin", "de");
        var host = Host();
        var lena = host.Answer(invite, null, "Lena", Histamine, [], false, "a")!;
        var tom = host.Answer(invite, null, "Tom", IntoleranceSettings.Default, [], false, "b")!;
        var dessert = _plan.GetAll().Single(m => m.RecipeId == "r3");
        _plan.SetParties(new Dictionary<string, string> { [dessert.Id] = _luca.Id }, Day);

        Assert.True(host.Remove(invite, lena.Id));
        Assert.Equal($"{_luca.Id},{_robin.Id},{tom.Id}", _plan.GetAll().Single(m => m.RecipeId == "r1").AudienceKey);
        Assert.True(host.Remove(invite, tom.Id));

        Assert.Equal(AudienceResolver.AllKey, _plan.GetAll().Single(m => m.RecipeId == "r1").AudienceKey);
        Assert.Equal(_luca.Id, _plan.GetAll().Single(m => m.RecipeId == "r3").AudienceKey);
        Assert.DoesNotContain(_people.GetAll(), p => p.Guest is not null);
    }

    [Fact]
    public void Everyone_MeansTheHousehold_NotTheGuests()
    {
        var (invite, _) = _invites.Open(Day, MealSlot.Dinner, "", null);
        _ = Host().Answer(invite, null, "Lena", Histamine, [], false, "a");

        var everyone = AudienceTestData.Resolver(_people, _groups, Noon).Resolve(AudienceResolver.AllKey);

        Assert.True(everyone.IsEveryone);
        Assert.Equal([_luca.Id, _robin.Id], everyone.People.Select(p => p.Id));
    }

    [Fact]
    public void ClosedOrFullLinks_TakeNoAnswer()
    {
        var (invite, _) = _invites.Open(Day, MealSlot.Dinner, "", null);
        var host = Host();
        host.End(invite);
        Assert.Null(host.Answer(invite, null, "Lena", Histamine, [], false, "a"));

        var (past, _) = _invites.Open(Day.AddDays(-1), MealSlot.Dinner, "", null);
        Assert.Null(host.Answer(past, null, "Lena", Histamine, [], false, "a"));

        var (open, _) = _invites.Open(Day, MealSlot.Lunch, "", null);
        for (var i = 0; i < Portions.MaxGuests; i++)
        {
            Assert.NotNull(host.Answer(open, null, $"Gast {i}", Histamine, [], false, $"h{i}"));
        }

        Assert.Null(host.Answer(open, null, "Zu viel", Histamine, [], false, "x"));
    }

    [Fact]
    public void SaveGuest_NeverOverwritesAHouseholdPerson()
    {
        var visit = new GuestVisit("i1", Day);

        Assert.Null(_people.SaveGuest(_robin.Id, "Hacked", Histamine, [], visit));
        Assert.Equal("Robin", _people.Find(_robin.Id)?.Name);
    }

    [Fact]
    public void GuestsWhoseMealIsOver_AreGoneForReaders_AndSweptWithTheirInvitation()
    {
        var yesterday = Day.AddDays(-1);
        var (old, _) = _invites.Open(yesterday, MealSlot.Dinner, "", null);
        var gone = _people.SaveGuest(null, "Lena", Histamine, [], new GuestVisit(old.Id, yesterday))!;
        var kept = _people.SaveGuest(null, "Tom", Histamine, [], new GuestVisit(old.Id, yesterday, Keep: true))!;
        var keptLong = _people.SaveGuest(null, "Ida", Histamine, [], new GuestVisit(old.Id, Day.AddDays(-9), Keep: true))!;

        Assert.DoesNotContain(_people.GetAll(), p => p.Id == gone.Id || p.Id == keptLong.Id);
        Assert.Contains(_people.GetAll(), p => p.Id == kept.Id);
        Assert.True(kept.Guest!.AwaitsKeepDecision(Day));

        GuestHost.Sweep(_invites, _people, _votes, Day);

        Assert.DoesNotContain(gone.Id, File.ReadAllText(_people.FilePath), StringComparison.Ordinal);
        Assert.Empty(_invites.GetAll());
        Assert.True(_people.KeepGuest(kept.Id));
        Assert.Null(_people.Find(kept.Id)?.Guest);
    }

    [Fact]
    public void AGuestsPicksInVotes_GoWithTheGuest()
    {
        var yesterday = Day.AddDays(-1);
        var (old, _) = _invites.Open(yesterday, MealSlot.Dinner, "", null);
        var gone = _people.SaveGuest(null, "Lena", Histamine, [], new GuestVisit(old.Id, yesterday))!;
        var kept = _people.SaveGuest(null, "Tom", Histamine, [], new GuestVisit(old.Id, yesterday, Keep: true))!;
        var vote = _votes.Start(yesterday, MealSlot.Dinner, "alle", ["pasta", "suppe"], null, Noon, yesterday);
        foreach (var id in (string[])[gone.Id, kept.Id, _luca.Id])
        {
            Assert.NotNull(_votes.Cast(vote.Id, id, "pasta", yesterday));
        }

        GuestHost.Sweep(_invites, _people, _votes, Day);
        Assert.Equal([kept.Id, _luca.Id], _votes.Past(Day).Single().Ballots.Keys);

        Assert.True(GuestHost.Decide(_folder, _people, _votes, kept.Id, keep: false));
        Assert.Equal([_luca.Id], _votes.Past(Day).Single().Ballots.Keys);
    }

    [Fact]
    public void OldVotes_GoWithoutAnotherVote()
    {
        var old = Day.AddDays(-MealPlanStore.KeepDays - 1);
        var last = old.AddDays(1);
        foreach (var day in (DateOnly[])[old, last])
        {
            var vote = _votes.Start(day, MealSlot.Dinner, "alle", ["pasta", "suppe"], null, Noon, day);
            Assert.NotNull(_votes.Cast(vote.Id, _luca.Id, "pasta", day));
        }

        GuestHost.Sweep(_invites, _people, _votes, Day);

        var stored = File.ReadAllText(_votes.FilePath);
        Assert.DoesNotContain(MealPlanEndpoints.Iso(old), stored, StringComparison.Ordinal);
        Assert.Contains(MealPlanEndpoints.Iso(last), stored, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{ not a list")]
    [InlineData(null)]
    public void WhileThePeopleCannotBeRead_NobodysPicksGo(string? people)
    {
        var vote = _votes.Start(Day, MealSlot.Dinner, "alle", ["pasta", "suppe"], null, Noon, Day);
        Assert.NotNull(_votes.Cast(vote.Id, _luca.Id, "pasta", Day));
        File.Delete(_people.FilePath);
        if (people is not null)
        {
            File.WriteAllText(_people.FilePath, people);
        }

        GuestHost.Sweep(_invites, _people, _votes, Day);

        Assert.Equal([_luca.Id], _votes.Find(Day, MealSlot.Dinner, Day)!.Ballots.Keys);
    }

    [Fact]
    public void Decide_KeepMakesTheGuestAHouseholdPerson_WhoCountsForEveryone()
    {
        var (old, _) = _invites.Open(Day.AddDays(-1), MealSlot.Dinner, "", null);
        var tom = _people.SaveGuest(null, "Tom", Histamine, [], new GuestVisit(old.Id, Day.AddDays(-1), Keep: true))!;
        var resolver = AudienceTestData.Resolver(_people, _groups, Noon);
        Assert.DoesNotContain(resolver.Resolve(AudienceResolver.AllKey).People, p => p.Id == tom.Id);

        Assert.True(GuestHost.Decide(_folder, _people, _votes, tom.Id, keep: true));

        Assert.Null(_people.Find(tom.Id)?.Guest);
        Assert.Contains(resolver.Resolve(AudienceResolver.AllKey).People, p => p.Id == tom.Id);
        Assert.False(GuestHost.Decide(_folder, _people, _votes, _robin.Id, keep: true));
    }

    [Fact]
    public void Decide_DeleteRemovesOnlyGuests_NeverAHouseholdPerson()
    {
        var (old, _) = _invites.Open(Day.AddDays(-1), MealSlot.Dinner, "", null);
        var tom = _people.SaveGuest(null, "Tom", Histamine, [], new GuestVisit(old.Id, Day.AddDays(-1), Keep: true))!;

        Assert.False(GuestHost.Decide(_folder, _people, _votes, _robin.Id, keep: false));
        Assert.False(GuestHost.Decide(_folder, _people, _votes, _luca.Id, keep: false));
        Assert.True(GuestHost.Decide(_folder, _people, _votes, tom.Id, keep: false));

        Assert.Null(_people.Find(tom.Id));
        Assert.NotNull(_people.Find(_robin.Id));
        Assert.NotNull(_people.Find(_luca.Id));
    }

    [Fact]
    public void ReplacedLink_TakesNoNewAnswers_ButTheGuestWhoAnsweredCanStillChange()
    {
        var (invite, first) = _invites.Open(Day, MealSlot.Dinner, "Robin", "de");
        var lena = Host().Answer(invite, null, "Lena", Histamine, [], keep: false, "hash")!;

        var (_, second) = _invites.Open(Day, MealSlot.Dinner, "Robin", "de");

        Assert.Null(_invites.Find(first));
        Assert.Equal((invite.Id, false), _invites.Lookup(first) is { } old ? (old.Invite.Id, old.Current) : default);
        Assert.Equal((invite.Id, true), _invites.Lookup(second) is { } now ? (now.Invite.Id, now.Current) : default);
        var changed = Host().Answer(_invites.Lookup(first)!.Value.Invite, lena.Id, "Lena B.", Histamine, [], keep: false, "hash");
        Assert.Equal("Lena B.", changed?.Name);
        _ = Assert.Single(_invites.GetAll()[0].Answers);
    }

    [Fact]
    public void EndedLink_TakesNoNewAnswers_ButLetsAnAnsweredGuestChangeUntilTheMeal()
    {
        var (invite, _) = _invites.Open(Day, MealSlot.Dinner, "Robin", "de");
        var lena = Host().Answer(invite, null, "Lena", Histamine, [], keep: false, "hash")!;
        Host().End(invite);

        Assert.Null(Host().Answer(invite, null, "Kim", Histamine, [], keep: false, "other"));
        Assert.Equal("Lena B.", Host().Answer(invite, lena.Id, "Lena B.", Histamine, [], keep: false, "hash")?.Name);
        Assert.Null(Host(Noon.AddDays(1)).Answer(invite, lena.Id, "Lena C.", Histamine, [], keep: false, "hash"));
        Assert.Null(Host().Answer(invite, _robin.Id, "Hacked", Histamine, [], keep: false, "hash"));
    }

    [Fact]
    public void DishPlannedByHand_AfterGuestsAnswered_SeatsThemToo_AndGivesItsPartyBackWhenTheyLeave()
    {
        var (invite, _) = _invites.Open(Day, MealSlot.Dinner, "Robin", "de");
        var host = Host();
        var lena = host.Answer(invite, null, "Lena", Histamine, [], keep: false, "hash")!;

        Assert.True(host.Plan(Day, MealSlot.Dinner, "r1", "Risotto", AudienceResolver.AllKey, Day));
        Assert.True(host.Plan(Day, MealSlot.Lunch, "r2", "Suppe", _luca.Id, Day));

        Assert.Equal($"{_luca.Id},{_robin.Id},{lena.Id}", _plan.GetAll().Single(m => m.RecipeId == "r1").AudienceKey);
        Assert.Equal(_luca.Id, _plan.GetAll().Single(m => m.RecipeId == "r2").AudienceKey);

        Assert.True(host.Remove(_invites.GetAll().Single(), lena.Id));
        Assert.Equal(AudienceResolver.AllKey, _plan.GetAll().Single(m => m.RecipeId == "r1").AudienceKey);
    }

    [Fact]
    public void PlanningTheSameDishAgain_IsTheHostsNewChoice_AndKeepsTheGuests()
    {
        var (invite, _) = _invites.Open(Day, MealSlot.Dinner, "Robin", "de");
        var host = Host();
        var lena = host.Answer(invite, null, "Lena", Histamine, [], keep: false, "hash")!;
        Assert.True(host.Plan(Day, MealSlot.Dinner, "r1", "Risotto", AudienceResolver.AllKey, Day));

        Assert.True(host.Plan(Day, MealSlot.Dinner, "r1", "Risotto", _luca.Id, Day));

        Assert.Equal($"{_luca.Id},{lena.Id}", _plan.GetAll().Single().AudienceKey);
        Assert.True(host.Remove(_invites.GetAll().Single(), lena.Id));
        Assert.Equal(_luca.Id, _plan.GetAll().Single().AudienceKey);
    }

    [Fact]
    public void MovingADish_LeavesTheOldGuestsBehind_AndTakesTheNewOnesAlong()
    {
        var (dinner, _) = _invites.Open(Day, MealSlot.Dinner, "Robin", "de");
        var (lunch, _) = _invites.Open(Day.AddDays(1), MealSlot.Lunch, "Robin", "de");
        var host = Host();
        var lena = host.Answer(dinner, null, "Lena", Histamine, [], keep: false, "a")!;
        var tom = host.Answer(lunch, null, "Tom", IntoleranceSettings.Default, [], keep: false, "b")!;
        Assert.True(host.Plan(Day, MealSlot.Dinner, "r1", "Risotto", AudienceResolver.AllKey, Day));
        var dish = _plan.GetAll().Single();

        Assert.Equal(PlanMoveResult.Moved, host.Move(dish.Id, Day.AddDays(1), MealSlot.Lunch, Day).Result);

        Assert.Equal($"{_luca.Id},{_robin.Id},{tom.Id}", _plan.GetAll().Single().AudienceKey);
        Assert.Empty(_invites.For(Day, MealSlot.Dinner)!.Parties);
        Assert.Equal([lena.Id], _invites.For(Day, MealSlot.Dinner)!.Answers);

        Assert.Equal(PlanMoveResult.Moved, host.Move(dish.Id, Day.AddDays(2), MealSlot.Dinner, Day).Result);
        Assert.Equal(AudienceResolver.AllKey, _plan.GetAll().Single().AudienceKey);
    }

    [Theory]
    [InlineData("alle", "alle", 0, "alle")]
    [InlineData("alle", "alle", 1, "a,b,g1")]
    [InlineData("alle", "a,b,g1", 0, "alle")]
    [InlineData("alle", "a,b,g1", 2, "a,b,g1,g2")]
    public void Parties_FollowTheGuests(string before, string written, int guests, string expected)
    {
        var note = new GuestParty(before, written);
        var ids = GuestIds.Take(guests).ToList();

        Assert.Equal(expected, GuestParties.Next(note, written, ["a", "b"], ids));
        Assert.Null(GuestParties.Next(note, "a", ["a", "b"], ids));
    }
}
