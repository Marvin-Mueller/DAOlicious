using System.Net;
using System.Text.RegularExpressions;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>The food diary's store and visibility rule (ADR 0025).</summary>
public sealed class DiaryStoreTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 19, 0, 0, TimeSpan.FromHours(1));
    private readonly TestDataDir _dir = new("dao-diary-");

    private string FilePath => Path.Combine(_dir, DiaryStore.FileName);

    /// <inheritdoc/>
    public void Dispose() => _dir.Dispose();

    private static DiaryEntry Meal(string person, DateTimeOffset at, string title = "Käsebrot") => new("", person, at, DiaryKind.Meal, Title: title);

    [Fact]
    public void Entries_ArePerPerson_NewestFirst_AndSurviveReload()
    {
        var store = new DiaryStore(FilePath);
        Assert.True(store.Add(Meal("kim", Now.AddHours(-3), "Frühstück"), Now));
        Assert.True(store.Add(new DiaryEntry("", "kim", Now.AddHours(-1), DiaryKind.Complaint, Complaints: Complaints.Headache | Complaints.Skin, Strength: 3, Note: " stark\n"), Now));
        Assert.True(store.Add(Meal("robin", Now), Now));

        var kim = new DiaryStore(FilePath).For("kim");

        Assert.Equal([DiaryKind.Complaint, DiaryKind.Meal], kim.Select(e => e.Kind));
        Assert.Equal((Complaints.Headache | Complaints.Skin, 3, "stark"), (kim[0].Complaints, kim[0].Strength, kim[0].Note));
        Assert.All(kim, e => Assert.False(string.IsNullOrEmpty(e.Id)));
        _ = Assert.Single(new DiaryStore(FilePath).For("robin"));
    }

    [Fact]
    public void IncompleteEntries_AreRefused()
    {
        var store = new DiaryStore(FilePath);

        Assert.False(store.Add(Meal("kim", Now, "  "), Now));
        Assert.False(store.Add(new DiaryEntry("", "kim", Now, DiaryKind.Complaint, Strength: 2), Now));
        Assert.Empty(store.For("kim"));
    }

    [Fact]
    public void Remove_TakesOnlyThePersonsOwnEntry_AndRemovePersonTakesAll()
    {
        var store = new DiaryStore(FilePath);
        _ = store.Add(Meal("kim", Now), Now);
        _ = store.Add(Meal("kim", Now.AddHours(-1)), Now);
        _ = store.Add(Meal("robin", Now), Now);
        var id = store.For("kim")[0].Id;

        store.Remove(id, "robin", Now);
        Assert.Equal(2, store.For("kim").Count);
        store.Remove(id, "kim", Now);
        _ = Assert.Single(store.For("kim"));

        store.RemovePerson("kim", Now);
        Assert.Empty(store.For("kim"));
        _ = Assert.Single(store.For("robin"));
    }

    [Fact]
    public void OldEntries_AreDroppedOnTheNextChange()
    {
        var store = new DiaryStore(FilePath);
        _ = store.Add(Meal("kim", Now.AddDays(-DiaryEntry.KeepDays - 1)), Now.AddDays(-DiaryEntry.KeepDays - 1));
        _ = store.Add(Meal("kim", Now), Now);

        _ = Assert.Single(store.For("kim"));
    }

    [Fact]
    public void Visible_IsTheOwnPersonAndPeopleWithoutAccount()
    {
        PersonProfile[] people = [new("kim", "Kim", IntoleranceSettings.Default), new("robin", "Robin", IntoleranceSettings.Default), new("kid", "Kid", IntoleranceSettings.Default)];
        var kim = new Account { Id = "a1", ProfileId = "kim" };
        var robin = new Account { Id = "a2", ProfileId = "robin" };
        var guest = new Account { Id = "a3" };

        Assert.Equal(["kim", "kid"], DiaryAccess.Visible(people, [kim, robin, guest], kim).Select(p => p.Id));
        Assert.Equal(["robin", "kid"], DiaryAccess.Visible(people, [kim, robin, guest], robin).Select(p => p.Id));
        Assert.Equal(["kid"], DiaryAccess.Visible(people, [kim, robin, guest], guest).Select(p => p.Id));
        Assert.Equal(["kim", "robin", "kid"], DiaryAccess.Visible(people, [kim, robin], null).Select(p => p.Id));
        // Robin's account was removed.
        Assert.Equal(["kim", "kid"], DiaryAccess.Visible(people, [kim], kim, new HashSet<string> { "robin" }).Select(p => p.Id));
        Assert.Equal(["kim", "robin", "kid"], DiaryAccess.MayActFor(people, [kim], kim).Select(p => p.Id));
        Assert.Equal(["kim", "kid"], DiaryAccess.MayActFor(people, [kim, robin], kim).Select(p => p.Id));
    }
}

