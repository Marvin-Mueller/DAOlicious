using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>The monthly review's counts (docs/features/monthly-review.md): plain numbers from stored data only.</summary>
public sealed class MonthReviewTests
{
    private static readonly DateOnly November = new(2026, 11, 1);
    private static readonly DateOnly Today = new(2026, 12, 3);

    private static DiaryEntry Meal(string person, DateOnly day, string? recipeId = null) =>
        new(Guid.NewGuid().ToString("N"), person, new DateTimeOffset(day.ToDateTime(new TimeOnly(19, 0)), TimeSpan.Zero), DiaryKind.Meal, recipeId, recipeId ?? "Brot");

    private static DiaryEntry Complaint(string person, DateOnly day) =>
        new(Guid.NewGuid().ToString("N"), person, new DateTimeOffset(day.ToDateTime(new TimeOnly(21, 0)), TimeSpan.Zero), DiaryKind.Complaint, Complaints: Complaints.Headache, Strength: 2);

    private static PlannedMeal Planned(DateOnly day, string recipe, string party = "alle", bool leftovers = false) =>
        new(Guid.NewGuid().ToString("N"), day, MealSlot.Dinner, recipe, recipe, party, leftovers);

    private static MonthSources Sources(
        IReadOnlyList<PlannedMeal>? plan = null,
        IReadOnlyList<RecipeExtras>? extras = null,
        IReadOnlyList<DiaryEntry>? diary = null,
        Func<string, bool>? includes = null) =>
        new(
            plan ?? [],
            includes ?? (key => key is "alle" or "lena"),
            (extras ?? []).ToDictionary(e => e.RecipeId, StringComparer.Ordinal),
            diary ?? [],
            at => DateOnly.FromDateTime(at.UtcDateTime),
            id => id == "gone" ? null : $"Rezept {id}");

    [Fact]
    public void Cooked_CountsPastPlannedDishesOfThePersonsParty_LeftoversOnce()
    {
        var plan = new[]
        {
            Planned(new DateOnly(2026, 11, 10), "risotto"),
            Planned(new DateOnly(2026, 11, 11), "risotto", leftovers: true),
            Planned(new DateOnly(2026, 11, 12), "curry", party: "tom"),
            Planned(new DateOnly(2026, 10, 31), "suppe"),
            Planned(new DateOnly(2026, 12, 1), "suppe"),
        };

        var month = MonthReview.For("lena", November, Today, Sources(plan: plan));

        Assert.Equal(1, month.Cooked);
    }

    [Fact]
    public void Cooked_LeavesOutToday_AndLaterDays()
    {
        var plan = new[] { Planned(new DateOnly(2026, 12, 2), "a"), Planned(Today, "b"), Planned(Today.AddDays(1), "c") };

        var month = MonthReview.For("lena", new DateOnly(2026, 12, 1), Today, Sources(plan: plan));

        Assert.Equal(1, month.Cooked);
    }

    [Fact]
    public void Tried_InTheMonth_ListsTitles_NewOnlyWithoutAnEarlierMeal()
    {
        var extras = new[]
        {
            new RecipeExtras("a", Tried: [new TriedEntry("lena", true, new DateOnly(2026, 11, 5))]),
            new RecipeExtras("b", Tried: [new TriedEntry("lena", false, new DateOnly(2026, 11, 6)), new TriedEntry("tom", true, new DateOnly(2026, 11, 6))]),
            new RecipeExtras("c", Tried: [new TriedEntry("lena", true, new DateOnly(2026, 10, 30))]),
            new RecipeExtras("gone", Tried: [new TriedEntry("lena", true, new DateOnly(2026, 11, 7))]),
            new RecipeExtras("d", DeletedAt: DateTimeOffset.UnixEpoch, Tried: [new TriedEntry("lena", true, new DateOnly(2026, 11, 8))]),
            // "All good" right after cooking: tried, but too early to count as tolerated.
            new RecipeExtras("e", Tried: [new TriedEntry("lena", true, new DateOnly(2026, 11, 9), At: DateTimeOffset.UnixEpoch)]),
        };
        var diary = new[] { Meal("lena", new DateOnly(2026, 10, 2), "a") };

        var month = MonthReview.For("lena", November, Today, Sources(extras: extras, diary: diary));

        Assert.Equal(["Rezept a"], month.Tolerated);
        Assert.Equal(["Rezept b"], month.NotTolerated);
        Assert.Equal(2, month.NewTried);
    }

