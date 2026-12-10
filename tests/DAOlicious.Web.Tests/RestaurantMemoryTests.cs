using DAOlicious.Domain;
using DAOlicious.Web.EatingOut;
using DAOlicious.Web.Household;

namespace DAOlicious.Web.Tests;

/// <summary>Restaurant memory (wish 46b, docs/features/restaurant-memory.md): store and pure read model.</summary>
public sealed class RestaurantMemoryTests : IDisposable
{
    private static readonly DateOnly Day1 = new(2026, 11, 28);
    private static readonly DateOnly Day2 = new(2026, 12, 5);
    private static readonly PersonProfile Mia = new("mia", "Mia", IntoleranceSettings.Default);
    private static readonly PersonProfile Ben = new("ben", "Ben", IntoleranceSettings.Default);
    private readonly string _dir = Directory.CreateTempSubdirectory("dao-restaurants-").FullName;

    /// <inheritdoc/>
    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private RestaurantStore Store() => new(new HouseholdFolder(_dir));

    [Fact]
    public void Add_CleansNameAndPlace_RefusesEmptyName()
    {
        var store = Store();
        Assert.Null(store.Add("   ", "Zürich"));

        var added = store.Add("  Da   Mario ", " ");

        Assert.NotNull(added);
        var only = Assert.Single(Store().All());
        Assert.Equal("Da Mario", only.Name);
        Assert.Null(only.Place);
        Assert.Equal(new string('x', RestaurantStore.MaxNameLength), Store().Add(new string('x', 99), null)!.Name);
    }

    [Fact]
    public void All_LastVisitFirst_ThenNeverVisitedByName()
    {
        var store = Store();
        var zebra = store.Add("Zebra", null)!;
        var alpha = store.Add("Alpha", null)!;
        var old = store.Add("Old", null)!;
        var recent = store.Add("Recent", null)!;
        _ = store.AddVisit(old.Id, Day1, [("mia", "Risotto")]);
        _ = store.AddVisit(recent.Id, Day2, [("mia", "Sushi")]);

        Assert.Equal([recent.Id, old.Id, alpha.Id, zebra.Id], store.All().Select(r => r.Id));
    }

    [Fact]
    public void AddVisit_KeepsOnlyPeopleWithADish_AndRefusesAnEmptyVisit()
    {
        var store = Store();
        var place = store.Add("Da Mario", "Zürich")!;

        Assert.Null(store.AddVisit(place.Id, Day1, [("mia", " "), ("ben", null)]));
        Assert.Null(store.AddVisit("nope", Day1, [("mia", "Risotto")]));
        var visit = store.AddVisit(place.Id, Day1, [("mia", " Risotto "), ("ben", ""), ("mia", "Pizza")]);

        var order = Assert.Single(visit!.Orders);
        Assert.Equal(new RestaurantOrder("mia", "Risotto"), order);
        _ = Assert.Single(Store().Find(place.Id)!.Visits);
    }

    [Fact]
    public void AddVisit_KeepsTheNewestVisitsOnly()
    {
        var store = Store();
        var place = store.Add("Da Mario", null)!;
        for (var i = 0; i < RestaurantStore.MaxVisits + 3; i++)
        {
            _ = store.AddVisit(place.Id, Day1.AddDays(-i), [("mia", $"Gericht {i}")]);
        }

        var visits = Store().Find(place.Id)!.Visits;
        Assert.Equal(RestaurantStore.MaxVisits, visits.Count);
        Assert.Equal(Day1, visits.Max(v => v.On));
        Assert.DoesNotContain(visits, v => v.On == Day1.AddDays(-RestaurantStore.MaxVisits));
    }

    [Fact]
    public void Answer_SetsAndTakesBack_OnlyForAnOrderOfThatPerson()
    {
        var store = Store();
        var place = store.Add("Da Mario", null)!;
        var visit = store.AddVisit(place.Id, Day1, [("mia", "Risotto")])!;

        Assert.False(store.Answer(place.Id, visit.Id, "ben", true));
        Assert.False(store.Answer(place.Id, "other", "mia", true));
        Assert.True(store.Answer(place.Id, visit.Id, "mia", false));
        Assert.False(Store().Find(place.Id)!.Visits[0].Orders[0].Tolerated);

        Assert.True(store.Answer(place.Id, visit.Id, "mia", null));
        Assert.Null(Store().Find(place.Id)!.Visits[0].Orders[0].Tolerated);
    }

    [Fact]
    public void Remove_HidesWithItsVisits_UndoUntilTheNextRestaurant()
    {
        var store = Store();
        var place = store.Add("Da Mario", null)!;
        _ = store.AddVisit(place.Id, Day1, [("mia", "Risotto")]);

        Assert.True(store.Remove(place.Id));
        Assert.Empty(store.All());
        Assert.Null(store.Find(place.Id));
        Assert.False(store.Edit(place.Id, "Neu", null));
        Assert.True(store.Restore(place.Id));
        _ = Assert.Single(store.Find(place.Id)!.Visits);

        Assert.True(store.Remove(place.Id));
        _ = store.Add("Sushi Yoko", null);
        Assert.False(store.Restore(place.Id));
        Assert.DoesNotContain("Risotto", File.ReadAllText(store.FilePath), StringComparison.Ordinal);
    }