/// <summary>The diary page and its form posts.</summary>
public sealed partial class DiaryEndpointTests : IDisposable
{
    private readonly TestDataDir _dir = new("dao-diary-web-");
    private readonly FakeQuery _query = new();
    private readonly DiaryFactory _factory;
    private readonly HttpClient _client;

    public DiaryEndpointTests()
    {
        _query.Add(new RecipeDetail("shak", "Shakshuka", "manual", Verdict.Red, true,
            [new("4 Tomaten", "Tomate", 4, null, "Defining"), new("2 Eier", "Ei", 2, null, "Defining")],
            [new("Tomate", "Defining", "Avoid", ["HistamineLiberator"], false, "None", null, CanonicalName: "Tomate")], []));
        _query.Add(new RecipeDetail("pasta", "Pasta mit Zucchini", "manual", Verdict.Green, false,
            [new("1 Zucchini", "Zucchini", 1, null, "Defining")], [], [], Servings: 2,
            Nutrition: new StoredNutrition(1m, [new StoredNutritionLine(0, 400m, new Nutrients(800m, 20m, 4m, 120m, 8m, 10m, 30m, 1.2m))], [], [])));
        _factory = new DiaryFactory(_dir, _query);
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        // A new household's diary and nutrition would still wait (ADR 0099).
        _factory.Services.GetRequiredService<HouseholdRegistry>().Home.Areas.ShowEverything();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _dir.Dispose();
    }

    private DiaryStore Diary => _factory.Services.GetRequiredService<DiaryStore>();

    private Task<HttpResponseMessage> PostAsync(string url, params (string Key, string Value)[] fields) =>
        _client.PostFormAsync(DiaryEndpoints.PagePath, url, fields.Select(f => KeyValuePair.Create(f.Key, f.Value)));

