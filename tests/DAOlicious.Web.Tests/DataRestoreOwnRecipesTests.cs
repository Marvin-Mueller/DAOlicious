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

    /// <summary>Through the real export and restore, so the field names of both sides must match.</summary>
    private RestoreResult RoundTrip(RecipeDetail recipe)
    {
        _query.Items.Add(new RecipeListItem(recipe.Id, recipe.Title, recipe.SourceUrl, recipe.Verdict, false, []));
        _query.Setup(recipe.Id, recipe);
        var paths = new OpsPaths(Path.Combine(_dir, "recipes.db"), Path.Combine(_dir, "profiles.json"),
            Path.Combine(_dir, "groups.json"), Path.Combine(_dir, "recipe-images"), "test", Now);
        using var zip = new MemoryStream();
        _ = DataExport.Write(paths, _query, new Dictionary<string, RecipeExtras>(StringComparer.Ordinal), zip, Now);
        zip.Position = 0;
        var result = DataRestore.Restore(paths, zip, Now);
        Assert.Null(result.Problem);
        return result;
    }
}
