using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.Extensions.Logging.Abstractions;

namespace DAOlicious.Web.Tests;

/// <summary>Which stored rows the learned taste reads: past days, fresh cookings and the people of each meal.</summary>
public sealed class HouseholdTasteTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 9);
    private static readonly TasteDish Pasta = new("pasta", ["nudel"], ["nudel"], []);
    private readonly TestDataDir _dir = new("dao-taste-");
    private readonly ProfileStore _people;
    private readonly MealPlanStore _plan;
    private readonly DishVoteStore _votes;
    private readonly AudienceResolver _audiences;
    private readonly PersonProfile _luca;
    private readonly PersonProfile _robin;

    public HouseholdTasteTests()
    {
        var folder = new HouseholdFolder(_dir);
        _people = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        _luca = _people.Save(ProfileStore.DefaultId, "Luca", IntoleranceSettings.Default);
        _robin = _people.Save(null, "Robin", IntoleranceSettings.Default);
        _plan = new MealPlanStore(folder);
        _votes = new DishVoteStore(folder);
        _audiences = AudienceTestData.Resolver(_people, new GroupStore(Path.Combine(_dir, "groups.json")), new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero));
    }

    public void Dispose() => _dir.Dispose();

    private LearnedTaste Taste()
    {
        var recipes = new FakeRecipeQuery();
        recipes.Items.Add(new("pasta", "Pasta", "manual", Verdict.Green, false, [], CanonicalNames: ["nudel"], MainIngredients: ["nudel"]));
        return new HouseholdTaste(
            recipes, new RecipeExtrasStore(Path.Combine(_dir, RecipeExtrasStore.FileName)), _plan, _votes, _audiences, NullLogger<HouseholdTaste>.Instance)
            .For(_audiences.Resolve(AudienceResolver.AllKey));
    }

    private void Plan(int daysFromToday, string audience) =>
        Assert.True(_plan.Add(Today.AddDays(daysFromToday), MealSlot.Dinner, "pasta", "Pasta", audience, Today));

    [Fact]
    public void ANewHousehold_HasNoTaste() => Assert.Same(LearnedTaste.Nothing, Taste());

    [Fact]
    public void CookingADishAgain_CountsForWhoAteIt()
    {
        Plan(-20, _luca.Id);
        Plan(-10, _luca.Id);
        Plan(-3, _luca.Id);

        Assert.True(Taste().Score(_luca.Id, Pasta) > 0);
        Assert.Equal(0, Taste().Score(_robin.Id, Pasta));
    }

    [Fact]
    public void ADishExchangedOnAPastDay_IsALightSignAgainst_ForWhoItWasFor()
    {
        Plan(-3, _luca.Id);
        Plan(2, _robin.Id);
        foreach (var meal in _plan.GetAll())
        {
            Assert.True(_plan.Replace(meal.Id, "soup", "Suppe", Today, swappedAway: true));
        }

        var taste = Taste();

        Assert.InRange(taste.Score(_luca.Id, Pasta), -0.1, -0.001);
        Assert.Equal(TasteStep.Open, taste.For(Pasta));
        // Still to come: the order of "another dish" must not change while somebody swaps on.
        Assert.Equal(0, taste.Score(_robin.Id, Pasta));
    }

    [Fact]
    public void ManyExchanges_KeepTheDishTheyBeganWith_AndTheLatest()
    {
        Plan(-3, _luca.Id);
        var id = _plan.GetAll()[0].Id;
        for (var i = 1; i <= 15; i++)
        {
            Assert.True(_plan.Replace(id, $"dish-{i}", "Gericht", Today, swappedAway: true));
        }

        var away = _plan.GetAll()[0].SwappedAway!;

        Assert.Equal(("pasta", "dish-6", "dish-14", 10), (away[0], away[1], away[^1], away.Count));
    }

    [Fact]
    public void AnExchangeTakenBack_LeavesNoSign()
    {
        Plan(-3, _luca.Id);
        var id = _plan.GetAll()[0].Id;
        Assert.True(_plan.Replace(id, "soup", "Suppe", Today, swappedAway: true));
        Assert.Equal(["pasta"], _plan.GetAll()[0].SwappedAway);

        Assert.True(_plan.Replace(id, "pasta", "Pasta", Today));

        Assert.Null(_plan.GetAll()[0].SwappedAway);
        Assert.Equal(0, Taste().Score(_luca.Id, Pasta));
    }

    [Fact]
    public void LeftoversAndPlansAhead_AreNoRepeat()
    {
        Plan(-3, _luca.Id);
        Plan(-2, _luca.Id);
        Plan(2, _luca.Id);
        _plan.SetLeftovers(_plan.GetAll().Single(m => m.Day == Today.AddDays(-2)).Id, leftovers: true, Today);

        Assert.Equal(0, Taste().Score(_luca.Id, Pasta));
    }

    [Fact]
    public void AMealOfSomebodyWhoIsGone_SaysNothingAboutTheOthers()
    {
        foreach (var day in (int[])[-40, -30, -20, -10])
        {
            Plan(day, _robin.Id);
        }

        Assert.True(_people.Delete(_robin.Id));

        Assert.Equal(0, Taste().Score(_luca.Id, Pasta));
    }

    [Fact]
    public void AVote_CountsOnceItsDayIsOver()
    {
        void Vote(DateOnly day)
        {
            var at = new DateTimeOffset(day.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);
            var vote = _votes.Start(day, MealSlot.Dinner, "alle", ["pasta", "suppe"], null, at, day);
            Assert.NotNull(_votes.Cast(vote.Id, _luca.Id, "pasta", day));
        }

        Vote(Today);
        Assert.Equal(0, Taste().Score(_luca.Id, Pasta));

        File.Delete(_votes.FilePath);
        Vote(Today.AddDays(-1));
        Assert.True(Taste().Score(_luca.Id, Pasta) > 0);
    }
}