    [Fact]
    public async Task EmptyPage_OffersBothSheets_AndTheRecipeTitles()
    {
        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));

        Assert.Contains("popovertarget=\"diary-meal\"", page, StringComparison.Ordinal);
        Assert.Contains("popovertarget=\"diary-complaint\"", page, StringComparison.Ordinal);
        Assert.Contains("<option value=\"Shakshuka\">", page, StringComparison.Ordinal);
        Assert.Contains("Noch keine Einträge", page, StringComparison.Ordinal);
        Assert.Contains("data-tour=\"diary-add\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Meal_ByTitle_StoresTheRecipeWithItsFoods_AndShowsIt()
    {
        var resp = await PostAsync("/diary/meal", ("personId", ProfileStore.DefaultId), ("what", " shakshuka "), ("at", ""));

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal($"/diary?person={ProfileStore.DefaultId}&added=mahlzeit", resp.Headers.Location?.OriginalString);
        var meal = Assert.Single(Diary.For(ProfileStore.DefaultId));
        Assert.Equal(("shak", "Shakshuka"), (meal.RecipeId, meal.Title));
        Assert.Equal([new DiaryFood("Tomate", FoodLoads.Liberator), new DiaryFood("Ei")], meal.Foods);

        var page = await _client.GetStringAsync(new Uri(resp.Headers.Location!.OriginalString, UriKind.Relative));
        Assert.Contains("href=\"/recipe/shak\"", page, StringComparison.Ordinal);
        // A logged recipe shows its traffic light for the person, not a count of its loads.
        Assert.Contains("verdict--chip", page, StringComparison.Ordinal);
        Assert.DoesNotContain("1 Zutat mit Histamin oder Laktose", page, StringComparison.Ordinal);
        Assert.Contains("Mahlzeit eingetragen", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Meal_FreeText_And_PlannedChip()
    {
        _ = await PostAsync("/diary/meal", ("personId", ProfileStore.DefaultId), ("what", "Käsebrot"), ("at", "2026-01-01T08:15"));
        _ = await PostAsync("/diary/meal", ("personId", ProfileStore.DefaultId), ("recipeId", "pasta"));

        var meals = Diary.For(ProfileStore.DefaultId);
        Assert.Equal(2, meals.Count);
        Assert.Contains(meals, m => m is { Title: "Käsebrot", RecipeId: null, Foods: null });
        Assert.Contains(meals, m => m is { RecipeId: "pasta", Title: "Pasta mit Zucchini" });
    }

    [Fact]
    public async Task Meal_FromARecipe_KeepsOneServingsValues_ShowsTheDayTotal_AndTheReportAverage()
    {
        _ = await PostAsync("/diary/meal", ("personId", ProfileStore.DefaultId), ("recipeId", "pasta"));
        _ = await PostAsync("/diary/meal", ("personId", ProfileStore.DefaultId), ("what", "Käsebrot"));

        var meals = Diary.For(ProfileStore.DefaultId);
        Assert.Equal(400m, Assert.Single(meals, m => m.RecipeId == "pasta").Nutrition?.Values.EnergyKcal);
        Assert.Null(Assert.Single(meals, m => m.RecipeId is null).Nutrition);

        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));
        Assert.Matches(@"400 von 2\S{0,8}000 kcal", page);
        Assert.Contains("diary-item__energy\">400 kcal", page, StringComparison.Ordinal);
        Assert.Contains("href=\"shortcuts://run-shortcut?name=DAOlicious%20Health&amp;input=text&amp;text=", page, StringComparison.Ordinal);

        var report = await _client.GetStringAsync(new Uri($"/diary/report?person={ProfileStore.DefaultId}&parts=naehrwerte,eintraege", UriKind.Relative));
        Assert.Contains("Durchschnitt pro Tag, aus 1 Tag mit erfassten Mahlzeiten.", report, StringComparison.Ordinal);
        Assert.Contains("1 Mahlzeit ohne Werte", report, StringComparison.Ordinal);
        Assert.Contains("Pasta mit Zucchini · 400 kcal", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Complaint_IsStored_WithKindsStrengthAndNote()
    {
        var resp = await PostAsync("/diary/symptoms",
            ("personId", ProfileStore.DefaultId), ("complaint", "Headache"), ("complaint", "Skin"), ("complaint", "None"), ("strength", "3"), ("note", "Flush"));

        Assert.Equal($"/diary?person={ProfileStore.DefaultId}&added=beschwerden", resp.Headers.Location?.OriginalString);
        var entry = Assert.Single(Diary.For(ProfileStore.DefaultId));
        Assert.Equal((Complaints.Headache | Complaints.Skin, 3, "Flush"), (entry.Complaints, entry.Strength, entry.Note));
        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));
        Assert.Contains("Kopfschmerzen, Haut: Rötung, Juckreiz", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/diary/symptoms", "strength", "2")]
    [InlineData("/diary/meal", "what", " ")]
    public async Task Nothing_Chosen_SaysSo(string url, string key, string value)
    {
        var resp = await PostAsync(url, ("personId", ProfileStore.DefaultId), (key, value));

        Assert.EndsWith("added=fehlt", resp.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Empty(Diary.For(ProfileStore.DefaultId));
    }

    [Fact]
    public async Task UnknownPerson_StoresNothing()
    {
        var resp = await PostAsync("/diary/meal", ("personId", "nobody"), ("what", "Käsebrot"));

        Assert.Equal(DiaryEndpoints.PagePath, resp.Headers.Location?.OriginalString);
        Assert.Empty(Diary.For("nobody"));
    }

    [Fact]
    public async Task Delete_RemovesTheEntry()
    {
        _ = await PostAsync("/diary/meal", ("personId", ProfileStore.DefaultId), ("what", "Käsebrot"));
        var id = Diary.For(ProfileStore.DefaultId)[0].Id;

        var resp = await PostAsync("/diary/delete", ("personId", ProfileStore.DefaultId), ("id", id));

        Assert.EndsWith("added=geloescht", resp.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Empty(Diary.For(ProfileStore.DefaultId));
    }

    [Fact]
    public async Task Delete_CanBeTakenBack_InItsPlace_ByThatPersonOnly()
    {
        var other = _factory.Services.GetRequiredService<ProfileStore>().Save(null, "Robin", IntoleranceSettings.Default);
        foreach (var what in (string[])["Käsebrot", "Apfel", "Reis"])
        {
            _ = await PostAsync("/diary/meal", ("personId", ProfileStore.DefaultId), ("what", what), ("at", "2026-12-01T12:00"));
        }

        var before = Diary.For(ProfileStore.DefaultId);
        var id = before[1].Id;
        _ = await PostAsync("/diary/delete", ("personId", ProfileStore.DefaultId), ("id", id), ("removed", "true"));
        Assert.Equal(2, Diary.For(ProfileStore.DefaultId).Count);

        _ = await PostAsync("/diary/delete", ("personId", other.Id), ("id", id), ("removed", "false"));
        Assert.Equal(2, Diary.For(ProfileStore.DefaultId).Count);
        Assert.Empty(Diary.For(other.Id));

        _ = await PostAsync("/diary/delete", ("personId", ProfileStore.DefaultId), ("id", id), ("removed", "false"));
        Assert.Equal(before.Select(e => e.Id), Diary.For(ProfileStore.DefaultId).Select(e => e.Id));
    }

    [Fact]
    public async Task TriedAnswers_ShowOnTheirDay()
    {
        _ = _factory.Services.GetRequiredService<RecipeExtrasStore>().SetTried("pasta", ProfileStore.DefaultId, false, "Bauchweh",
            _factory.Services.GetRequiredService<AudienceResolver>().Today());

        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));

        Assert.Contains("href=\"/recipe/pasta#vertragen\"", page, StringComparison.Ordinal);
        Assert.Contains("Nicht vertragen", page, StringComparison.Ordinal);
        Assert.Contains("Bauchweh", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DeletingThePerson_DeletesTheirDiary()
    {
        var people = _factory.Services.GetRequiredService<ProfileStore>();
        var other = people.Save(null, "Robin", IntoleranceSettings.Default);
        _ = await PostAsync("/diary/meal", ("personId", other.Id), ("what", "Käsebrot"));
        _ = Assert.Single(Diary.For(other.Id));

        _ = await PostAsync("/profile/delete", ("id", other.Id));

        Assert.Empty(Diary.For(other.Id));
    }

    [Fact]
    public async Task Hints_ShowSuspects_AndNotingPutsThemIntoTheProfile()
    {
        var now = DateTimeOffset.UtcNow;
        for (var i = 1; i <= 10; i++)
        {
            var at = now.AddDays(-i);
            var tomato = i <= 4;
            _ = Diary.Add(new DiaryEntry("", ProfileStore.DefaultId, at, DiaryKind.Meal, Title: tomato ? "Shakshuka" : "Reis",
                Foods: [tomato ? new DiaryFood("Tomate", FoodLoads.Liberator) : new DiaryFood("Reis")]), now);
            _ = i <= 3
                ? Diary.Add(new DiaryEntry("", ProfileStore.DefaultId, at.AddHours(2), DiaryKind.Complaint, Complaints: Complaints.Headache, Strength: 2), now)
                : Diary.Add(new DiaryEntry("", ProfileStore.DefaultId, at, DiaryKind.NoComplaints), now);
        }

        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));
        Assert.Contains("Vor Beschwerden öfter dabei", page, StringComparison.Ordinal);
        Assert.Contains("Setzt Histamin frei", page, StringComparison.Ordinal);
        Assert.Contains(">3 von 4<", page, StringComparison.Ordinal);
        Assert.Contains("name=\"word\" value=\"Tomate\"", page, StringComparison.Ordinal);
        Assert.Contains("6 Mahlzeiten, nie Beschwerden", page, StringComparison.Ordinal);

        var resp = await PostAsync("/diary/remember", ("personId", ProfileStore.DefaultId), ("word", "Tomate"), ("word", "Unbekannt"));

        Assert.EndsWith("added=gemerkt", resp.Headers.Location?.OriginalString, StringComparison.Ordinal);
        var settings = _factory.Services.GetRequiredService<ProfileStore>().Find(ProfileStore.DefaultId)!.Settings;
        Assert.Equal(["Tomate"], settings.NotTolerated);
        page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));
        Assert.DoesNotContain("name=\"word\" value=\"Tomate\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Hints_WithFewEntries_SayHowManyAreNeeded()
    {
        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));

        Assert.Contains("0 von 10", page, StringComparison.Ordinal);
        Assert.Contains("keine Diagnose", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Report_ListsThePeriod_WithCountsAndTheNote()
    {
        _ = await PostAsync("/diary/meal", ("personId", ProfileStore.DefaultId), ("what", "Shakshuka"));
        _ = await PostAsync("/diary/symptoms", ("personId", ProfileStore.DefaultId), ("complaint", "Headache"), ("strength", "3"), ("note", "Flush"));
        var now = DateTimeOffset.UtcNow;
        _ = Diary.Add(new DiaryEntry("", ProfileStore.DefaultId, now.AddDays(-20), DiaryKind.Meal, Title: "Alter Eintrag"), now);

        var diary = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));
        Assert.Contains($"href=\"/diary/report?person={ProfileStore.DefaultId}\"", diary, StringComparison.Ordinal);

        var report = await _client.GetStringAsync(new Uri($"/diary/report?person={ProfileStore.DefaultId}&weeks=2", UriKind.Relative));
        Assert.Contains("Tagebuch-Bericht", report, StringComparison.Ordinal);
        Assert.Contains("keine Diagnose", report, StringComparison.Ordinal);
        Assert.Contains("1 Mahlzeiten und 1-mal Beschwerden eingetragen.", report, StringComparison.Ordinal);
        Assert.Contains("1-mal, davon 1-mal stark", report, StringComparison.Ordinal);
        Assert.Contains("Shakshuka", report, StringComparison.Ordinal);
        Assert.DoesNotContain("Flush", report, StringComparison.Ordinal); // notes only when chosen (docs/features/doctor-report.md)
        Assert.DoesNotContain("Alter Eintrag", report, StringComparison.Ordinal);
        Assert.Contains("data-print", report, StringComparison.Ordinal);

        var month = await _client.GetStringAsync(new Uri($"/diary/report?person={ProfileStore.DefaultId}&weeks=4", UriKind.Relative));
        Assert.Contains("Alter Eintrag", month, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StartPageAndManifest_LinkTheDiary()
    {
        var start = await _client.GetStringAsync(new Uri("/", UriKind.Relative));
        var manifest = await _client.GetStringAsync(new Uri("/manifest.webmanifest", UriKind.Relative));

        Assert.Contains("href=\"/diary\"", start, StringComparison.Ordinal);
        Assert.Contains("\"/diary\"", manifest, StringComparison.Ordinal);
    }

    private sealed class FakeQuery : IRecipeQuery
    {
        private readonly Dictionary<string, RecipeDetail> _db = [with(StringComparer.Ordinal)];

        /// <summary>When set, every read throws it (an unreadable recipe DB).</summary>
        public Exception? Failure { get; set; }

        public void Add(RecipeDetail detail) => _db[detail.Id] = detail;

        public RecipeDetail? GetById(string id, ContentLanguage? language = null) => Failure is { } f ? throw f : _db.GetValueOrDefault(id);

        public IReadOnlyList<string> IngredientNames(int max = 800) => Failure is { } f ? throw f : [];

        public IReadOnlyList<RecipeListItem> Query(RecipeFilter filter) => Failure is { } f ? throw f :
            [.. _db.Values.Where(d => !filter.HideRed || d.Verdict != Verdict.Red)
                .Select(d => new RecipeListItem(d.Id, d.Title, d.SourceUrl, d.Verdict, d.HasUnfixableCore, []))];
    }

    private sealed class DiaryFactory(string dir, IRecipeQuery query) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            _ = builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?> { ["Daolicious:DbPath"] = ":memory:" }));
            // The whole household lives in the temp folder (stores are built per household, ADR 0036).
            _ = builder.UseSetting("Daolicious:ProfilesPath", Path.Combine(dir, "profiles.json"));
            _ = builder.ConfigureServices(services =>
            {
                _ = services.RemoveAll<ProfileStore>().AddSingleton(new ProfileStore(Path.Combine(dir, "profiles.json")));
                _ = services.RemoveAll<DiaryStore>().AddSingleton(new DiaryStore(Path.Combine(dir, DiaryStore.FileName)));
                _ = services.RemoveAll<RecipeExtrasStore>().AddSingleton(new RecipeExtrasStore(Path.Combine(dir, RecipeExtrasStore.FileName)));
                // All household stores share the temp folder and its gate (ADR 0027).
                _ = services.RemoveAll<HouseholdFolder>().AddSingleton(new HouseholdFolder(dir));
                _ = services.RemoveAll<IRecipeQuery>().AddSingleton(query);
                _ = services.RemoveAll<IIngredientCatalog>().AddSingleton<IIngredientCatalog>(new FoodCatalog(query as FakeQuery));
            });
        }
    }
}

