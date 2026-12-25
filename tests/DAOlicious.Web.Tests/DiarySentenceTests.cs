using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>The diary in one sentence (docs/features/diary-sentence.md): read, shown, stored only when confirmed.</summary>
public sealed partial class DiaryEndpointTests
{
    private async Task<string> SayAsync(string sentence, string page = DiaryEndpoints.PagePath)
    {
        using var resp = await _client.PostFormAsync(page, page, [new("_handler", "diary-sentence"), new("Sentence", sentence)]);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var html = WebUtility.HtmlDecode(await resp.Content.ReadAsStringAsync());
        var start = html.IndexOf("id=\"diary-sentence\"", StringComparison.Ordinal);
        Assert.True(start > 0, "The sheet with what was understood is missing.");
        return html[start..html.IndexOf("</form>", start, StringComparison.Ordinal)];
    }

    private void PlanDinner(string id, string title)
    {
        var today = _factory.Services.GetRequiredService<AudienceResolver>().Today();
        var plan = _factory.Services.GetRequiredService<MealPlanStore>();
        // In the morning "nach dem Abendessen" means yesterday's.
        Assert.True(plan.Add(today, MealSlot.Dinner, id, title, "", today));
        Assert.True(plan.Add(today.AddDays(-1), MealSlot.Dinner, id, title, "", today));
    }

    private static bool Ticked(string sheet, string value) =>
        System.Text.RegularExpressions.Regex.IsMatch(sheet, $"<input[^>]*value=\"{value}\"[^>]* checked");

    [Theory]
    [InlineData(DiaryEndpoints.PagePath)]
    [InlineData("/")]
    public async Task Sentence_IsOnlyShown_AndAsksAboutThePlannedDish(string page)
    {
        PlanDinner("shak", "Shakshuka");

        var sheet = await SayAsync("Starkes Bauchweh nach dem Abendessen", page);

        Assert.True(Ticked(sheet, "Stomach"));
        Assert.True(Ticked(sheet, "3"));
        Assert.Contains("value=\"shak\"", sheet, StringComparison.Ordinal);
        Assert.False(Ticked(sheet, "shak"), "Planned is not eaten.");
        Assert.Equal(page == "/", sheet.Contains("name=\"from\"", StringComparison.Ordinal));
        Assert.Empty(Diary.For(ProfileStore.DefaultId));
    }

