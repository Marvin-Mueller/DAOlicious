using System.Text.Json.Nodes;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Import;
using DAOlicious.Web.Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace DAOlicious.Web.Tests;

/// <summary>
/// A recipe read with certainty is stored without the check page and can be taken back; otherwise
/// the check page shows only what is unclear (ADR 0095).
/// </summary>
public sealed class DraftSureTests : IDisposable
{
    private readonly RecipeListEndpointTests _host = new();

    public DraftSureTests()
    {
        _host.Setup(new RecipeDetail(
            "suppe", "Linsensuppe", "manual", Verdict.Green, false,
            [new("200 g Linsen", "linsen", 200, "g", "Defining")], [], ["Kochen."]));
    }

    /// <inheritdoc/>
    public void Dispose() => _host.Dispose();

    private DraftStore Drafts => _host.Services.GetRequiredService<DraftStore>();

    private static JsonObject Soup() => new()
    {
        ["title"] = "Linsensuppe",
        ["ingredients"] = new JsonArray("200 g Linsen", "1 Zwiebel"),
        ["instructions"] = new JsonArray("Kochen."),
        ["source_kind"] = "text",
    };

    private async Task<string> DraftAsync(Action<JsonObject> change)
    {
        var id = Drafts.CreateBlank();
        var json = Soup();
        change(json);
        await File.WriteAllTextAsync(Drafts.DraftFileOf(id), json.ToJsonString());
        return id;
    }

    private Task<string> PageAsync(string path) => _host.Client.GetStringAsync(new Uri(path, UriKind.Relative));

    private async Task<(ImportJob Job, bool Stored)> ReadAsync(Action<JsonObject> change, bool saves = true, bool told = false)
    {
        var id = Drafts.CreateBlank();
        if (told)
        {
            Drafts.MarkTold(id, 0);
        }

        var json = Soup();
        change(json);
        var importer = new ReadingImporter(json.ToJsonString(), saves);
        var services = new ServiceCollection();
        _ = services.AddScoped<IRecipeImporter>(_ => importer);
        _ = services.AddSingleton(Drafts);
        await using var provider = services.BuildServiceProvider();
        var jobs = new ImportJobScheduler(TimeProvider.System);
        using var worker = new ImportJobWorker(jobs, provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<ImportJobWorker>.Instance);
        var job = jobs.EnqueueExtractDraft(id);
        await worker.RunJobAsync(job.Id, CancellationToken.None);
        return (jobs.Find(job.Id)!, Drafts.IsSaved(id));
    }

    [Fact]
    public async Task ACertainReading_IsStoredByTheSameJob()
    {
        var (job, stored) = await ReadAsync(json => json["sure"] = true);

        Assert.True(stored);
        Assert.Equal((ImportJobKind.SaveDraft, ImportJobState.Succeeded), (job.Kind, job.State));
        Assert.Equal("Linsensuppe", job.Sketch?.Title);
        Assert.Equal("/recipe/suppe?added=1", job.RecipeHref);
    }

    [Fact]
    public async Task AnUncertainReading_WaitsForThePerson()
    {
        var (job, stored) = await ReadAsync(json => json["sure"] = false);

        Assert.False(stored);
        Assert.Equal((ImportJobKind.ExtractDraft, ImportJobState.Succeeded), (job.Kind, job.State));
    }

    /// <summary>Whatever judged it: what a device heard is checked by a person, who also names the teller.</summary>
    [Fact]
    public async Task AToldRecipe_WaitsForThePerson_EvenWhenTheReadingCallsItselfCertain()
    {
        var (job, stored) = await ReadAsync(json => json["sure"] = true, told: true);

        Assert.False(stored);
        Assert.Equal((ImportJobKind.ExtractDraft, ImportJobState.Succeeded), (job.Kind, job.State));
    }

    /// <summary>Nothing here can tell whether the household has the post already, so the person decides.</summary>
    [Fact]
    public async Task APostThatMayBeThereAlready_WaitsForThePerson()
    {
        var (job, stored) = await ReadAsync(json => (json["sure"], json["stored_as"]) = (true, "social-1"));

        Assert.False(stored);
        Assert.Equal(ImportJobKind.ExtractDraft, job.Kind);
    }

    [Fact]
    public async Task StoringThatFails_LeavesTheDraftToOpen()
    {
        var (job, stored) = await ReadAsync(json => json["sure"] = true, saves: false);

        Assert.False(stored);
        Assert.Equal((ImportJobKind.SaveDraft, ImportJobState.Failed), (job.Kind, job.State));
    }