/// <summary>The hints on the diary page and "Avoid any of these?".</summary>
public sealed class DiaryHintsTests
{
    [Fact]
    public void Meals_AddTriedAnswers_OnlyWhenNotLoggedThatDay()
    {
        var day = new DateOnly(2026, 12, 7);
        var at = new DateTimeOffset(2026, 12, 7, 19, 0, 0, TimeSpan.FromHours(1));
        var query = new OneRecipe(new RecipeDetail("shak", "Shakshuka", "manual", Verdict.Red, true,
            [new("4 Tomaten", "Tomate", 4, null, "Defining")], [], []));
        DiaryEntry[] entries = [new("1", "kim", at, DiaryKind.Meal, "shak", "Shakshuka", [new("Tomate")])];

        var logged = DiaryHints.Meals(entries, [("shak", new TriedEntry("kim", false, day))], query, a => DateOnly.FromDateTime(a.DateTime));
        var notLogged = DiaryHints.Meals([], [("shak", new TriedEntry("kim", false, day))], query, a => DateOnly.FromDateTime(a.DateTime));

        _ = Assert.Single(logged);
        var meal = Assert.Single(notLogged);
        Assert.True(meal.FollowedByComplaints);
        Assert.Equal([new DiaryFood("Tomate")], meal.Foods);
    }

