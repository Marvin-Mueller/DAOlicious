using DAOlicious.Web.Import;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>Times and servings typed into the recipe forms: ranges, empty = unknown.</summary>
public sealed class RecipeFormNumbersTests
{
    [Theory]
    [InlineData(null, true, null)]
    [InlineData("  ", true, null)]
    [InlineData("0", true, 0)]
    [InlineData(" 45 ", true, 45)]
    [InlineData("2880", true, 2880)]
    [InlineData("2881", false, null)]
    [InlineData("-5", false, null)]
    [InlineData("1,5", false, null)]
    [InlineData("abc", false, null)]
    public void Minutes(string? text, bool ok, int? expected)
    {
        Assert.Equal(ok, RecipeFormNumbers.TryMinutes(text, out var minutes));
        Assert.Equal(expected, minutes);
    }

    [Theory]
    [InlineData("", true, null)]
    [InlineData("1", true, 1)]
    [InlineData("4", true, 4)]
    [InlineData("50", true, 50)]
    [InlineData("0", false, null)]
    [InlineData("51", false, null)]
    [InlineData("vier", false, null)]
    public void Servings(string? text, bool ok, int? expected)
    {
        Assert.Equal(ok, RecipeFormNumbers.TryServings(text, out var servings));
        Assert.Equal(expected, servings);
    }

    [Fact]
    public void Format_ShowsPlainNumbersOrNothing()
    {
        Assert.Equal("1200", RecipeFormNumbers.Format(1200));
        Assert.Null(RecipeFormNumbers.Format(null));
    }
}

/// <summary>The draft check page shows and keeps the times and servings of a new recipe.</summary>
public sealed class DraftNumbersTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"drafts-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void Read_TakesTheNumbersTheReaderFound()
    {
        var store = new DraftStore(_root, TimeProvider.System);
        var id = Guid.NewGuid().ToString("N");
        var dir = Directory.CreateDirectory(Path.Combine(_root, id)).FullName;
        File.WriteAllText(Path.Combine(dir, "draft.json"), """
            {"title": "Kuchen", "ingredients": ["200 g Mehl"], "prep_time_minutes": 20,
             "cook_time_minutes": null, "total_time_minutes": 60, "servings": 4}
            """);

        Assert.Equal(new RecipeNumbers(20, null, 60, 4), store.Read(id)!.Numbers);
    }

    [Fact]
    public void SaveCorrections_WritesTheNumbers_AndKeepsTheRestTime()
    {
        var store = new DraftStore(_root, TimeProvider.System);
        var id = Guid.NewGuid().ToString("N");
        var dir = Directory.CreateDirectory(Path.Combine(_root, id)).FullName;
        File.WriteAllText(Path.Combine(dir, "draft.json"), """
            {"title": "Kuchen", "ingredients": ["200 g Mehl"], "rest_time_minutes": 30, "servings": 2}
            """);

        _ = store.SaveCorrections(id, "Kuchen", ["200 g Mehl"], [], new RecipeNumbers(15, 40, null, 6));

        Assert.Equal(new RecipeNumbers(15, 40, null, 6), store.Read(id)!.Numbers);
        Assert.Contains("\"rest_time_minutes\": 30", File.ReadAllText(Path.Combine(dir, "draft.json")), StringComparison.Ordinal);
    }

    [Fact]
    public void SaveCorrections_WithoutNumbers_KeepsWhatWasThere()
    {
        var store = new DraftStore(_root, TimeProvider.System);
        var id = store.CreateBlank();
        _ = store.SaveCorrections(id, "Suppe", ["1 l Wasser"], [], new RecipeNumbers(null, 30, null, 3));

        _ = store.SaveCorrections(id, "Suppe", ["1 l Wasser"], []);

        Assert.Equal(new RecipeNumbers(null, 30, null, 3), store.Read(id)!.Numbers);
    }
}

/// <summary>Draft check page end to end: fields filled, bad numbers stop the save.</summary>
public sealed class DraftPageNumbersTests : IDisposable
{
    private readonly RecipeListEndpointTests _host = new();

    public void Dispose() => _host.Dispose();

    private string NewDraft(RecipeNumbers numbers)
    {
        var drafts = _host.Services.GetRequiredService<DraftStore>();
        var id = drafts.CreateBlank();
        _ = drafts.SaveCorrections(id, "Omas Suppe", ["1 l Wasser"], [], numbers);
        return id;
    }

    [Fact]
    public async Task Page_ShowsTimesAndServingsOfTheDraft()
    {
        var id = NewDraft(new RecipeNumbers(10, 25, null, 4));

        var page = await _host.Client.GetStringAsync(new Uri($"/import/draft/{id}", UriKind.Relative));

        Assert.Contains("name=\"Form.Prep\" value=\"10\"", page, StringComparison.Ordinal);
        Assert.Contains("name=\"Form.Cook\" value=\"25\"", page, StringComparison.Ordinal);
        Assert.Contains("name=\"Form.Servings\" value=\"4\"", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Form.Servings", "0")]
    [InlineData("Form.Servings", "99")]
    [InlineData("Form.Total", "3000")]
    public async Task Save_WithBadNumber_KeepsTheDraftAndSaysWhy(string field, string value)
    {
        var id = NewDraft(new RecipeNumbers(null, null, null, 2));
        var url = $"/import/draft/{id}";
        var token = await _host.TokenAsync(url);

        var resp = await _host.PostAsync(url, token,
            ("_handler", "draft-form"), ("Form.Action", "save"), ("Form.Title", "Omas Suppe neu"),
            ("Form.Ingredients", "1 l Wasser"), (field, value));

        var page = await resp.Content.ReadAsStringAsync();
        // The body says why a post was refused (antiforgery, form name), which the status alone does not.
        Assert.True(resp.StatusCode == System.Net.HttpStatusCode.OK, $"{resp.StatusCode}: {page[..Math.Min(page.Length, 400)]}");
        Assert.Contains("notice--error", page, StringComparison.Ordinal);
        Assert.Contains("value=\"Omas Suppe neu\"", page, StringComparison.Ordinal);
        // The typed text is kept for later (open drafts), the bad number is not stored.
        var stored = _host.Services.GetRequiredService<DraftStore>().Read(id)!;
        Assert.Equal("Omas Suppe neu", stored.Title);
        Assert.Equal(2, stored.Numbers?.Servings);
    }

    [Fact]
    public async Task Save_RunsInTheBackground_AndShowsTheRecipeTakingShape()
    {
        var id = NewDraft(new RecipeNumbers(null, null, null, 2));
        var url = $"/import/draft/{id}";
        var token = await _host.TokenAsync(url);

        using var resp = await _host.PostAsync(url, token,
            ("_handler", "draft-form"), ("Form.Action", "save"), ("Form.Title", "Omas Suppe"),
            ("Form.Ingredients", "1 l Wasser"));

        var job = Assert.Single(_host.Services.GetRequiredService<IImportJobScheduler>().Recent(10), j => j.Kind == ImportJobKind.SaveDraft);
        Assert.EndsWith(ImportActivity.StatusHref(job.Id), resp.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.True(job.IsBackgroundImport);
        Assert.Equal("Omas Suppe", job.Sketch?.Title);
        Assert.Null(job.Sketch?.Ingredients); // the ingest names them, with their pictures
    }
}
