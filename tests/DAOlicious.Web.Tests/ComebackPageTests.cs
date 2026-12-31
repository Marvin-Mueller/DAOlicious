using System.Net;
using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Import;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>The versions of a missed dish on the recipe page (docs/features/bring-back.md).</summary>
public sealed class ComebackPageTests : IDisposable
{
    private const string Page = "/recipe/lasagne";
    private const string Offer = "data-comeback-offer";
    private static readonly ComebackDish Improved =
        new ComebackDish("Lasagne").Next(new(0, new DateOnly(2026, 12, 20), "Lasagne eins", ["1 Zucchini"], ["Backen."], Missing: ["colour"]));

    private readonly TestDataDir _dir = new("dao-comeback-");
    private readonly FakeRecipeQuery _query = new();
    private readonly FakeRecipeImporter _importer = new();
    private readonly PageFactory _factory;
    private readonly HttpClient _client;

    public ComebackPageTests()
    {
        var people = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        _ = people.Save(ProfileStore.DefaultId, "Luca", IntoleranceSettings.Default);
        _query.Setup("lasagne", new RecipeDetail(
            "lasagne", "Lasagne", "manual", Verdict.Red, true,
            [new("2 Tomaten", "tomate", 2, null, "Defining")],
            [new("Tomate", "defining", "Avoid", [], false, "None", null, CanonicalName: "tomate")],
            ["Schichten."], Origin: "generated"));
        _factory = new PageFactory(_query, _importer, people, new DraftStore(Path.Combine(_dir, "drafts"), TimeProvider.System));
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    private RecipeExtrasStore Extras => _factory.Services.GetRequiredService<RecipeExtrasStore>();

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _dir.Dispose();
    }