    [Theory]
    [InlineData(0, true, 1, false)]
    [InlineData(1, true, 1, false)]
    [InlineData(1, false, 1, true)]
    [InlineData(2, true, 2, false)]
    public void Meals_AnsweredAfterMidnight_AreOneMeal_AndKeepTheAnswer(int daysLater, bool tolerated, int expected, bool complaints)
    {
        var at = new DateTimeOffset(2026, 12, 6, 19, 0, 0, TimeSpan.FromHours(1));
        var query = new OneRecipe(new RecipeDetail("shak", "Shakshuka", "manual", Verdict.Red, true,
            [new("4 Tomaten", "Tomate", 4, null, "Defining")], [], []));
        DiaryEntry[] entries =
        [
            new("1", "kim", at, DiaryKind.Meal, "shak", "Shakshuka", [new("Tomate")]),
            new("2", "kim", at.AddHours(1), DiaryKind.NoComplaints),
        ];
        var answer = new TriedEntry("kim", tolerated, new DateOnly(2026, 12, 6).AddDays(daysLater));

        var meals = DiaryHints.Meals(entries, [("shak", answer)], query, a => DateOnly.FromDateTime(a.DateTime));

        Assert.Equal(expected, meals.Count);
        Assert.Equal(complaints, meals[0].FollowedByComplaints);
    }