    /// <summary>Nobody looked at this one, so the history is where it can still be taken back later.</summary>
    [Fact]
    public async Task ACertainReading_IsNotedInTheHistory()
    {
        using var dir = new TestDataDir("dao-sure-note-");
        _ = Directory.CreateDirectory(dir);
        var db = Path.Combine(dir, "recipes.db");
        void Execute(string sql)
        {
            using var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={db};Pooling=False");
            conn.Open();
            using var cmd = conn.CreateCommand();
#pragma warning disable CA2100 // Fixed SQL of this test.
            cmd.CommandText = sql;
#pragma warning restore CA2100
            _ = cmd.ExecuteNonQuery();
        }

        Execute("""
            CREATE TABLE recipes (id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL,
                verdict INTEGER NOT NULL, has_unfixable_core INTEGER NOT NULL, ingredients_json TEXT NOT NULL,
                flags_json TEXT NOT NULL, instructions_json TEXT NOT NULL DEFAULT '[]',
                prep_time_minutes INTEGER, cook_time_minutes INTEGER, rest_time_minutes INTEGER,
                total_time_minutes INTEGER, image_path TEXT, origin TEXT, ingested_at TEXT NOT NULL);
            """);
        var json = Soup();
        json["sure"] = true;
        var importer = new ReadingImporter(json.ToJsonString(), saves: true, onSave: () => Execute("""
            INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, ingested_at)
                VALUES ('suppe', 'Linsensuppe', 'manual', 0, 0, '[]', '[]', '2026-12-08')
            """));
        var home = new Household.HouseholdStores(Household.HouseholdRegistry.HomeId, new Household.HouseholdFolder(dir), TimeProvider.System);
        var services = new ServiceCollection();
        _ = services.AddScoped<IRecipeImporter>(_ => importer);
        _ = services.AddSingleton(Drafts);
        _ = services.AddSingleton(new Household.SharedRecipes(db, dir));
        _ = services.AddSingleton(new Household.HouseholdRegistry(home));
        _ = services.AddSingleton(TimeProvider.System);
        await using var provider = services.BuildServiceProvider();
        var jobs = new ImportJobScheduler(TimeProvider.System);
        using var worker = new ImportJobWorker(jobs, provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<ImportJobWorker>.Instance);

        var job = jobs.EnqueueExtractDraft(Drafts.CreateBlank());
        await worker.RunJobAsync(job.Id, CancellationToken.None);

        Assert.Equal((ImportJobKind.SaveDraft, ImportJobState.Succeeded), (jobs.Find(job.Id)!.Kind, jobs.Find(job.Id)!.State));
        var note = Assert.Single(home.History.Recent(DateTimeOffset.UtcNow));
        Assert.Equal((History.HistorySource.RecipeAdded, "suppe", "Linsensuppe"), (note.Source, note.RecipeId, note.Title));
    }