    [Fact]
    public void Edit_RenamesAndChangesThePlace()
    {
        var store = Store();
        var place = store.Add("Da Mario", "Zürich")!;

        Assert.False(store.Edit(place.Id, " ", "Bern"));
        Assert.True(store.Edit(place.Id, "Da Maria", "Bern"));

        Assert.Equal(("Da Maria", "Bern"), (Store().Find(place.Id)!.Name, Store().Find(place.Id)!.Place));
    }

    [Fact]
    public void For_OnlyTheParty_NotToleratedFirst_NewestFirst()
    {
        var restaurant = new Restaurant("r", "Da Mario", null,
        [
            new RestaurantVisit("v1", Day1, [new("mia", "Fischsuppe", false), new("ben", "Pizza", true), new("guest", "Pasta", true)]),
            new RestaurantVisit("v2", Day2, [new("mia", "Risotto", true), new("ben", "Salat")]),
        ]);

        var memory = RestaurantMemory.For(restaurant, [Mia]);

        var mia = Assert.Single(memory);
        Assert.Equal("Fischsuppe", Assert.Single(mia.NotTolerated).Dish);
        Assert.Equal("Risotto", Assert.Single(mia.Tolerated).Dish);
        Assert.Empty(mia.Open);

        var ben = RestaurantMemory.For(restaurant, [Mia, Ben])[1];
        Assert.Equal(["Salat"], ben.Open.Select(o => o.Dish));
        Assert.Equal("v2", ben.Open[0].VisitId);
        Assert.True(RestaurantMemory.For(restaurant, [new PersonProfile("new", "Neu", IntoleranceSettings.Default)])[0].IsEmpty);
    }

    [Fact]
    public void Summary_CountsOnlyAnsweredOrdersOfTheParty()
    {
        var restaurant = new Restaurant("r", "Da Mario", null,
        [
            new RestaurantVisit("v1", Day1, [new("mia", "Fischsuppe", false), new("ben", "Pizza", true), new("guest", "Pasta", true)]),
            new RestaurantVisit("v2", Day2, [new("mia", "Risotto", true), new("ben", "Salat")]),
        ]);

        Assert.Equal(new RestaurantSummary(3, 2, 1), RestaurantMemory.Summary(restaurant, [Mia, Ben]));
        Assert.Equal(new RestaurantSummary(1, 1, 0), RestaurantMemory.Summary(restaurant, [Ben]));
    }

    [Fact]
    public void LastTimes_SameDishIgnoringCaseAccentsAndSpaces_NoPartialMatch()
    {
        var restaurant = new Restaurant("r", "Da Mario", null,
        [
            new RestaurantVisit("v1", Day1, [new("mia", "Crème brûlée", false), new("ben", "Crème Brûlée maison", true)]),
            new RestaurantVisit("v2", Day2, [new("mia", "creme  brulee ", true)]),
        ]);

        var last = RestaurantMemory.LastTimes(restaurant, " CRÈME brûlée", [Mia, Ben]);

        var only = Assert.Single(last);
        Assert.Equal(("mia", true), (only.Person.Id, only.Tolerated));
        Assert.Empty(RestaurantMemory.LastTimes(restaurant, "", [Mia]));
    }

    [Fact]
    public void AskToday_OnlyYesterdaysOpenOrdersOfTheParty()
    {
        var today = new DateOnly(2026, 12, 6);
        var mario = new Restaurant("r", "Da Mario", null,
        [
            new RestaurantVisit("v1", Day1, [new("mia", "Fischsuppe")]),
            new RestaurantVisit("v2", Day2, [new("ben", "Risotto"), new("mia", "Pizza"), new("eve", "Salat"), new("mia", "Tiramisu", true)]),
        ]);
        var gone = new Restaurant("g", "Gone", null, [new RestaurantVisit("v3", Day2, [new("mia", "Sushi")])], Deleted: true);

        var owed = RestaurantMemory.AskToday([mario, gone], [Mia, Ben], today);

        // People in the party's order; an older visit, a guest outside the party, an answer and a removed place are left out.
        Assert.Equal([("mia", "Pizza"), ("ben", "Risotto")], owed.Select(o => (o.Person.Id, o.Dish)));
        Assert.All(owed, o => Assert.Equal(("r", "v2"), (o.Restaurant.Id, o.VisitId)));
        Assert.Empty(RestaurantMemory.AskToday([mario], [Mia, Ben], today.AddDays(1)));
    }

    [Theory]
    [InlineData("2026-12-01", "2026-12-01")]
    [InlineData("2026-12-09", "2026-12-08")]
    [InlineData("gestern", "2026-12-08")]
    [InlineData(null, "2026-12-08")]
    public void DayOf_NeverInTheFuture(string? value, string expected) =>
        Assert.Equal(DateOnly.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), RestaurantEndpoints.DayOf(value, new DateOnly(2026, 12, 8)));
}