    /// <summary>Leftovers: the "no" is about today's meal, not about the same dish yesterday.</summary>
    [Fact]
    public void Meals_AnswerForTodaysMeal_LeavesYesterdaysAlone()
    {
        var at = new DateTimeOffset(2026, 12, 6, 19, 0, 0, TimeSpan.FromHours(1));
        var query = new OneRecipe(new RecipeDetail("shak", "Shakshuka", "manual", Verdict.Red, true,
            [new("4 Tomaten", "Tomate", 4, null, "Defining")], [], []));
        DiaryEntry[] entries =
        [
            new("1", "kim", at, DiaryKind.Meal, "shak", "Shakshuka", [new("Tomate")]),
            new("2", "kim", at.AddHours(1), DiaryKind.NoComplaints),
            new("3", "kim", at.AddDays(1), DiaryKind.Meal, "shak", "Shakshuka", [new("Tomate")]),
        ];

        var meals = DiaryHints.Meals(entries, [("shak", new TriedEntry("kim", false, new DateOnly(2026, 12, 7)))], query, a => DateOnly.FromDateTime(a.DateTime));

        Assert.Equal([(new DateOnly(2026, 12, 6), false), (new DateOnly(2026, 12, 7), true)], meals.Select(m => (m.On!.Value, m.FollowedByComplaints)));
    }

