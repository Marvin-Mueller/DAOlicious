using System.Text.Json.Nodes;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Import;
using DAOlicious.Web.Operations;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>"Restore from the ZIP": own recipes (no link) are stored again from their text.</summary>
public sealed class DataRestoreOwnRecipesTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-restore-own-" + Guid.NewGuid().ToString("N"));
    private readonly FakeRecipeQuery _query = new();
    private readonly ImportJobScheduler _jobs = new(TimeProvider.System);
    private readonly DraftStore _drafts;

    public DataRestoreOwnRecipesTests()
    {
        _ = Directory.CreateDirectory(_dir);
        _drafts = new DraftStore(Path.Combine(_dir, "import-drafts"), TimeProvider.System);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void AnOwnRecipeFromTheExport_BecomesAReadyDraftUnderItsOldId_AndIsSaved()
    {
        var own = new RecipeDetail("eigen-abc", "Omas Rüebli", "manual", Verdict.Green, false,
            [new("500 g Rüebli", "rüebli", 500, "g", "Defining"), new("1 EL Butter", "butter", 1, "EL", "Supporting")],
            [], ["Rüebli schälen.", "In Butter dünsten."], PrepTimeMinutes: 10, CookTimeMinutes: 20, TotalTimeMinutes: 30, Servings: 4);
        var restored = RoundTrip(own);

        var (queued, stored, missing) = DataRestoreEndpoints.QueueMissing(restored, new FakeRecipeQuery(), _jobs, _drafts);

        Assert.Equal((0, 1, 0), (queued, stored, missing));
        var job = Assert.Single(_jobs.Recent(10));
        Assert.Equal(ImportJobKind.SaveDraft, job.Kind);
        var draft = JsonNode.Parse(File.ReadAllText(Assert.Single(Directory.GetFiles(_drafts.Root, "draft.json", SearchOption.AllDirectories))))!;
        Assert.Equal("eigen-abc", (string?)draft["id"]);
        Assert.Equal("text", (string?)draft["source_kind"]);
        Assert.Equal("Omas Rüebli", (string?)draft["title"]);
        Assert.Equal(["500 g Rüebli", "1 EL Butter"], draft["ingredients"]!.AsArray().Select(n => (string?)n));
        Assert.Equal(["Rüebli schälen.", "In Butter dünsten."], draft["instructions"]!.AsArray().Select(n => (string?)n));
        Assert.Equal(4, (int?)draft["servings"]);
        Assert.Equal(30, (int?)draft["total_time_minutes"]);
        Assert.Null((string?)draft["source_url"]);
    }

    [Fact]
    public void AnOwnRecipeWithASourceLink_IsStoredFromItsText_NotImportedFromTheLink()
    {
        var result = new RestoreResult(null, 1, [new("eigen-abc", "https://www.instagram.com/p/abc/", "Ei-Nudeln", ["2 Eier"])]);

        var counts = DataRestoreEndpoints.QueueMissing(result, _query, _jobs, _drafts);

        Assert.Equal((0, 1, 0), counts);
        Assert.Equal(ImportJobKind.SaveDraft, Assert.Single(_jobs.Recent(10)).Kind);
        var draft = JsonNode.Parse(File.ReadAllText(Assert.Single(Directory.GetFiles(_drafts.Root, "draft.json", SearchOption.AllDirectories))))!;
        Assert.Equal("https://www.instagram.com/p/abc/", (string?)draft["source_url"]);
    }

    [Fact]
    public void AnOwnRecipeThatIsStillThere_IsLeftAlone()
    {
        _query.Setup("eigen-abc", new RecipeDetail("eigen-abc", "Da", "manual", Verdict.Green, false, [], [], []));
        var result = new RestoreResult(null, 1, [new("eigen-abc", null, "Da", ["1 Apfel"])]);

        var counts = DataRestoreEndpoints.QueueMissing(result, _query, _jobs, _drafts);

        Assert.Equal((0, 0, 0), counts);
        Assert.Empty(_jobs.Recent(10));
    }

    [Theory]
    [InlineData("eigen-1", "", "1 Apfel")]
    [InlineData("eigen-1", "Apfelmus", "")]
    [InlineData("eigen/../x", "Apfelmus", "1 Apfel")]
    [InlineData("eigen 1", "Apfelmus", "1 Apfel")]
    public void WithoutUsableTextOrId_ItStaysMissing(string id, string title, string ingredient)
    {
        var result = new RestoreResult(null, 1, [new(id, null, title, [ingredient])]);

        var counts = DataRestoreEndpoints.QueueMissing(result, _query, _jobs, _drafts);

        Assert.Equal((0, 0, 1), counts);
        Assert.Empty(_jobs.Recent(10));
        Assert.False(Directory.Exists(_drafts.Root));
    }

    [Fact]
    public void OurVersionFromTheExport_IsSavedAgainAfterItsRecipe()
    {
        var ours = new RecipeDetail("chefkoch-1", "Unser Gratin", "https://www.chefkoch.de/rezepte/1/gratin.html", Verdict.Green, false,
            [new("500 g Kartoffeln", "kartoffel", 500, "g", "Defining"), new("200 ml Hafersahne", "hafersahne", 200, "ml", "Supporting")],
            [], ["Schneiden.", "Backen."], CookTimeMinutes: 45, RestTimeMinutes: 10, Servings: 2)
        { Own = new OwnVersionNote(1, 0) };
        var restored = RoundTrip(ours);
        var empty = new FakeRecipeQuery();

        var counts = DataRestoreEndpoints.QueueMissing(restored, empty, _jobs, _drafts);
        var queuedOurs = DataRestoreEndpoints.QueueOurs(restored, empty, _jobs, _drafts);

        Assert.Equal((1, 0, 0), counts);
        Assert.Equal((1, 0), queuedOurs);
        Assert.Equal([ImportJobKind.Recipe, ImportJobKind.SaveDraft], _jobs.Recent(10).OrderBy(j => j.EnqueuedAt).Select(j => j.Kind));
        var draft = JsonNode.Parse(File.ReadAllText(Assert.Single(Directory.GetFiles(_drafts.Root, "draft.json", SearchOption.AllDirectories))))!;
        Assert.Equal(DraftStore.OwnVersionKind, (string?)draft["source_kind"]);
        Assert.Equal("chefkoch-1", (string?)draft["id"]);
        Assert.Equal("Unser Gratin", (string?)draft["title"]);
        Assert.Equal(["500 g Kartoffeln", "200 ml Hafersahne"], draft["ingredients"]!.AsArray().Select(n => (string?)n));
        Assert.Equal(2, (int?)draft["servings"]);
        Assert.Equal(45, (int?)draft["cook_time_minutes"]);
        Assert.Equal(10, (int?)draft["rest_time_minutes"]);
    }

    [Fact]
    public void OurVersionFromAnOlderZip_KeepsTheOriginalsRestTime()
    {
        var original = new RecipeDetail("chefkoch-3", "Gratin", "https://www.chefkoch.de/rezepte/3/gratin.html", Verdict.Green, false, [], [], [], RestTimeMinutes: 20);
        _query.Setup("chefkoch-3", original);
        var older = new RestoreRecipe("chefkoch-3", original.SourceUrl, Ours: new OwnVersionExport("Unser Gratin", 2, null, 45, null, ["1 Kartoffel"], []));

        var queued = DataRestoreEndpoints.QueueOurs(new RestoreResult(null, 1, [older]), _query, _jobs, _drafts);

        Assert.Equal((1, 0), queued);
        var draft = JsonNode.Parse(File.ReadAllText(Assert.Single(Directory.GetFiles(_drafts.Root, "draft.json", SearchOption.AllDirectories))))!;
        Assert.Equal(20, (int?)draft["rest_time_minutes"]);
    }

    [Fact]
    public void OurVersionWhoseRecipeDoesNotComeBackUnderItsId_IsSkippedAndCounted()
    {
        var ours = new OwnVersionExport("Unser Gratin", 2, null, null, null, ["1 Kartoffel"], []);
        var noLinkNoText = new RestoreRecipe("web-0000000000000001", null, Ours: ours);
        var otherId = new RestoreRecipe("ext-7", "https://www.chefkoch.de/rezepte/7/gratin.html", Ours: ours);
        var fromText = new RestoreRecipe("own-1", null, "Gratin", ["1 Kartoffel"], Ours: ours);

        var queued = DataRestoreEndpoints.QueueOurs(new RestoreResult(null, 3, [noLinkNoText, otherId, fromText]), new FakeRecipeQuery(), _jobs, _drafts);

        Assert.Equal((1, 2), queued);
        _ = Assert.Single(_jobs.Recent(10));
    }

    [Fact]
    public void OurVersionThatIsStillThere_OrWithoutText_IsLeftAlone()
    {
        var kept = new RecipeDetail("chefkoch-1", "Unser Gratin", "https://x.example/1", Verdict.Green, false, [], [], []) { Own = new OwnVersionNote(1, 0) };
        _query.Setup("chefkoch-1", kept);
        var withOurs = new RestoreRecipe("chefkoch-1", "https://x.example/1", Ours: new OwnVersionExport("Unser Gratin", 2, null, null, null, ["1 Kartoffel"], []));
        var noText = new RestoreRecipe("chefkoch-2", "https://x.example/2", Ours: new OwnVersionExport(" ", 2, null, null, null, ["1 Kartoffel"], []));

        var queued = DataRestoreEndpoints.QueueOurs(new RestoreResult(null, 1, [withOurs, noText]), _query, _jobs, _drafts);

        Assert.Equal((0, 0), queued);
        Assert.Empty(_jobs.Recent(10));
    }

    /// <summary>Through the real export and restore, so the field names of both sides must match.</summary>
    private RestoreResult RoundTrip(RecipeDetail recipe)
    {
        _query.Items.Add(new RecipeListItem(recipe.Id, recipe.Title, recipe.SourceUrl, recipe.Verdict, false, []));
        _query.Setup(recipe.Id, recipe);
        var files = new HouseholdFiles("home", _dir, Path.Combine(_dir, "profiles.json"));
        using var zip = new MemoryStream();
        _ = DataExport.Write(files, "test", _query, new Dictionary<string, RecipeExtras>(StringComparer.Ordinal), zip, Now);
        zip.Position = 0;
        var result = DataRestore.Restore(files, zip, Now);
        Assert.Null(result.Problem);
        return result;
    }
}