    private async Task<string> PageAsync() => WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(Page, UriKind.Relative)));

    private async Task<string> SavedDraftAsync(string action, params (string Name, string Value)[] fields)
    {
        using var answer = await _client.PostFormAsync(Page, action, fields.Select(f => KeyValuePair.Create(f.Name, f.Value)));
        var status = answer.Headers.Location!.OriginalString;
        Assert.StartsWith("/import/status/", status, StringComparison.Ordinal);
        _ = await _factory.Services.GetRequiredService<IImportJobScheduler>().WaitForCompletionAsync(Guid.Parse(status.Split('/')[^1]), CancellationToken.None);
        return Assert.Single(_importer.DraftCalls);
    }

    [Fact]
    public async Task ARedVersion_OffersItsNextVersion_NotAnotherNewDish()
    {
        Assert.Contains(Offer, await PageAsync(), StringComparison.Ordinal);

        Extras.SetComeback("lasagne", Improved);
        var page = await PageAsync();

        Assert.DoesNotContain(Offer, page, StringComparison.Ordinal);
        Assert.Contains("Nächste Version", page, StringComparison.Ordinal);
        Assert.DoesNotContain("wird deshalb ein eigenes Rezept", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task BringingBack_ReplacesTheRecipe()
    {
        Extras.SetComeback("lasagne", Improved);
        _importer.SetupOutcome(ImportOutcome.Success(new DAOlicious.Web.Localization.TextRef("Import.Done"), "lasagne"));

        var draft = await SavedDraftAsync(ComebackEndpoints.AgainPath, ("recipeId", "lasagne"), ("number", "1"));

        using var json = JsonDocument.Parse(await File.ReadAllTextAsync(draft));
        Assert.Equal("lasagne", json.RootElement.GetProperty("id").GetString());
        Assert.Equal(3, Extras.Get("lasagne").Comeback!.Current);
    }

    [Fact]
    public async Task BringingBack_ARecipeAnotherHouseholdHasToo_MakesARecipeOfItsOwn()
    {
        Extras.SetComeback("lasagne", Improved);
        _ = _query.Shared.Add("lasagne");
        Assert.Contains("wird deshalb ein eigenes Rezept", await PageAsync(), StringComparison.Ordinal);
        _importer.SetupOutcome(ImportOutcome.Success(new DAOlicious.Web.Localization.TextRef("Import.Done"), "eigen-2"));

        var draft = await SavedDraftAsync(ComebackEndpoints.AgainPath, ("recipeId", "lasagne"), ("number", "1"));

        using var json = JsonDocument.Parse(await File.ReadAllTextAsync(draft));
        Assert.Equal("", json.RootElement.GetProperty("id").GetString());
        Assert.Equal(2, Extras.Get("lasagne").Comeback!.Current);
        var own = Extras.Get("eigen-2").Comeback!;
        Assert.Equal(["Lasagne eins", "Lasagne"], own.Earlier!.Select(v => v.Title));
    }

    [Fact]
    public async Task SavingADraftAgain_LeadsToTheRecipe_AndKeepsItsVersions()
    {
        _importer.SetupOutcome(ImportOutcome.Success(new DAOlicious.Web.Localization.TextRef("Import.Done"), "lasagne"));
        var first = Drafted(new ComebackDraft("Lasagne"));
        var next = Drafted(new ComebackDraft("Lasagne", "lasagne", new(1, new DateOnly(2026, 12, 20), "Lasagne", [], [], Missing: ["colour"])));
        _ = await SubmitAsync(first);
        _ = await SubmitAsync(next);
        Assert.Equal(2, Extras.Get("lasagne").Comeback!.Current);

        Assert.EndsWith("/recipe/lasagne#versions", await SubmitAsync(first), StringComparison.Ordinal);
        Assert.EndsWith("/recipe/lasagne#versions", await SubmitAsync(next), StringComparison.Ordinal);
        using var opened = await _client.GetAsync(new Uri($"/import/draft/{first}", UriKind.Relative));

        Assert.EndsWith("/recipe/lasagne#versions", opened.Headers.Location!.OriginalString, StringComparison.Ordinal);
        Assert.Equal(2, _importer.DraftCalls.Count);
        Assert.Equal(2, Extras.Get("lasagne").Comeback!.Current);
    }

    [Fact]
    public async Task OtherTextFromASavedDraftsOldPage_StaysOnScreen_AndSaysSo()
    {
        _importer.SetupOutcome(ImportOutcome.Success(new DAOlicious.Web.Localization.TextRef("Import.Done"), "lasagne"));
        var draft = Drafted(new ComebackDraft("Lasagne"));
        _ = await SubmitAsync(draft);

        using var answer = await PostDraftAsync(draft, "2 Zucchini");
        var page = WebUtility.HtmlDecode(await answer.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Contains("Schon gespeichert", page, StringComparison.Ordinal);
        Assert.Contains("href=\"/recipe/lasagne#versions\"", page, StringComparison.Ordinal);
        Assert.Contains("2 Zucchini", page, StringComparison.Ordinal);
        _ = Assert.Single(_importer.DraftCalls);

        // Back from the recipe the text is still there; discarding it leads to the recipe again.
        var address = new Uri($"/import/draft/{draft}", UriKind.Relative);
        Assert.Contains("2 Zucchini", await _client.GetStringAsync(address), StringComparison.Ordinal);
        using var discarded = await PostDraftAsync(draft, "2 Zucchini", "discard");
        using var opened = await _client.GetAsync(address);
        Assert.EndsWith("/recipe/lasagne#versions", opened.Headers.Location!.OriginalString, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TwoDraftsOfOneVersion_KeepWhatWasMissingWithTheVersionItWasSaidAbout()
    {
        Extras.SetComeback("lasagne", new ComebackDish("Lasagne"));
        _importer.SetupOutcome(ImportOutcome.Success(new DAOlicious.Web.Localization.TextRef("Import.Done"), "lasagne"));
        var cooked = new ComebackVersion(1, new DateOnly(2026, 12, 20), "Lasagne", [], []);
        var creamier = Drafted(new ComebackDraft("Lasagne", "lasagne", cooked with { Missing = ["creaminess"] }));
        var redder = Drafted(new ComebackDraft("Lasagne", "lasagne", cooked with { Missing = ["colour"] }));

        _ = await SubmitAsync(creamier);
        _ = await SubmitAsync(redder);

        var earlier = Extras.Get("lasagne").Comeback!.Earlier!;
        Assert.Equal(["creaminess"], earlier[0].Missing!);
        Assert.Null(earlier[1].Missing);
    }

    [Fact]
    public async Task ABookAddedOnASavedDraftsOldPage_IsNotDroppedSilently()
    {
        _importer.SetupOutcome(ImportOutcome.Success(new DAOlicious.Web.Localization.TextRef("Import.Done"), "lasagne"));
        var draft = Drafted(new ComebackDraft("Lasagne"));
        _ = await SubmitAsync(draft);

        using var answer = await PostDraftAsync(draft, "1 Zucchini", "save", KeyValuePair.Create("Form.BookTitle", "Kochbuch"));

        Assert.Contains("Schon gespeichert", await answer.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFailedSave_KeepsWhatWasMissing()
    {
        Extras.SetComeback("lasagne", new ComebackDish("Lasagne"));
        var cooked = new ComebackVersion(1, new DateOnly(2026, 12, 20), "Lasagne", [], [], Missing: ["texture"], Note: "mehr Sauce");
        var draft = Drafted(new ComebackDraft("Lasagne", "lasagne", cooked));
        _importer.SetupOutcome(ImportOutcome.Failed(new DAOlicious.Web.Localization.TextRef("Import.Error.NoResult")));
        _ = await SubmitAsync(draft);
        _importer.SetupOutcome(ImportOutcome.Success(new DAOlicious.Web.Localization.TextRef("Import.Done"), "lasagne"));

        _ = await SubmitAsync(draft);

        var version = Assert.Single(Extras.Get("lasagne").Comeback!.Earlier!);
        Assert.Equal(["texture"], version.Missing!);
        Assert.Equal("mehr Sauce", version.Note);
    }

    [Fact]
    public async Task TextSentDuringASaveThatFails_StaysOnTheDraft_AndCanBeSaved()
    {
        var saving = new TaskCompletionSource();
        _importer.SaveUntil = saving.Task;
        _importer.SetupOutcome(ImportOutcome.Failed(new DAOlicious.Web.Localization.TextRef("Import.Error.NoResult")));
        var draft = Drafted(new ComebackDraft("Lasagne"));
        var address = new Uri($"/import/draft/{draft}", UriKind.Relative);
        using var first = await PostDraftAsync(draft, "1 Zucchini");
        using var late = await PostDraftAsync(draft, "2 Zucchini");
        Assert.Contains("Wird schon gespeichert", await late.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        saving.SetResult();
        await WaitForSavesAsync();

        var open = await _client.GetStringAsync(address);
        Assert.Contains("2 Zucchini", open, StringComparison.Ordinal);
        Assert.DoesNotContain("data-scroll-here", open, StringComparison.Ordinal);

        _importer.SetupOutcome(ImportOutcome.Success(new DAOlicious.Web.Localization.TextRef("Import.Done"), "lasagne"));
        using var again = await PostDraftAsync(draft, "2 Zucchini");
        await WaitForSavesAsync();

        // Saved now, so the page has nothing left to say.
        using var opened = await _client.GetAsync(address);
        Assert.EndsWith("/recipe/lasagne#versions", opened.Headers.Location!.OriginalString, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TwoSaveJobsOfOneDraft_CountItsVersionOnce()
    {
        Extras.SetComeback("lasagne", new ComebackDish("Lasagne"));
        _importer.SetupOutcome(ImportOutcome.Success(new DAOlicious.Web.Localization.TextRef("Import.Done"), "lasagne"));
        var draft = Drafted(new ComebackDraft("Lasagne", "lasagne", new(1, new DateOnly(2026, 12, 20), "Lasagne", [], [])));

        _ = Jobs.EnqueueSaveDraft(draft);
        await WaitForSavesAsync();
        _ = Jobs.EnqueueSaveDraft(draft);
        await WaitForSavesAsync();

        Assert.Equal(2, Extras.Get("lasagne").Comeback!.Current);
    }

    private IImportJobScheduler Jobs => _factory.Services.GetRequiredService<IImportJobScheduler>();

    /// <summary>A draft the ingest has written already.</summary>
    private string Drafted(ComebackDraft comeback)
    {
        var drafts = _factory.Services.GetRequiredService<DraftStore>();
        var id = drafts.CreateComeback(new("Lasagne", [], 2), comeback, "/")!;
        File.WriteAllText(drafts.DraftFileOf(id), """{"title": "Lasagne", "source_kind": "generated", "ingredients": ["1 Zucchini"], "instructions": ["Backen."]}""");
        return id;
    }

    /// <summary>Saves the draft's page as it was open, waits for the job and returns where it led.</summary>
    private async Task<string> SubmitAsync(string draft)
    {
        using var answer = await PostDraftAsync(draft, "1 Zucchini");
        await WaitForSavesAsync();
        return answer.Headers.Location!.OriginalString;
    }

    /// <summary>Sends the draft's page; the token comes from another page, as when an old one is still open.</summary>
    private Task<HttpResponseMessage> PostDraftAsync(string draft, string ingredients, string action = "save", params KeyValuePair<string, string>[] more) =>
        _client.PostFormAsync(Page, $"/import/draft/{draft}",
        [
            new("_handler", "draft-form"), new("Form.Action", action), new("Form.Title", "Lasagne"),
            new("Form.Ingredients", ingredients), new("Form.Steps", "Backen."), .. more,
        ]);

    private async Task WaitForSavesAsync()
    {
        foreach (var job in Jobs.Recent(int.MaxValue).Where(j => j.Kind == ImportJobKind.SaveDraft))
        {
            _ = await Jobs.WaitForCompletionAsync(job.Id, CancellationToken.None);
        }
    }

    private sealed class PageFactory(IRecipeQuery query, IRecipeImporter importer, ProfileStore people, DraftStore drafts) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            _ = builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?> { ["Daolicious:DbPath"] = ":memory:" }));
            _ = builder.UseSetting("Daolicious:ProfilesPath", people.FilePath);
            _ = builder.UseSetting("DAOLICIOUS_LLM_FIXTURE", "answer.json");
            _ = builder.ConfigureServices(services =>
            {
                _ = services.RemoveAll<IRecipeQuery>();
                _ = services.AddSingleton(query);
                _ = services.RemoveAll<IRecipeImporter>();
                _ = services.AddSingleton(importer);
                // The daily limit counts folders: with the shared default folder, other tests use it up.
                _ = services.RemoveAll<DraftStore>().AddSingleton(drafts);
            });
        }
    }
}
