using DAOlicious.Domain;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Profiles;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>Nutrient gaps in the running phase card.</summary>
public sealed partial class DiaryEndpointTests
{
    /// <summary>A phase that began two weeks before this week's Monday, with fibre-rich meals before it.</summary>
    private void SeedPhase(decimal fibreLastWeek, decimal? calciumBefore = null, decimal? calciumLastWeek = null)
    {
        var now = DateTimeOffset.UtcNow;
        // The household's week, not UTC's: late on a Sunday (UTC) it is already Monday in Zurich.
        var monday = DiaryNutrition.MondayOf(_factory.Services.GetRequiredService<AudienceResolver>().Today());
        var start = monday.AddDays(-14);
        _ = Diary.Add(new DiaryEntry("", ProfileStore.DefaultId, Noon(start).AddHours(-4), DiaryKind.Phase, Phase: DietPhase.Avoidance, Diet: EliminationDiet.LowFodmap), now);
        for (var i = 1; i <= 6; i++)
        {
            _ = Diary.Add(FibreMeal(Noon(start.AddDays(-i)), 8m, calciumBefore), now);
        }

        for (var i = 0; i < 4; i++)
        {
            _ = Diary.Add(FibreMeal(Noon(monday.AddDays(-7 + i)), fibreLastWeek, calciumLastWeek), now);
        }
    }

    private static DateTimeOffset Noon(DateOnly day) => new(day.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);

    private static DiaryEntry FibreMeal(DateTimeOffset at, decimal fibre, decimal? calcium) =>
        new("", ProfileStore.DefaultId, at, DiaryKind.Meal, Title: "Essen", Nutrition: new MealNutrition(new Nutrients(500, 10, 2, 50, 5, fibre, 20, 1, calcium)));

    [Fact]
    public async Task Gap_ShowsInThePhaseCard_WithASuitableRecipe_NeverARedOne()
    {
        SeedPhase(2m);

        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));

        Assert.Contains("data-nutrient-gap", page, StringComparison.Ordinal);
        Assert.Contains("Ballaststoffe letzte Woche", page, StringComparison.Ordinal);
        Assert.Contains("im Schnitt 2 g pro Mahlzeit, vor dem Start 8 g.", page, StringComparison.Ordinal);
        Assert.Contains("href=\"/recipe/pasta\"", page, StringComparison.Ordinal);
        Assert.Contains("5 g pro Portion", page, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/recipe/shak\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NoGap_NoBlock()
    {
        SeedPhase(7m);

        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));

        Assert.Contains("data-tour=\"diary-phase\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-nutrient-gap", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CalciumGap_HasItsOwnBlock_InMilligrams()
    {
        SeedPhase(8m, calciumBefore: 400m, calciumLastWeek: 100m);

        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));

        Assert.Contains("Calcium letzte Woche", page, StringComparison.Ordinal);
        Assert.Contains("im Schnitt 100 mg pro Mahlzeit, vor dem Start 400 mg.", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Ballaststoffe letzte Woche", page, StringComparison.Ordinal);
    }
}