    /// <summary>An "all good" given right after cooking, past midnight: one meal, judged by the hours after it.</summary>
    [Theory]
    [InlineData(DiaryKind.NoComplaints, false)]
    [InlineData(DiaryKind.Complaint, true)]
    public void Meals_AnEarlyAllGoodAfterMidnight_IsTheLoggedMeal_AndHidesNoComplaint(DiaryKind after, bool complaints)
    {
        var at = new DateTimeOffset(2026, 12, 6, 22, 0, 0, TimeSpan.Zero);
        var query = new OneRecipe(new RecipeDetail("shak", "Shakshuka", "manual", Verdict.Red, true,
            [new("4 Tomaten", "Tomate", 4, null, "Defining")], [], []));
        DiaryEntry[] entries =
        [
            new("1", "kim", at, DiaryKind.Meal, "shak", "Shakshuka", [new("Tomate")]),
            new("2", "kim", at.AddHours(1), after),
            new("3", "kim", at.AddHours(4), after),
        ];
        var early = new TriedEntry("kim", true, new DateOnly(2026, 12, 7), At: at.AddHours(3));

        var meal = Assert.Single(DiaryHints.Meals(entries, [("shak", early)], query, a => DateOnly.FromDateTime(a.DateTime)));

        Assert.Equal((new DateOnly(2026, 12, 6), complaints), (meal.On!.Value, meal.FollowedByComplaints));
    }

    [Fact]
    public void Meals_AnAllGoodAfterCooking_CountsByTheHoursAfterIt()
    {
        var day = new DateOnly(2026, 12, 7);
        var at = new DateTimeOffset(2026, 12, 7, 19, 0, 0, TimeSpan.Zero);
        var query = new OneRecipe(new RecipeDetail("shak", "Shakshuka", "manual", Verdict.Red, true,
            [new("4 Tomaten", "Tomate", 4, null, "Defining")], [], []));
        var early = new TriedEntry("kim", true, day, At: at);

        Assert.Empty(Meals());
        Assert.False(Assert.Single(Meals(new DiaryEntry("1", "kim", at.AddHours(3), DiaryKind.NoComplaints, null, null, null))).FollowedByComplaints);
        Assert.True(Assert.Single(Meals(new DiaryEntry("1", "kim", at.AddHours(3), DiaryKind.Complaint, null, null, null))).FollowedByComplaints);

        IEnumerable<CountedMeal> Meals(params DiaryEntry[] entries)
        {
            return DiaryHints.Meals(entries, [("shak", early)], query, a => DateOnly.FromDateTime(a.DateTime));
        }
    }

    private sealed class OneRecipe(RecipeDetail recipe) : IRecipeQuery
    {
        public RecipeDetail? GetById(string id, ContentLanguage? language = null) => id == recipe.Id ? recipe : null;

        public IReadOnlyList<RecipeListItem> Query(RecipeFilter filter) => [];
    }
}