    [Fact]
    public void NewFavorites_OnlyWithADayInTheMonth()
    {
        var extras = new[]
        {
            new RecipeExtras("a", Favorite: true, FavoriteSince: new DateOnly(2026, 11, 20)),
            new RecipeExtras("b", Favorite: true),
            new RecipeExtras("c", Favorite: true, FavoriteSince: new DateOnly(2026, 10, 20)),
        };

        Assert.Equal(1, MonthReview.For("lena", November, Today, Sources(extras: extras)).NewFavorites);
    }

    [Fact]
    public void Diary_CountsMealsFromTheCollection_AndComplaints_OfThePersonOnly()
    {
        var diary = new[]
        {
            Meal("lena", new DateOnly(2026, 11, 1), "a"),
            Meal("lena", new DateOnly(2026, 11, 30)),
            Meal("lena", new DateOnly(2026, 12, 1)),
            Meal("tom", new DateOnly(2026, 11, 3)),
            Complaint("lena", new DateOnly(2026, 11, 4)),
        };

        var month = MonthReview.For("lena", November, Today, Sources(diary: diary));

        Assert.Equal((2, 1, 1), (month.Meals, month.FromCollection, month.Complaints));
        Assert.False(month.IsEmpty);
    }

    [Fact]
    public void Marks_CountDaysPerMark_InTheMonth_OfThePersonOnly()
    {
        static DiaryEntry Mark(string person, DateOnly day, DayFactors factors)
        {
            return new(Guid.NewGuid().ToString("N"), person, new DateTimeOffset(day.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero), DiaryKind.DayMark, Factors: factors);
        }

        var diary = new[]
        {
            Mark("lena", new DateOnly(2026, 11, 2), DayFactors.Stress | DayFactors.Alcohol),
            Mark("lena", new DateOnly(2026, 11, 9), DayFactors.Stress),
            Mark("lena", new DateOnly(2026, 12, 1), DayFactors.Stress),
            Mark("tom", new DateOnly(2026, 11, 3), DayFactors.Period),
        };

        var month = MonthReview.For("lena", November, Today, Sources(diary: diary));

        Assert.Equal([(DayFactors.Alcohol, 1), (DayFactors.Stress, 2)], month.Marks);
        Assert.False(month.IsEmpty);
    }

    [Fact]
    public void EmptyMonth_IsEmpty()
    {
        Assert.True(MonthReview.For("lena", November, Today, Sources()).IsEmpty);
    }

    [Fact]
    public void Share_NeverCarriesComplaintsOrNotTolerated()
    {
        var extras = new[] { new RecipeExtras("b", Tried: [new TriedEntry("lena", false, new DateOnly(2026, 11, 6))]) };
        var month = MonthReview.For("lena", November, Today, Sources(extras: extras, diary: [Complaint("lena", new DateOnly(2026, 11, 4))]));

        var share = month.Share;

        Assert.Empty(share.Tolerated);
        Assert.Equal(["Month", "Cooked", "NewTried", "NewFavorites", "Tolerated"], typeof(MonthShare).GetProperties().Select(p => p.Name));
    }

    [Fact]
    public void Shown_ClampsTheAskedMonth_AndOpensByItselfInTheFirstWeek()
    {
        var earliest = new DateOnly(2026, 9, 1);

        Assert.Equal(new DateOnly(2026, 12, 1), MonthReview.Shown(new DateOnly(2027, 3, 1), earliest, Today));
        Assert.Equal(earliest, MonthReview.Shown(new DateOnly(2025, 1, 1), earliest, Today));
        Assert.Equal(November, MonthReview.Shown(null, earliest, Today));
        Assert.Null(MonthReview.Shown(null, earliest, new DateOnly(2026, 12, 8)));
    }

