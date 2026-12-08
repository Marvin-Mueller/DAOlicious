using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Guests;
using DAOlicious.Web.Household;
using DAOlicious.Web.Operations;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>Occasions and their prep timeline (wish 33b, docs/features/occasions.md).</summary>
public sealed class OccasionTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 8);
    private static readonly DateOnly Christmas = new(2026, 12, 24);
    private readonly string _dir = Directory.CreateTempSubdirectory("dao-occasions-").FullName;

    /// <inheritdoc/>
    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static Occasion Dinner(int hour = 18, int minute = 30) => new("o1", Christmas, MealSlot.Dinner, "Weihnachten", new TimeOnly(hour, minute));

    private static TimelineCourse Course(string title, MenuCourse course, int? minutes, params string[] steps) =>
        new("id-" + title, title, course, minutes, steps);

    private static DateTime At(int hour, int minute, int day = 24) => new(2026, 12, day, hour, minute, 0);

    [Fact]
    public void Store_KeepsOneOccasionPerSlot_AndRenamesInPlace()
    {
        var store = new OccasionStore(new HouseholdFolder(_dir));
        var first = store.Set(Christmas, MealSlot.Dinner, "  Weihnachten ", new TimeOnly(18, 30), Today);
        var renamed = store.Set(Christmas, MealSlot.Dinner, "Heiligabend", new TimeOnly(19, 0), Today);

        var all = new OccasionStore(new HouseholdFolder(_dir)).GetAll();
        var only = Assert.Single(all);
        Assert.Equal(first!.Id, renamed!.Id);
        Assert.Equal("Heiligabend", only.Name);
        Assert.Equal(new TimeOnly(19, 0), only.ServeAt);
        Assert.Equal(Occasion.DefaultMainGap, only.MainGap);
    }

    [Fact]
    public void Store_RefusesEmptyNamesAndPastDays_AndDropsPastOnes()
    {
        var store = new OccasionStore(new HouseholdFolder(_dir));
        Assert.Null(store.Set(Christmas, MealSlot.Dinner, "  ", new TimeOnly(18, 0), Today));
        Assert.Null(store.Set(Today.AddDays(-1), MealSlot.Dinner, "Gestern", new TimeOnly(18, 0), Today));

        _ = store.Set(Today, MealSlot.Lunch, "Brunch", new TimeOnly(11, 0), Today);
        _ = store.Set(Christmas, MealSlot.Dinner, new string('x', 80), new TimeOnly(18, 0), Today);
        Assert.Equal(Occasion.MaxName, store.Find(Christmas, MealSlot.Dinner)!.Name.Length);

        // A day later the brunch is past and goes with the next write.
        store.Remove("unknown", Today.AddDays(1));
        Assert.Equal([Christmas], store.GetAll().Select(o => o.Day));
    }

    [Fact]
    public void Store_FileIsInTheBackup()
    {
        Assert.Contains(OccasionStore.FileName, DataFiles.NextToProfiles);
    }

    [Fact]
    public void ReadyTimes_FollowTheGaps_FromTheFirstCourse()
    {
        var courses = new[] { Course("Suppe", MenuCourse.Starter, 20), Course("Braten", MenuCourse.Main, 150), Course("Creme", MenuCourse.Dessert, 30) };
        var plan = PrepTimeline.For(courses, Christmas, Dinner());

        Assert.Empty(plan.MissingTime);
        var lines = plan.Lines.ToDictionary(l => l.Course.Title);
        Assert.Equal(At(18, 10), lines["Suppe"].Start);
        Assert.Equal(At(18, 30), lines["Suppe"].Ready);
        Assert.Equal(At(16, 30), lines["Braten"].Start);
        Assert.Equal(At(19, 0), lines["Braten"].Ready);
        Assert.Equal(At(19, 15), lines["Creme"].Start);
        Assert.Equal(TimelineGroup.AtTable, lines["Creme"].Group);
        Assert.Equal(["Braten", "Suppe", "Creme"], plan.Lines.Select(l => l.Course.Title));
    }

    [Fact]
    public void WithoutAStarter_TheMainIsServedFirst()
    {
        var plan = PrepTimeline.For([Course("Braten", MenuCourse.Main, 60), Course("Creme", MenuCourse.Dessert, 20)], Christmas, Dinner());

        Assert.Equal(At(18, 30), plan.Lines.Single(l => l.Course.Title == "Braten").Ready);
        Assert.Equal(At(19, 15), plan.Lines.Single(l => l.Course.Title == "Creme").Ready);
    }

    [Fact]
    public void NoTime_NoGuess()
    {
        var plan = PrepTimeline.For([Course("Salat", MenuCourse.Starter, null), Course("Braten", MenuCourse.Main, 0)], Christmas, Dinner());

        Assert.Equal(["Salat", "Braten"], plan.MissingTime.Select(c => c.Title));
        Assert.Empty(plan.Lines);
    }

    [Theory]
    [InlineData("Das Fleisch über Nacht marinieren.")]
    [InlineData("Am Vortag den Teig zubereiten.")]
    [InlineData("Marinate the meat overnight.")]
    [InlineData("Dejar reposar toda la noche.")]
    public void StepsForTheDayBefore_GoToTheDayBefore_AsWritten(string step)
    {
        var plan = PrepTimeline.For([Course("Braten", MenuCourse.Main, 90, "Ofen vorheizen.", step)], Christmas, Dinner());

        var first = plan.Lines[0];
        Assert.Equal(TimelineGroup.DayBefore, first.Group);
        Assert.Equal(step, first.Step);
        Assert.Null(first.Start);
        Assert.Equal(TimelineGroup.Day, plan.Lines[1].Group);
    }

    [Fact]
    public void OrdinaryWaits_StayOnTheDay()
    {
        Assert.Null(PrepTimeline.AheadStep(["30 Minuten ruhen lassen.", "Nachtisch servieren."]));
    }

    [Fact]
    public void CourseOf_ReadsTheCategories_MainWhenNone()
    {
        Assert.Equal(MenuCourse.Starter, GuestMenu.CourseOf(["suppe"]));
        Assert.Equal(MenuCourse.Dessert, GuestMenu.CourseOf(["dessert"]));
        Assert.Equal(MenuCourse.Main, GuestMenu.CourseOf(["hauptgericht"]));
        Assert.Equal(MenuCourse.Main, GuestMenu.CourseOf([]));
    }

    [Fact]
    public void View_TakesTheSlotsDishes_WithTotalOrPrepPlusCook()
    {
        var soup = new PlannedMeal("p1", Christmas, MealSlot.Dinner, "soup", "Suppe", "");
        var roast = new PlannedMeal("p2", Christmas, MealSlot.Dinner, "roast", "Braten", "");
        var lunch = new PlannedMeal("p3", Christmas, MealSlot.Lunch, "salad", "Salat", "");
        var view = OccasionView.For(
            Dinner(),
            [
                (soup, "Suppe", Detail("soup", ["vorspeise"], prep: 10, cook: 15)),
                (roast, "Braten", null),
                (lunch, "Salat", Detail("salad", ["salat"], total: 10)),
            ],
            new Dictionary<string, RecipeExtras>());

        Assert.Equal(MenuCourse.Starter, view.Courses["p1"]);
        Assert.Equal(MenuCourse.Main, view.Courses["p2"]);
        Assert.False(view.Courses.ContainsKey("p3"));
        Assert.Equal(["Braten"], view.Timeline.MissingTime.Select(c => c.Title));
        Assert.Equal(At(18, 5), Assert.Single(view.Timeline.Lines).Start);
    }

    private static RecipeDetail Detail(string id, string[] tags, int? prep = null, int? cook = null, int? total = null) =>
        new(id, id, "", Verdict.Green, false, [], [], [], prep, cook, null, total, Tags: tags);
}