    [Fact]
    public async Task ARecipeStoredUnchecked_CanBeTakenBack_OnlyRightAfterAdding()
    {
        Assert.Contains("action=\"/recipes/delete\" data-enhance class=\"notice__action\"", await PageAsync("/recipe/suppe?added=1"), StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"notice__action\"", await PageAsync("/recipe/suppe"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task WhereTheRecipePageLeadsBackTo_NoLongerOffersToTakeItBack()
    {
        var fields = (await PageAsync("/recipe/suppe?added=1")).Split("name=\"returnUrl\"").Skip(1)
            .Select(static part => part[..part.IndexOf('>', StringComparison.Ordinal)]).ToList();

        Assert.NotEmpty(fields);
        Assert.DoesNotContain(fields, static field => field.Contains("added=1", StringComparison.Ordinal));
    }

    /// <summary>The info link of the verdict, "Vertragen?" and the articles lead back here too.</summary>
    [Fact]
    public async Task NoLinkOfTheRecipePage_OffersToTakeItBackAgain()
    {
        var page = await PageAsync("/recipe/suppe?added=1");

        Assert.Contains("#vertragen", page, StringComparison.Ordinal);
        Assert.Contains("verdict-panel__info", page, StringComparison.Ordinal);
        Assert.DoesNotContain("added=1", page, StringComparison.Ordinal);
        Assert.DoesNotContain("added%3D1", page, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task TheCheckPage_ShowsOnlyWhatIsUnclear()
    {
        var id = await DraftAsync(json => (json["doubts"], json["uncertain"], json["left_out"], json["whole_unclear"]) =
            (new JsonArray(1), new JsonArray("1 Zwiebel"), new JsonArray("1 Ei"), false));

        var page = await PageAsync($"/import/draft/{id}");

        Assert.Contains("form form--unclear", page, StringComparison.Ordinal);
        Assert.Equal(2, page.Split("rows__row--doubt").Length);
        Assert.Contains("name=\"Form.Missed[0]\" value=\"1 Ei\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("draft-uncertain", page, StringComparison.Ordinal);
        Assert.Contains("page-subtitle", page, StringComparison.Ordinal);
        Assert.Equal(2, page.Split("aria-describedby=\"draft-doubt\"").Length);
        Assert.Contains("id=\"draft-doubt\"", page, StringComparison.Ordinal);
    }

    /// <summary>Among all lines the mark alone would be a state told by colour only.</summary>
    [Theory]
    [InlineData("""["1 Zwiebel"]""")]
    [InlineData("[]")]
    public async Task TheFullCheckPage_NamesTheLinesInDoubt(string uncertain)
    {
        var id = await DraftAsync(json => (json["doubts"], json["uncertain"], json["whole_unclear"]) =
            (new JsonArray(1), JsonNode.Parse(uncertain), true));

        var page = await PageAsync($"/import/draft/{id}");

        Assert.Equal(2, page.Split("<li>1 Zwiebel</li>").Length);
        Assert.Contains("draft-uncertain", page, StringComparison.Ordinal);
        Assert.Contains("aria-describedby=\"draft-doubt\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OnlyAMissedFood_IsTheOneQuestionOfThePage()
    {
        var id = await DraftAsync(json => json["left_out"] = new JsonArray("Butter"));

        var page = await PageAsync($"/import/draft/{id}");

        Assert.Contains("form form--unclear", page, StringComparison.Ordinal);
        Assert.Contains(Texts.For(UiLanguage.German)["Draft.Missed"], page, StringComparison.Ordinal);
        Assert.DoesNotContain("page-subtitle", page, StringComparison.Ordinal);
        Assert.DoesNotContain("draft-doubt", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"uncertain": ["Kochen."]}""")]
    [InlineData("""{"title": ""}""")]
    [InlineData("""{"instructions": []}""")]
    [InlineData("""{"translated_from": "en"}""")]
    [InlineData("""{"doubts": []}""")]
    [InlineData("""{"whole_unclear": true}""")]
    public async Task TheCheckPage_ShowsEverythingWhenMoreNeedsALook(string more)
    {
        var id = await DraftAsync(json =>
        {
            json["doubts"] = new JsonArray(1);
            foreach (var (key, value) in JsonNode.Parse(more)!.AsObject())
            {
                json[key] = value?.DeepClone();
            }
        });

        Assert.DoesNotContain("form--unclear", await PageAsync($"/import/draft/{id}"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ALineTheDraftMissed_IsAddedWhenPicked()
    {
        var id = await DraftAsync(json => json["left_out"] = new JsonArray("1 Ei", "2 EL Sahne"));
        var path = $"/import/draft/{id}";
        using var answer = await _host.Client.PostFormAsync(path, path, new Dictionary<string, string>
        {
            ["_handler"] = "draft-form",
            ["Form.Title"] = "Linsensuppe",
            ["Form.IngredientRows[0]"] = "200 g Linsen",
            ["Form.StepRows[0]"] = "Kochen.",
            ["Form.Missed[1]"] = "2 EL Sahne",
            ["Form.Action"] = "save",
        });

        Assert.Equal(["200 g Linsen", "2 EL Sahne"], Drafts.Read(id)!.Ingredients);
    }

    [Fact]
    public async Task TypedLines_ForgetTheMarksOfTheOldOnes()
    {
        var id = await DraftAsync(json => json["doubts"] = new JsonArray(1));

        Drafts.KeepTyped(id, new RecipeFormInput { Title = "Suppe", Ingredients = "1 Zwiebel" });

        Assert.Empty(Drafts.Read(id)!.Doubts);
    }

    /// <summary>Reads every draft as the given JSON.</summary>
    private sealed class ReadingImporter(string draft, bool saves, Action? onSave = null) : IRecipeImporter
    {
        public Task<ImportOutcome> ImportAsync(string url, string? householdId, IProgress<ImportProgress>? progress, CancellationToken ct) => throw new NotSupportedException();

        public Task<ImportOutcome> ReevaluateAsync(IProgress<ImportProgress>? progress, CancellationToken ct) => throw new NotSupportedException();

        public async Task<ImportOutcome> ExtractDraftAsync(string draftFolder, CancellationToken ct)
        {
            await File.WriteAllTextAsync(Path.Combine(draftFolder, "draft.json"), draft, ct);
            return ImportOutcome.Success(new TextRef("Draft.Ready"));
        }

        public Task<ImportOutcome> SaveDraftAsync(string draftFile, string? householdId, CancellationToken ct)
        {
            onSave?.Invoke();
            return Task.FromResult(saves ? ImportOutcome.Success(new TextRef("Draft.Ready"), "suppe") : ImportOutcome.Failed(new TextRef("Draft.Error.Failed")));
        }

        public Task<ImportOutcome> ImportProductAsync(string barcode, CancellationToken ct) => throw new NotSupportedException();

        public Task<ImportOutcome> ReadMenuAsync(string draftFolder, CancellationToken ct) => throw new NotSupportedException();

        public Task<ImportOutcome> RateMenuAsync(string draftFolder, CancellationToken ct) => throw new NotSupportedException();
    }
}
