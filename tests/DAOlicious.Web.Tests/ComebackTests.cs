using System.Text.Json;
using DAOlicious.Domain;
using DAOlicious.Web.Import;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>Bringing back a missed dish (docs/features/bring-back.md): versions, request and draft.</summary>
public sealed class ComebackTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 12, 24);
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"comeback-{Guid.NewGuid():N}");
    private readonly ManualTimeProvider _time = new();

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private static ComebackVersion Text(string title, params string[] missing) => new(0, Day, title, ["1 Zucchini"], ["Backen."], Missing: missing);

    [Fact]
    public void Next_NumbersTheVersions_AndKeepsOnlyTheLastTexts()
    {
        var dish = new ComebackDish("Lasagne");
        Assert.Equal(1, dish.Current);

        for (var i = 1; i <= ComebackDish.MaxEarlier + 2; i++)
        {
            dish = (dish with { LikeBefore = Day }).Next(Text($"v{i}"));
        }

        Assert.Equal(ComebackDish.MaxEarlier + 3, dish.Current);
        Assert.Equal(ComebackDish.MaxEarlier, dish.Earlier!.Count);
        Assert.Equal((3, "v3"), (dish.Earlier[0].Number, dish.Earlier[0].Title));
        Assert.Null(dish.LikeBefore); // a new version has to prove itself again
    }

    [Theory]
    [InlineData("  Omas \n Lasagne ", "Omas Lasagne")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void CleanDish_IsOneLineOrNothing(string? typed, string? expected) => Assert.Equal(expected, ComebackDish.CleanDish(typed));

    [Fact]
    public void Missing_KeepsKnownKeysOnce() =>
        Assert.Equal(["flavour", "colour"], ComebackMissing.Clean(["colour", "flavour", "colour", "<b>"]));

    [Fact]
    public void Missing_KeysMatchTheIngest()
    {
        var python = File.ReadAllText(Path.Combine(DataFilesTests.RepoRoot(), "ingest", "daolicious_ingest", "bring_back.py"));

        Assert.All(ComebackMissing.All, key => Assert.Contains($"    \"{key}\": \"", python, StringComparison.Ordinal));
    }

    [Fact]
    public void Request_CarriesTheCookedVersionAndWhatItLacked()
    {
        var request = new ComebackRequest("Lasagne", ["histamine"], 2, Previous: Text("Lasagne", "acidity") with { Note = "zu trocken" }, Earlier: [Text("alt", "colour")]);

        using var json = JsonDocument.Parse(request.ToJson());
        var root = json.RootElement;
        Assert.Equal("Lasagne", root.GetProperty("dish").GetString());
        Assert.Equal("1 Zucchini", root.GetProperty("previous").GetProperty("ingredients")[0].GetString());
        Assert.Equal("acidity", root.GetProperty("missing")[0].GetString());
        Assert.Equal("zu trocken", root.GetProperty("note").GetString());
        Assert.Equal("colour", root.GetProperty("earlier")[0].GetProperty("missing")[0].GetString());
    }

    [Fact]
    public void Drafts_ShareTheDailyCapWithLeftovers()
    {
        var store = new DraftStore(_root, _time);
        for (var i = 0; i < DraftStore.MaxGeneratedPerDay; i++)
        {
            Assert.NotNull(store.CreateGenerated(new(["Reis"], [], 2)));
        }

        Assert.Null(store.CreateComeback(new("Lasagne", [], 2), new("Lasagne"), "/"));
    }

    [Fact]
    public void Settle_TurnsTheDraftIntoTheRecipesNextVersion()
    {
        var store = new DraftStore(_root, _time);
        var id = Drafted(store, new ComebackDraft("Lasagne", "eigen-1", Text("asked", "texture") with { Note = "zu weich" }));

        store.SettleComeback(id, Text("cooked"));

        var saved = store.Comeback(id)!;
        Assert.Equal("cooked", saved.Replaces!.Title); // the text as it stands when the new one is saved
        Assert.Equal(["texture"], saved.Replaces.Missing!);
        Assert.Equal("zu weich", saved.Replaces.Note);
        Assert.Contains("\"id\": \"eigen-1\"", File.ReadAllText(store.DraftFileOf(id)), StringComparison.Ordinal);
    }

    [Fact]
    public void Settle_StartsAnew_WhenTheRecipeIsGone()
    {
        var store = new DraftStore(_root, _time);
        var id = Drafted(store, new ComebackDraft("Lasagne", "eigen-1", Text("asked")));

        store.SettleComeback(id, null);

        Assert.Equal(new ComebackDraft("Lasagne"), store.Comeback(id));
        Assert.DoesNotContain("eigen-1", File.ReadAllText(store.DraftFileOf(id)), StringComparison.Ordinal);
    }

    [Fact]
    public void Settle_CarriesTheVersionsToARecipeOfItsOwn_WhenAnotherHouseholdHasTheOldOne()
    {
        var store = new DraftStore(_root, _time);
        var id = Drafted(store, new ComebackDraft("Lasagne", "eigen-1", Text("asked", "texture")));

        store.SettleComeback(id, Text("v2"), new ComebackDish("Lasagne").Next(Text("v1", "colour")));

        var saved = store.Comeback(id)!;
        Assert.Null(saved.RecipeId);
        Assert.Equal(3, saved.Continues!.Current);
        Assert.Equal(["v1", "v2"], saved.Continues.Earlier!.Select(v => v.Title));
        Assert.Equal(["texture"], saved.Continues.Earlier![1].Missing!);
        Assert.DoesNotContain("eigen-1", File.ReadAllText(store.DraftFileOf(id)), StringComparison.Ordinal);
    }

    [Fact]
    public void ComebackSavedAt_LeadsToTheJob_ThenToTheRecipe()
    {
        var store = new DraftStore(_root, _time);
        var jobs = new ImportJobScheduler(_time);
        var id = Drafted(store, new ComebackDraft("Lasagne"));
        Assert.Null(jobs.ComebackSavedAt(store, id));

        var job = jobs.EnqueueSaveDraft(id);
        Assert.Equal($"/import/status/{job.Id}", jobs.ComebackSavedAt(store, id));

        store.MarkSaved(id, "eigen-1");
        Assert.Equal("/recipe/eigen-1#versions", new ImportJobScheduler(_time).ComebackSavedAt(store, id));
    }

    [Fact]
    public void ComebackSavedAt_LeavesOtherDraftsAlone()
    {
        var store = new DraftStore(_root, _time);
        var id = store.CreateGenerated(new(["Reis"], [], 2))!;
        store.MarkSaved(id, "eigen-1");

        Assert.Null(new ImportJobScheduler(_time).ComebackSavedAt(store, id));
    }

    [Fact]
    public void Next_DropsWhatWasSaidAboutAnotherVersion()
    {
        // Two drafts of version 1, both sent before the first was rated.
        var asked = Text("v1", "colour") with { Number = 1 };

        var dish = new ComebackDish("Lasagne").Next(Text("v1", "creaminess") with { Number = 1 }).Next(asked);

        Assert.Equal(["creaminess"], dish.Earlier![0].Missing!);
        Assert.Null(dish.Earlier[1].Missing);
    }

    [Fact]
    public void Extras_KeepTheDishAcrossARestart()
    {
        var path = Path.Combine(Directory.CreateDirectory(_root).FullName, RecipeExtrasStore.FileName);
        var store = new RecipeExtrasStore(path);
        store.SaveComeback("eigen-1", "Lasagne", null);
        store.SaveComeback("eigen-1", "Lasagne", Text("v1", "flavour"));

        var dish = new RecipeExtrasStore(path).Get("eigen-1").Comeback!;

        Assert.Equal(2, dish.Current);
        Assert.Equal(["flavour"], Assert.Single(dish.Earlier!).Missing!);
    }

    [Fact]
    public void Extras_KeepTheVersions_WhenTheFirstOneIsSavedAgain()
    {
        var store = new RecipeExtrasStore(Path.Combine(Directory.CreateDirectory(_root).FullName, RecipeExtrasStore.FileName));
        store.SaveComeback("eigen-1", "Lasagne", null);
        store.SaveComeback("eigen-1", "Lasagne", Text("v1"));

        store.SaveComeback("eigen-1", "Lasagne", null);

        Assert.Equal("v1", Assert.Single(store.Get("eigen-1").Comeback!.Earlier!).Title);
    }

    [Fact]
    public void Avoid_IsEmpty_ForAPartyWithoutRestrictions() =>
        Assert.Empty(LeftoverDraftRequest.AvoidOf([new IntoleranceSettings(false, false, false)]));

    /// <summary>A draft the ingest has written already.</summary>
    private static string Drafted(DraftStore store, ComebackDraft comeback)
    {
        var id = store.CreateComeback(new("Lasagne", [], 2), comeback, "/")!;
        File.WriteAllText(store.DraftFileOf(id), "{\"title\": \"Lasagne\", \"changes\": [\"Neu\"]}");
        Assert.Equal(["Neu"], store.ChangesOf(id));
        return id;
    }
}
