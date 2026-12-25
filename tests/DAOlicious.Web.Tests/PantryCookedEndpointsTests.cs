using System.Net;
using DAOlicious.Data;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>The end of cooking: one post takes what was cooked out of the pantry and stores "How was it?".</summary>
public sealed partial class ShoppingEndpointsTests
{
    private const string CookPath = "/recipe/gratin/cook";

    private RecipeExtras Extras => new RecipeExtrasStore(Path.Combine(_dir, RecipeExtrasStore.FileName)).Get("gratin");

    private Task<string> TextAsync(string url) => _client.GetStringAsync(new Uri(url, UriKind.Relative))
        .ContinueWith(t => WebUtility.HtmlDecode(t.Result), TaskScheduler.Default);

    /// <summary>Finishes the gratin and returns the address it leads to.</summary>
    private async Task<string> FinishAsync(params (string Name, string Value)[] fields)
    {
        using var resp = await _client.PostFormAsync(CookPath, CookFinish.Path,
            [new("recipeId", "gratin"), .. fields.Select(f => KeyValuePair.Create(f.Name, f.Value))]);
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        return resp.Headers.Location!.OriginalString;
    }

    [Fact]
    public async Task Finish_TakesOutWhatIsClear_AsksOnlyAboutTheRest_AndUndoPutsItBack()
    {
        _ = Pantry.Add("Kartoffeln", "vegetables", new DateOnly(2026, 12, 1));
        _ = Pantry.Update("KARTOFFELN", 1000, "g", null);
        _ = Pantry.Add("Laktosefreie Sahne", "dairy", new DateOnly(2026, 12, 1));
        _ = Pantry.Add("Tee", "drinks", new DateOnly(2026, 12, 1));

        var cook = await TextAsync(CookPath);
        Assert.Contains("name=\"empty\" value=\"LAKTOSEFREIE SAHNE\"", cook, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"empty\" value=\"KARTOFFELN\"", cook, StringComparison.Ordinal);
        Assert.Contains("form=\"cook-finish\"", cook, StringComparison.Ordinal);

        var next = await FinishAsync(("empty", "LAKTOSEFREIE SAHNE"));

        Assert.StartsWith($"/recipe/gratin?{CookFinish.Param}=", next, StringComparison.Ordinal);
        var left = Pantry.All();
        Assert.Equal(["Kartoffeln", "Tee"], left.Select(p => p.Name));
        Assert.Equal([new PantryAmount(200, "g")], left[0].Amounts);
        _ = Assert.NotNull(left[0].Opened);
        Assert.Contains("Zu Hause abgezogen: 800 g Kartoffeln, Laktosefreie Sahne", (await TextAsync(next)).Replace('\u00a0', ' '), StringComparison.Ordinal);
        Assert.Contains("Abgezogen nach Kartoffelgratin", await TextAsync(PantryEndpoints.PagePath), StringComparison.Ordinal);

        using var undo = await PostAsync(PantryEndpoints.PagePath, CookFinish.UndoPath, new() { ["id"] = next.Split('=')[^1], ["from"] = "pantry" });

        Assert.Equal(PantryEndpoints.PagePath, undo.Headers.Location?.OriginalString);
        var back = Pantry.All().ToDictionary(p => p.Name);
        Assert.Equal([new PantryAmount(1000, "g")], back["Kartoffeln"].Amounts);
        Assert.Null(back["Kartoffeln"].Opened);
        Assert.Contains("Laktosefreie Sahne", back.Keys);
        Assert.DoesNotContain("data-pantry-cooked", await TextAsync(PantryEndpoints.PagePath), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Finish_Twice_TakesOutOnce_AndStillStoresTheAnswer()
    {
        _ = Pantry.Add("Kartoffeln", "vegetables", new DateOnly(2026, 12, 1));
        _ = Pantry.Update("KARTOFFELN", 2000, "g", null);

        _ = await FinishAsync();
        _ = await FinishAsync(("person", _robin.Id), ("answer", CookFinish.Good));

        Assert.Equal([new PantryAmount(1200, "g")], Assert.Single(Pantry.All()).Amounts);
        Assert.Equal(_robin.Id, Assert.Single(Extras.Tried ?? []).PersonId);
    }

    [Fact]
    public async Task Good_AnswersForThePeopleNamed_AndIsNoFinalYes()
    {
        var next = await FinishAsync(("person", _robin.Id), ("answer", CookFinish.Good));

        var tried = Assert.Single(Extras.Tried ?? []);
        Assert.Equal((_robin.Id, true), (tried.PersonId, tried.Tolerated));
        _ = Assert.NotNull(tried.At);
        Assert.Equal((_robin.Id, CookFinish.GoodStars), Assert.Single(Extras.Ratings ?? []) is var r ? (r.PersonId, r.Stars) : default);
        Assert.Contains("Gemerkt für Robin", await TextAsync(next), StringComparison.Ordinal);

        using var undo = await PostAsync("/recipe/gratin", CookFinish.UndoPath, new() { ["id"] = next.Split('=')[^1] });

        Assert.Equal("/recipe/gratin", undo.Headers.Location?.OriginalString);
        Assert.Null(Extras.Tried);
        Assert.Null(Extras.Ratings);
    }

    [Fact]
    public async Task Good_KeepsAnEarlierAnswer()
    {
        var store = new RecipeExtrasStore(Path.Combine(_dir, RecipeExtrasStore.FileName));
        _ = store.SetTried("gratin", _robin.Id, tolerated: false, "Bauchweh", new DateOnly(2026, 12, 1));

        _ = await FinishAsync(("person", _robin.Id), ("answer", CookFinish.Good));

        Assert.Equal((false, "Bauchweh"), Assert.Single(Extras.Tried ?? []) is var t ? (t.Tolerated, t.Note) : default);
    }

    [Fact]
    public async Task Except_StoresOnlyWhatWasNotGood_AndAsksForTheIngredient()
    {
        var next = await FinishAsync(
            ("person", _robin.Id), ("person", ProfileStore.DefaultId),
            ("notTolerated", _robin.Id), ("notLiked", ProfileStore.DefaultId));

        Assert.EndsWith("#vertragen", next, StringComparison.Ordinal);
        var tried = (Extras.Tried ?? []).ToDictionary(t => t.PersonId, t => t.Tolerated);
        Assert.Equal((false, true), (tried[_robin.Id], tried[ProfileStore.DefaultId]));
        // Robin said nothing about the taste.
        Assert.Equal((ProfileStore.DefaultId, CookFinish.NotLikedStars), Assert.Single(Extras.Ratings ?? []) is var r ? (r.PersonId, r.Stars) : default);
    }

    [Fact]
    public async Task Complaints_WithinTheHoursAfter_TakeTheGoodAnswerBack()
    {
        _ = await FinishAsync(("person", _robin.Id), ("answer", CookFinish.Good));
        var at = Assert.Single(Extras.Tried ?? []).At!.Value;
        var store = new RecipeExtrasStore(Path.Combine(_dir, RecipeExtrasStore.FileName));

        store.WithdrawEarly(ProfileStore.DefaultId, at.AddHours(1));
        store.WithdrawEarly(_robin.Id, at.AddHours(30));
        _ = Assert.Single(Extras.Tried ?? []);

        store.WithdrawEarly(_robin.Id, at.AddHours(3));
        Assert.Null(Extras.Tried);
        _ = Assert.Single(Extras.Ratings ?? []); // the taste was still good
    }

    [Fact]
    public async Task Finish_NothingAtHomeOrAnUnknownRecipe_ChangesNothing()
    {
        Assert.Contains("data-cook-finish=\"ask\"", await TextAsync(CookPath), StringComparison.Ordinal);
        Assert.Equal("/recipe/gratin", await FinishAsync(("person", _robin.Id)));
        Assert.Null(Extras.Tried); // "Done" alone says nothing about how it was

        _ = Pantry.Add("Kartoffeln", "vegetables", new DateOnly(2026, 12, 1));
        using var resp = await PostAsync(CookPath, CookFinish.Path, new() { ["recipeId"] = "gibts-nicht", ["empty"] = "KARTOFFELN" });

        Assert.Equal("/", resp.Headers.Location?.OriginalString);
        _ = Assert.Single(Pantry.All());
    }

    [Fact]
    public async Task Finish_AsWritten_TakesOutTheOriginal_AndAsksAboutNoSubstitute()
    {
        _ = Pantry.Add("Sahne", "dairy", new DateOnly(2026, 12, 1));
        _ = Pantry.Add("Laktosefreie Sahne", "dairy", new DateOnly(2026, 12, 1));

        var cook = await TextAsync($"{CookPath}?version=original");
        Assert.Contains("value=\"SAHNE\"", cook, StringComparison.Ordinal);
        Assert.DoesNotContain("value=\"LAKTOSEFREIE SAHNE\"", cook, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"notWorked\"", cook, StringComparison.Ordinal);

        var next = await FinishAsync(("version", "original"), ("empty", "SAHNE"));

        Assert.StartsWith($"/recipe/gratin?version=original&{CookFinish.Param}=", next, StringComparison.Ordinal);
        Assert.Equal("Laktosefreie Sahne", Assert.Single(Pantry.All()).Name);
    }

    [Fact]
    public async Task Substitute_WorkedUnlessTicked_AndUndoForgetsIt()
    {
        _ = await _client.GetAsync(new Uri($"/profile/choose?id={_robin.Id}", UriKind.Relative));
        Assert.Contains("name=\"notWorked\"", await TextAsync(CookPath), StringComparison.Ordinal);
        var row = new SubstituteWorkedRow("sahne", "Laktosefreie Sahne", "Sahne", "Laktosefreie Sahne", null);

        var next = await FinishAsync(("person", _robin.Id), ("notWorked", CookFinish.SwapValue(row)));

        Assert.False(Assert.Single(Swaps()).Worked);
        using var undo = await PostAsync("/recipe/gratin", CookFinish.UndoPath, new() { ["id"] = next.Split('=')[^1] });
        Assert.Empty(Swaps());

        _ = await FinishAsync(("person", _robin.Id), ("answer", CookFinish.Good));
        Assert.True(Assert.Single(Swaps()).Worked);

        IReadOnlyList<SubstituteAnswer> Swaps()
        {
            return [.. new SubstituteExperienceStore(Path.Combine(_dir, SubstituteExperienceStore.FileName)).ForRecipe("gratin")];
        }
    }

    [Fact]
    public async Task Finish_KeepsWhatThePartyLeftOut()
    {
        _query.Setup("nudeln", new RecipeDetail(
            "nudeln", "Nudeln", "manual", Domain.Verdict.Yellow, false,
            [new("200 g Nudeln", "nudeln", 200, "g", "Defining"), new("50 ml Sahne", "sahne", 50, "ml", "Supporting")],
            [new("Sahne", "supporting", "WellTolerated", [], false, "High", null, CanonicalName: "sahne")],
            []));
        _ = await _client.GetAsync(new Uri($"/profile/choose?id={_robin.Id}", UriKind.Relative));
        _ = Pantry.Add("Nudeln", "pantry", new DateOnly(2026, 12, 1));
        _ = Pantry.Add("Sahne", "dairy", new DateOnly(2026, 12, 1));

        Assert.DoesNotContain("value=\"SAHNE\"", await TextAsync("/recipe/nudeln/cook"), StringComparison.Ordinal);
        using var resp = await _client.PostFormAsync("/recipe/nudeln/cook", CookFinish.Path,
            [new("recipeId", "nudeln"), new("empty", "NUDELN"), new("empty", "SAHNE")]);

        Assert.Equal("Sahne", Assert.Single(Pantry.All()).Name);
    }

    [Fact]
    public async Task Finish_TwoTapsThatWaitedLong_TakeOutOnce_AndCanStillBeUndone()
    {
        _ = Pantry.Add("Kartoffeln", "vegetables", new DateOnly(2026, 12, 1));
        _ = Pantry.Update("KARTOFFELN", 2000, "g", null);
        Waited(TimeSpan.FromHours(10));

        _ = await FinishAsync();
        _ = await FinishAsync(("person", _robin.Id), ("answer", CookFinish.Good));

        Assert.Equal([new PantryAmount(1200, "g")], Assert.Single(Pantry.All()).Amounts);
        Assert.Contains("data-pantry-cooked", await TextAsync(PantryEndpoints.PagePath), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Finish_CountsForWhoeverItWasCookedFor()
    {
        new RecipeExtrasStore(Path.Combine(_dir, RecipeExtrasStore.FileName)).SetServings("gratin", 1);
        _ = Pantry.Add("Kartoffeln", "vegetables", new DateOnly(2026, 12, 1));
        _ = Pantry.Update("KARTOFFELN", 5000, "g", null);
        _ = await _client.GetAsync(new Uri($"/profile/choose?id={_robin.Id}", UriKind.Relative));

        _ = await FinishAsync(("party", $"{ProfileStore.DefaultId},{_robin.Id}"), ("guests", "1"));

        Assert.Equal([new PantryAmount(5000 - (3 * 800), "g")], Assert.Single(Pantry.All()).Amounts);
    }

    [Fact]
    public async Task Undo_KeepsAnAnswerGivenSince()
    {
        var next = await FinishAsync(("person", _robin.Id), ("answer", CookFinish.Good));
        _ = new RecipeExtrasStore(Path.Combine(_dir, RecipeExtrasStore.FileName))
            .SetTried("gratin", _robin.Id, tolerated: true, null, DateOnly.FromDateTime(DateTime.UtcNow));

        using var undo = await PostAsync("/recipe/gratin", CookFinish.UndoPath, new() { ["id"] = next.Split('=')[^1] });

        Assert.Null(Assert.Single(Extras.Tried ?? []).At);
    }

    [Fact]
    public async Task Good_ArrivingAfterTheComplaints_SaysNothingAboutTolerance()
    {
        var now = DateTimeOffset.UtcNow;
        _ = new Diary.DiaryStore(Path.Combine(_dir, Diary.DiaryStore.FileName)).Add(
            new Domain.DiaryEntry("", _robin.Id, now.AddHours(-2), Domain.DiaryKind.Complaint, Complaints: Domain.Complaints.Stomach, Strength: 1), now);
        Waited(TimeSpan.FromHours(3));

        _ = await FinishAsync(("person", _robin.Id), ("answer", CookFinish.Good));

        Assert.Null(Extras.Tried);
        _ = Assert.Single(Extras.Ratings ?? []);
    }

    /// <summary>The next posts come from a phone that had no connection for so long.</summary>
    private void Waited(TimeSpan age) => _client.DefaultRequestHeaders.Add(
        Pwa.InstantReplayMiddleware.AgeHeader, age.TotalMilliseconds.ToString("0", System.Globalization.CultureInfo.InvariantCulture));
}