    [Fact]
    public async Task Sentence_ThatNamesThePlannedDish_TicksIt()
    {
        PlanDinner("shak", "Shakshuka");

        var sheet = await SayAsync("Kopfweh nach der Shakshuka zum Abendessen");

        Assert.True(Ticked(sheet, "shak"));
        Assert.DoesNotContain("name=\"what\"", sheet, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sentence_AlreadyLoggedDish_IsNotAskedAgain()
    {
        PlanDinner("shak", "Shakshuka");
        var audiences = _factory.Services.GetRequiredService<AudienceResolver>();
        foreach (var day in new[] { audiences.Today(), audiences.Today().AddDays(-1) })
        {
            Assert.True(Diary.Add(new DiaryEntry("", ProfileStore.DefaultId, audiences.FromLocal(day.ToDateTime(new TimeOnly(0, 1))), DiaryKind.Meal, "shak", "Shakshuka"), DateTimeOffset.UtcNow));
        }

        Assert.DoesNotContain("value=\"shak\"", await SayAsync("Bauchweh nach dem Abendessen"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sentence_NotUnderstood_AsksForBoth_AndUnwellTicksOther()
    {
        var unsure = await SayAsync("Der Himmel ist blau");

        Assert.Contains("Nicht verstanden", unsure, StringComparison.Ordinal);
        Assert.Contains("name=\"complaint\"", unsure, StringComparison.Ordinal);
        Assert.Contains("name=\"what\"", unsure, StringComparison.Ordinal);
        Assert.Matches("<input id=\"diary-sentence-mealAt\"[^>]*type=\"datetime-local\"", unsure);
        Assert.True(Ticked(await SayAsync("Mir geht es nicht gut"), "Other"));
    }

    /// <summary>A second cheese bread would count twice in the hints.</summary>
    [Fact]
    public async Task Sentence_AboutALoggedMeal_LogsNoSecondOne()
    {
        var audiences = _factory.Services.GetRequiredService<AudienceResolver>();
        var midnight = audiences.FromLocal(audiences.Today().ToDateTime(new TimeOnly(0, 1)));
        Assert.True(Diary.Add(new DiaryEntry("", ProfileStore.DefaultId, midnight, DiaryKind.Meal, Title: "Käsebrot"), DateTimeOffset.UtcNow));
        var reading = DiarySentence.Read("Bauchweh nach dem Käsebrot", DiaryWords.For("de"), audiences.LocalNow(), _ => false, (_, _) => null);
        if (reading.MealAt.Date != audiences.LocalNow().Date)
        {
            // In the first hour of the day the bread was eaten yesterday.
            return;
        }

        Assert.DoesNotContain("name=\"what\"", await SayAsync("Bauchweh nach dem Käsebrot"), StringComparison.Ordinal);
        // Without a word on how it went, it is another one.
        Assert.Contains("value=\"Käsebrot\"", await SayAsync("Käsebrot gegessen"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Bauchweh nach dem Käsebrot", "Käsebrot", 12)]
    [InlineData("Käsebrot gut vertragen", "käsebrot", 12)]
    [InlineData("Bauchweh nach dem Käsebrot", "Spaghetti", null)]
    [InlineData("Um 20 Uhr Käsebrot gegessen, jetzt Bauchweh", "Käsebrot", null)]
    [InlineData("Käsebrot gegessen", "Käsebrot", null)]
    [InlineData("Bauchweh nach dem Käsebrot mit Lachs", "Käsebrot", null)]
    public void LoggedMeal_IsTheOneTheSentenceNames(string sentence, string title, int? hour)
    {
        var now = new DateTime(2026, 12, 11, 21, 30, 0, DateTimeKind.Unspecified);
        var reading = DiarySentence.Read(sentence, DiaryWords.For("de"), now, w => w is "KASEBROT", (_, _) => null);

        Assert.Equal(hour is { } h ? now.Date.AddHours(h) : null, SentenceProposal.Logged(reading, [(now.Date.AddHours(12), title), (now.Date.AddHours(-3), title)]));
    }

    [Fact]
    public async Task Sentence_LeftOpen_OffersAGoodDayUnticked_WithItsTime()
    {
        var sheet = await SayAsync("Heute Morgen alles gut");

        Assert.Contains("name=\"good\"", sheet, StringComparison.Ordinal);
        Assert.False(Ticked(sheet, "true"));
        Assert.Matches("<input id=\"diary-sentence-at\"[^>]*type=\"datetime-local\"", sheet);
        Assert.DoesNotContain("Nicht verstanden", sheet, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Confirmed_StoresTheMealWithItsFoods_TheComplaint_AndTheMark()
    {
        var resp = await PostAsync(
            DiarySentenceEndpoints.Path, ("personId", ProfileStore.DefaultId), ("complaint", "Stomach"), ("strength", "2"), ("note", "Bauchweh nach der Shakshuka mit Wein"),
            ("at", "2026-12-20T20:00"), ("planned", "shak"), ("mealAt", "2026-12-20T19:00"), ("what", ""), ("factor", "Alcohol"), ("from", "today"));

        Assert.Equal("/?added=eintrag", resp.Headers.Location?.OriginalString);
        var entries = Diary.For(ProfileStore.DefaultId);
        var meal = Assert.Single(entries, e => e.Kind == DiaryKind.Meal);
        Assert.Equal(("shak", 2), (meal.RecipeId, meal.Foods!.Count));
        var complaint = Assert.Single(entries, e => e.Kind == DiaryKind.Complaint);
        Assert.Equal((Complaints.Stomach, "Bauchweh nach der Shakshuka mit Wein", TimeSpan.FromHours(1)), (complaint.Complaints, complaint.Note, complaint.At - meal.At));
        Assert.Equal(DayFactors.Alcohol, Assert.Single(entries, e => e.Kind == DiaryKind.DayMark).Factors);
        Assert.Contains("Eingetragen.", await _client.GetStringAsync(new Uri("/?added=eintrag", UriKind.Relative)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Confirmed_KeepsTheDaysOtherMarks_AndAGoodDayNeverContradictsAComplaint()
    {
        _ = await PostAsync("/diary/day", ("personId", ProfileStore.DefaultId), ("day", "2026-12-20"), ("factor", "Stress"));
        _ = await PostAsync(DiarySentenceEndpoints.Path, ("personId", ProfileStore.DefaultId), ("at", "2026-12-20T20:00"), ("factor", "Exercise"), ("good", "true"));

        var entries = Diary.For(ProfileStore.DefaultId);
        Assert.Equal(DayFactors.Stress | DayFactors.Exercise, Assert.Single(entries, e => e.Kind == DiaryKind.DayMark).Factors);
        _ = Assert.Single(entries, e => e.Kind == DiaryKind.NoComplaints);

        _ = await PostAsync("/diary/symptoms", ("personId", ProfileStore.DefaultId), ("complaint", "Tired"), ("strength", "1"), ("at", "2026-12-19T20:00"));
        var resp = await PostAsync(DiarySentenceEndpoints.Path, ("personId", ProfileStore.DefaultId), ("at", "2026-12-19T21:00"), ("good", "true"));

        Assert.EndsWith("added=fehlt", resp.Headers.Location!.OriginalString, StringComparison.Ordinal);
        _ = Assert.Single(Diary.For(ProfileStore.DefaultId), e => e.Kind == DiaryKind.NoComplaints);
    }

    [Fact]
    public async Task Sentence_NamingADishInPart_KeepsTheWords_AndTicksNothing()
    {
        PlanDinner("pasta", "Pasta mit Zucchini");
        var sheet = await SayAsync("Suppe mit Zucchini zum Abendessen gegessen");

        Assert.Contains("value=\"pasta\"", sheet, StringComparison.Ordinal);
        Assert.False(Ticked(sheet, "pasta"));
        Assert.Contains("value=\"Suppe mit Zucchini\"", sheet, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sentence_ReadAsGood_OffersTheComplaintsToo_AndAPlannedDishShowsItsTime()
    {
        var good = await SayAsync("Alles gut");
        Assert.True(Ticked(good, "true"));
        Assert.Contains("name=\"complaint\"", good, StringComparison.Ordinal);
        // The note is stored with a complaint picked here, so it can be seen and changed.
        Assert.Matches("<input id=\"diary-sentence-note\"[^>]*value=\"Alles gut\"", good);

        PlanDinner("shak", "Shakshuka");
        Assert.Matches("<input id=\"diary-sentence-mealAt\"[^>]*T19:00\"", await SayAsync("Bauchweh nach dem Abendessen"));
    }

    [Fact]
    public async Task Confirmed_WineOfLastNight_MarksThatDay()
    {
        _ = await PostAsync(
            DiarySentenceEndpoints.Path, ("personId", ProfileStore.DefaultId), ("complaint", "Headache"), ("strength", "2"), ("at", "2026-12-20T08:00"),
            ("what", "Pizza und Wein"), ("mealAt", "2026-12-19T20:00"), ("factor", "Alcohol"), ("factor", "Stress"));

        var marks = Diary.For(ProfileStore.DefaultId).Where(e => e.Kind == DiaryKind.DayMark).ToDictionary(e => e.At.Day, e => e.Factors);
        Assert.Equal((DayFactors.Alcohol, DayFactors.Stress), (marks[19], marks[20]));
    }

    /// <summary>What the app itself gives as an example, it understands: a complaint, and no made-up food.</summary>
    [Fact]
    public void TheAppsOwnExamples_AreUnderstood() => Assert.All(UiLanguage.All, language =>
    {
        var texts = Texts.For(language);
        var placeholder = texts["Diary.Sentence.Placeholder"];
        var help = texts["Help.Sentence.A"];
        string[] examples =
        [
            placeholder[(placeholder.LastIndexOf(". ", StringComparison.Ordinal) + 2)..],
            // The first quote is the question, the second the example.
            help.Split(['„', '“', '”', '«', '»'])[3],
        ];

        foreach (var example in examples)
        {
            var reading = DiarySentence.Read(example, DiaryWords.For(language.BaseLanguage), new DateTime(2026, 12, 11, 21, 30, 0, DateTimeKind.Unspecified), _ => false, (_, _) => null);
            Assert.True(reading.HasComplaint, example);
            Assert.True(reading.Food is null, $"{example}: {reading.Food}");
        }
    });
}
