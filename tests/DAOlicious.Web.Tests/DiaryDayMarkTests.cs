using DAOlicious.Domain;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>Day marks of the diary (docs/plans/diary-cofactors.md): set, change and remove per day, from the complaint sheet too.</summary>
public sealed partial class DiaryEndpointTests
{
    private IEnumerable<DiaryEntry> Marks() => Diary.For(ProfileStore.DefaultId).Where(e => e.Kind == DiaryKind.DayMark);

    [Fact]
    public async Task DayMark_EveryDayHasTheRow_AndTodayShowsOnceTheDiaryHasAnything()
    {
        MealYesterday();

        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));

        Assert.Contains("popovertarget=\"diary-day-sheet-", page, StringComparison.Ordinal);
        Assert.Contains($"name=\"day\" value=\"{Day(0)}\"", page, StringComparison.Ordinal);
        Assert.Contains("Spielte noch etwas mit?", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DayMark_TodayHasChipsOnThePage_SavingOnEveryTap_AndNoRowOfItsOwn()
    {
        MealYesterday();
        _ = await PostAsync(DiaryDayEndpoints.Path, ("personId", ProfileStore.DefaultId), ("day", Day(0)), ("factor", "Exercise"));

        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));

        Assert.Contains("data-enhance data-day-chips class=\"section diary__else\"", page, StringComparison.Ordinal);
        Assert.Contains("Was sonst war", page, StringComparison.Ordinal);
        Assert.Contains("value=\"Exercise\" checked", page, StringComparison.Ordinal);
        Assert.Contains("data-day-bound", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Heute: Spielte noch etwas mit?", page, StringComparison.Ordinal);
        Assert.Contains("popovertarget=\"diary-day-sheet-", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DayMark_OnePerDay_ReplacedByTheNextSave_AndRemovedWithoutChips()
    {
        var first = await PostAsync(DiaryDayEndpoints.Path, ("personId", ProfileStore.DefaultId), ("day", Day(1)), ("factor", "Stress"));
        _ = await PostAsync(DiaryDayEndpoints.Path, ("personId", ProfileStore.DefaultId), ("day", Day(1)), ("factor", "Alcohol"), ("factor", "Period"), ("factor", "Nonsense"));

        Assert.EndsWith("added=tag", first.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Equal(DayFactors.Alcohol | DayFactors.Period, Assert.Single(Marks()).Factors);
        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PageHref(ProfileStore.DefaultId, "tag"), UriKind.Relative));
        Assert.Contains("Tag gespeichert.", page, StringComparison.Ordinal);
        Assert.Contains("Zählt nicht für Hinweise", page, StringComparison.Ordinal);
        Assert.Contains("value=\"Alcohol\" checked", page, StringComparison.Ordinal);

        _ = await PostAsync(DiaryDayEndpoints.Path, ("personId", ProfileStore.DefaultId), ("day", Day(1)));

        Assert.Empty(Marks());
    }

    [Fact]
    public async Task DayMark_Toggle_ChangesOnlyThatChip_AndKeepsTheOthers()
    {
        _ = await PostAsync(DiaryDayEndpoints.Path, ("personId", ProfileStore.DefaultId), ("day", Day(0)), ("factor", "Stress"));

        _ = await PostAsync(DiaryDayEndpoints.Path, ("personId", ProfileStore.DefaultId), ("day", Day(0)), ("toggle", "Alcohol"), ("on", "true"), ("factor", "Alcohol"));
        Assert.Equal(DayFactors.Stress | DayFactors.Alcohol, Assert.Single(Marks()).Factors);

        _ = await PostAsync(DiaryDayEndpoints.Path, ("personId", ProfileStore.DefaultId), ("day", Day(0)), ("toggle", "Stress"), ("on", "false"));
        Assert.Equal(DayFactors.Alcohol, Assert.Single(Marks()).Factors);

        _ = await PostAsync(DiaryDayEndpoints.Path, ("personId", ProfileStore.DefaultId), ("day", Day(0)), ("toggle", "Nonsense"), ("on", "true"));
        Assert.Equal(DayFactors.Alcohol, Assert.Single(Marks()).Factors);
    }

    [Fact]
    public void Toggled_AppliesEveryChangedChip_InItsOrder()
    {
        var form = new Microsoft.AspNetCore.Http.FormCollection(new Dictionary<string, Microsoft.Extensions.Primitives.StringValues>
        {
            ["toggle"] = new(["Stress", "Alcohol", "Stress"]),
            ["on"] = new(["true", "false", "false"]),
        });

        Assert.Equal(DayFactors.Exercise, DiaryDayEndpoints.Toggled(DayFactors.Alcohol | DayFactors.Exercise, form));
    }

    [Fact]
    public async Task DayMark_ComplaintSheet_SendsTheChipsOnlyOnceOneChanged()
    {
        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));

        Assert.Contains($"name=\"{DiaryDayEndpoints.ShownField}\" value=\"1\" disabled data-sent-on-change", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("morgen")]
    [InlineData("kaputt")]
    public async Task DayMark_RefusesBrokenAndFutureDays(string day)
    {
        var resp = await PostAsync(DiaryDayEndpoints.Path, ("personId", ProfileStore.DefaultId), ("day", day == "morgen" ? Day(-1) : day), ("factor", "Stress"));

        Assert.EndsWith("added=fehlt", resp.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Empty(Marks());
    }

    [Fact]
    public async Task DayMark_UnknownPerson_StoresNothing()
    {
        _ = await PostAsync(DiaryDayEndpoints.Path, ("personId", "nobody"), ("day", Day(0)), ("factor", "Stress"));

        Assert.Empty(Diary.For("nobody"));
        Assert.Empty(Marks());
    }

    [Fact]
    public async Task Complaint_WithDayChips_SetsTheMarkOfItsDay_AndOnlyWhenTheSheetShowedThem()
    {
        _ = await PostAsync("/diary/symptoms", ("personId", ProfileStore.DefaultId), ("complaint", "Headache"), ("strength", "2"), ("factor", "Stress"));
        Assert.Empty(Marks());

        _ = await PostAsync("/diary/symptoms", ("personId", ProfileStore.DefaultId), ("complaint", "Headache"), ("strength", "2"),
            (DiaryDayEndpoints.ShownField, "1"), ("factor", "Sick"));

        Assert.Equal(DayFactors.Sick, Assert.Single(Marks()).Factors);
        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));
        Assert.Contains("value=\"Sick\" checked", page, StringComparison.Ordinal);
    }
}
