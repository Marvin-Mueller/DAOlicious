using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Http;

namespace DAOlicious.Web.Tests;

/// <summary>"Today for" set by the week plan and the habit: when it counts, and for which day.</summary>
public sealed class PartyStartWebTests : IDisposable
{
    private static readonly DateOnly Today = new(2027, 1, 29);

    private readonly TestDataDir _dir = new("dao-party-start-");
    private readonly ProfileStore _people;
    private readonly GroupStore _groups;
    private readonly MealPlanStore _plan;
    private readonly CookedStore _cooked;
    private readonly PersonProfile _luca;
    private readonly PersonProfile _robin;
    private readonly PersonProfile _mia;
    private readonly string _home;

    public PartyStartWebTests()
    {
        var folder = new HouseholdFolder(_dir);
        _people = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        _groups = new GroupStore(Path.Combine(_dir, "groups.json"));
        _plan = new MealPlanStore(folder);
        _cooked = new CookedStore(folder);
        _luca = _people.Save(ProfileStore.DefaultId, "Luca", IntoleranceSettings.Default);
        _robin = _people.Save(null, "Robin", IntoleranceSettings.Default);
        _mia = _people.Save(null, "Mia", IntoleranceSettings.Default);
        _people.SetVisitor(_mia.Id, visitor: true);
        _home = _groups.Save(null, "Haushalt", [_luca.Id, _robin.Id], isDefault: true).Id;
    }

    /// <inheritdoc/>
    public void Dispose() => _dir.Dispose();

    private AudienceResolver Resolver(int hour = 12) => new(
        _people, _groups, new At(new DateTimeOffset(Today.ToDateTime(new TimeOnly(hour, 0)), TimeSpan.FromHours(1))), AudienceZone.Find("Europe/Zurich"), _plan, _cooked);

    private static DefaultHttpContext Request(string? chosen = null)
    {
        var context = new DefaultHttpContext();
        if (chosen is not null)
        {
            context.Request.Headers.Cookie = $"{AudienceResolver.CookieName}={chosen}";
        }

        return context;
    }

    private void Plan(DateOnly day, string party) => Assert.True(_plan.Add(day, MealSlot.Dinner, "r", "Dish", party, Today));

    private static IEnumerable<string> Names(ActiveAudience audience) => audience.People.Select(p => p.Name);

    [Fact]
    public void ThePlanBringsSomebodyAlong_UntilAChoiceByHand()
    {
        Plan(Today, $"{_home},{_mia.Id}");

        Assert.Equal(["Luca", "Robin", "Mia"], Names(Resolver().Resolve(Request())));
        Assert.Equal(["Luca"], Names(Resolver().Resolve(Request(_luca.Id))));
        Assert.Null(Resolver().TodaysStart(Request(_luca.Id)));
    }

    [Fact]
    public void AChoiceOfSomebodyWhoIsGone_IsNone()
    {
        Plan(Today, $"{_home},{_mia.Id}");

        Assert.Equal(["Luca", "Robin", "Mia"], Names(Resolver().Resolve(Request("weg"))));
    }

    [Fact]
    public void ASmallerPlan_KeepsEverybodysIntolerances()
    {
        Plan(Today, _luca.Id);

        Assert.Equal(["Luca", "Robin"], Names(Resolver().Resolve(Request())));
        Assert.Equal(["Robin"], Resolver().TodaysStart(Request())!.Away.Select(p => p.Name));
    }

    [Fact]
    public void AfterMidnight_TheEveningsTableStillStands()
    {
        Plan(Today.AddDays(-1), $"{_home},{_mia.Id}");

        Assert.Contains("Mia", Names(Resolver(hour: 2).Resolve(Request())));
        Assert.DoesNotContain("Mia", Names(Resolver(hour: 5).Resolve(Request())));
    }

    [Fact]
    public void TodaysVisitor_IsNotPlannedInForAnotherDay()
    {
        Plan(Today, $"{_home},{_mia.Id}");
        var resolver = Resolver();

        Assert.Equal(_home, resolver.ForDay(Request(), Today.AddDays(2)).Key);
        Assert.Equal(_luca.Id, resolver.ForDay(Request(_luca.Id), Today.AddDays(2)).Key);
        // Dishes for both days suit Mia too; for the later ones alone she does not count.
        Assert.Contains("Mia", Names(resolver.ForDays(Request(), [Today, Today.AddDays(1)])));
        Assert.Equal(_home, resolver.ForDays(Request(), [Today.AddDays(1), Today.AddDays(2)]).Key);
    }

    [Fact]
    public void GuestsOfAMeal_AreNotCarriedToAnother()
    {
        var guest = _people.SaveGuest(null, "Gast", IntoleranceSettings.Default, [], new GuestVisit("i", Today))!;
        Plan(Today, $"{_home},{guest.Id}");
        var resolver = Resolver();
        var table = resolver.Resolve(Request());
        Assert.Contains("Gast", Names(table));

        Assert.Equal(["Luca", "Robin"], Names(resolver.WithoutGuests(table)));
        var home = resolver.Resolve(_home);
        Assert.Same(home, resolver.WithoutGuests(home));
    }

    [Fact]
    public void AStoredPage_DoesNotOutliveTheDay_WhileSomebodyJoinsWithinAWeek()
    {
        Assert.False(Resolver().ChangesWithTheDay(Request()));

        Plan(Today.AddDays(3), $"{_home},{_mia.Id}");

        Assert.True(Resolver().ChangesWithTheDay(Request()));
        Assert.False(Resolver().ChangesWithTheDay(Request(_luca.Id)));
    }

    private sealed class At(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now.ToUniversalTime();
    }
}