    [Fact]
    public void Earliest_IsTheFirstStoredMonth_OrTheCurrentOne()
    {
        Assert.Equal(new DateOnly(2026, 12, 1), MonthReview.Earliest("lena", Today, Sources()));
        Assert.Equal(new DateOnly(2026, 8, 1), MonthReview.Earliest("lena", Today, Sources(diary: [Meal("lena", new DateOnly(2026, 8, 30)), Meal("tom", new DateOnly(2026, 1, 1))])));
    }

    [Fact]
    public void Parse_AndCut()
    {
        Assert.Equal(November, MonthReview.Parse("2026-11"));
        Assert.Null(MonthReview.Parse("11/2026"));
        Assert.Equal("2026-11", MonthReview.Format(November));
        var (shown, more) = MonthReview.Cut(["a", "b", "c", "d", "e", "f", "g"]);
        Assert.Equal((5, 2), (shown.Count, more));
    }
}

/// <summary>The favourite's day for "new favourites" (docs/features/monthly-review.md).</summary>
public sealed class FavoriteSinceTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), "dao-fav-" + Guid.NewGuid().ToString("N") + ".json");

    /// <inheritdoc/>
    public void Dispose() => File.Delete(_path);

    [Fact]
    public void SetFavorite_StoresTheFirstDay_KeepsIt_AndClearsItWhenOff()
    {
        var store = new RecipeExtrasStore(_path);

        store.SetFavorite("a", true, new DateOnly(2026, 11, 2));
        store.SetFavorite("a", true, new DateOnly(2026, 11, 9));
        Assert.Equal(new DateOnly(2026, 11, 2), store.Get("a").FavoriteSince);

        store.SetFavorite("a", false, new DateOnly(2026, 11, 10));
        Assert.Null(store.Get("a").FavoriteSince);
        Assert.False(store.GetAll().ContainsKey("a"));
    }
}

/// <summary>The month card on the diary page.</summary>
public sealed partial class DiaryEndpointTests
{
    [Fact]
    public async Task MonthCard_OnDemand_ShowsTheMonthsCounts_AndAShareSheetWithoutComplaints()
    {
        _ = await PostAsync("/diary/meal", ("personId", ProfileStore.DefaultId), ("recipeId", "pasta"));
        _ = await PostAsync("/diary/symptoms", ("personId", ProfileStore.DefaultId), ("complaint", nameof(Complaints.Headache)), ("strength", "2"));
        var month = MonthReview.Format(MonthReview.MonthOf(_factory.Services.GetRequiredService<AudienceResolver>().Today()));

        var page = await _client.GetStringAsync(new Uri($"{DiaryEndpoints.PageHref(ProfileStore.DefaultId)}&month={month}", UriKind.Relative));

        Assert.Contains("id=\"diary-month\"", page, StringComparison.Ordinal);
        Assert.Contains("1 Mahlzeit, davon 1 aus der Sammlung", page, StringComparison.Ordinal);
        Assert.Contains("1\u2011mal Beschwerden", page, StringComparison.Ordinal);
        Assert.Contains("data-card-image=\"month-card-image\"", page, StringComparison.Ordinal);
        var image = page[page.IndexOf("id=\"month-card-image\"", StringComparison.Ordinal)..page.IndexOf("id=\"month-share\"", StringComparison.Ordinal)];
        Assert.DoesNotContain("Beschwerden", image, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MonthCard_StaysClosedWithoutAMonth_UnlessTheFirstWeek()
    {
        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));

        Assert.Contains("Monatsrückblick", page, StringComparison.Ordinal);
        Assert.DoesNotContain("id=\"diary-month\"", page, StringComparison.Ordinal);
    }
}
