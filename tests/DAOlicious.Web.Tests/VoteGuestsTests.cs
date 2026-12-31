using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Guests;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>Guests vote too: guests of tonight's invitation join the vote's party.</summary>
public sealed class VoteGuestsTests : IDisposable
{
    /// <summary>18:00 in Zurich on Saturday 2026-12-12.</summary>
    private static readonly DateTimeOffset Evening = new(2026, 12, 12, 17, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Day = new(2026, 12, 12);
    private static readonly IntoleranceSettings Nothing = new(false, false, true);
    private static readonly IntoleranceSettings Histamine = Nothing with { HistamineActive = true };

    private readonly TestDataDir _dir = new("dao-vote-guests-");
    private readonly ProfileStore _people;
    private readonly MealPlanStore _plan;
    private readonly GuestInviteStore _invites;
    private readonly DishVoteStore _votes;
    private readonly AudienceResolver _audiences;
    private readonly GuestHost _host;
    private readonly VoteGuests _guests;
    private readonly FakeRecipeQuery _recipes = new();
    private readonly PersonProfile _luca;
    private readonly PersonProfile _robin;

    public VoteGuestsTests()
    {
        var folder = new HouseholdFolder(_dir);
        _people = new ProfileStore(folder.PathOf("profiles.json"), folder.Gate, () => Day);
        var groups = new GroupStore(folder.PathOf("groups.json"), folder.Gate);
        _plan = new MealPlanStore(folder);
        _invites = new GuestInviteStore(folder.PathOf(GuestInviteStore.FileName), TimeProvider.System, folder.Gate);
        _votes = new DishVoteStore(folder);
        _audiences = AudienceTestData.Resolver(_people, groups, Evening);
        _host = new GuestHost(_invites, _people, _plan, _votes, _audiences);
        _guests = new VoteGuests(_invites, _host, _audiences);
        _luca = _people.Save(ProfileStore.DefaultId, "Luca", Nothing);
        _robin = _people.Save(null, "Robin", Nothing);
        _recipes.Setup("shak", new RecipeDetail("shak", "Shakshuka", "manual", Verdict.Green, true,
            [new("4 Tomaten", "Tomate", 4, null, "Defining")],
            [new("Tomate", "Defining", "Avoid", ["HistamineLiberator"], false, "None", null, CanonicalName: "Tomate")], []));
        _recipes.Setup("pasta", new RecipeDetail("pasta", "Pasta mit Zucchini", "manual", Verdict.Green, false,
            [new("1 Zucchini", "Zucchini", 1, null, "Defining")], [], []));
    }

    /// <inheritdoc/>
    public void Dispose() => _dir.Dispose();

    private PersonProfile Guest(string name, IntoleranceSettings settings, MealSlot meal = MealSlot.Dinner)
    {
        var (invite, _) = _invites.Open(Day, meal, "Luca", "de");
        return _host.Answer(invite, null, name, settings, [], keep: false, name)!;
    }

    private DishVote Start() => _votes.Start(Day, MealSlot.Dinner, AudienceResolver.AllKey, ["shak", "pasta"], null, Evening, Day);

    private string? Cast(DishVote vote, string personId, string recipeId) =>
        VoteEndpoints.Cast(vote, _guests.PartyOf(vote), personId, recipeId, _recipes, _plan, _votes, _guests, TimeProvider.System, Day, ContentLanguage.Original);

    [Fact]
    public void Party_IsTheHouseholdsAlone_WithoutGuests()
    {
        var vote = Start();

        Assert.Equal([_luca.Id, _robin.Id], _guests.PartyOf(vote).People.Select(p => p.Id));
    }

    [Fact]
    public void Party_TakesTheGuestsOfThatMeal_AndDropsOneWhoWithdraws()
    {
        var lena = Guest("Lena", Histamine);
        _ = Guest("Tom", Nothing, MealSlot.Lunch);
        var vote = Start();

        Assert.Equal([_luca.Id, _robin.Id, lena.Id], _guests.PartyOf(vote).People.Select(p => p.Id));
        Assert.Equal(AudienceResolver.AllKey, vote.PartyKey);

        Assert.True(_host.Remove(_invites.For(Day, MealSlot.Dinner)!, lena.Id));
        Assert.Equal([_luca.Id, _robin.Id], _guests.PartyOf(vote).People.Select(p => p.Id));
    }

    [Fact]
    public void Voters_OnTheHouseholdsDevices_NeverIncludeGuests()
    {
        _ = Guest("Lena", Histamine);

        var voters = VoteEndpoints.Voters(null, _guests.PartyOf(Start()));

        Assert.Equal([_luca.Id, _robin.Id], voters.Select(p => p.Id));
    }

    [Fact]
    public void GuestsBallot_OnlyForADishThatSuitsThemToo()
    {
        var lena = Guest("Lena", Histamine);
        var vote = Start();

        Assert.Equal(VoteEndpoints.NotCast, Cast(vote, lena.Id, "shak"));
        Assert.Null(Cast(vote, lena.Id, "pasta"));
        Assert.Equal("pasta", _votes.Find(Day, MealSlot.Dinner, Day)!.Ballots[lena.Id]);
    }

    [Fact]
    public void AGuestWhoWithdraws_TakesTheirBallotAlong()
    {
        var lena = Guest("Lena", Histamine);
        var vote = Start();
        Assert.Null(Cast(vote, lena.Id, "pasta"));
        Assert.Null(Cast(vote, _luca.Id, "pasta"));

        Assert.True(_host.Remove(_invites.For(Day, MealSlot.Dinner)!, lena.Id));

        Assert.Equal([_luca.Id], _votes.Find(Day, MealSlot.Dinner, Day)!.Ballots.Keys);
    }

    [Fact]
    public void LastBallot_OfAGuest_Decides_AndTheGuestSitsAtTheDish()
    {
        var lena = Guest("Lena", Histamine);
        var vote = Start();
        Assert.Null(Cast(vote, _luca.Id, "pasta"));
        Assert.Null(Cast(vote, _robin.Id, "pasta"));
        Assert.True(_votes.Find(Day, MealSlot.Dinner, Day)!.IsOpen); // the guest has not voted yet

        Assert.Null(Cast(vote, lena.Id, "pasta"));

        var ended = _votes.Find(Day, MealSlot.Dinner, Day)!;
        Assert.Equal("pasta", ended.Winner);
        Assert.Equal(3, ended.Outcome!.Counted);
        var dinner = _plan.GetAll().Single();
        Assert.Equal($"{_luca.Id},{_robin.Id},{lena.Id}", dinner.AudienceKey);
        Assert.True(_guests.IsPartyOf(ended, dinner.AudienceKey));

        // The guest leaves: the dish gets the vote's own party back, still recognised as the vote's.
        Assert.True(_host.Remove(_invites.For(Day, MealSlot.Dinner)!, lena.Id));
        Assert.Equal(AudienceResolver.AllKey, _plan.GetAll().Single().AudienceKey);
        Assert.True(_guests.IsPartyOf(ended, AudienceResolver.AllKey));
        Assert.False(_guests.IsPartyOf(ended, _luca.Id));
    }

    [Fact]
    public void Seat_WithoutAnInvitation_ChangesNothing()
    {
        Assert.True(_plan.Add(Day, MealSlot.Dinner, "pasta", "Pasta", AudienceResolver.AllKey, Day));

        _host.Seat(Day, MealSlot.Dinner);

        Assert.Equal(AudienceResolver.AllKey, _plan.GetAll().Single().AudienceKey);
        Assert.Empty(_invites.GetAll());
    }
}
