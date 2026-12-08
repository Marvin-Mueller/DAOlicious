using DAOlicious.Web.EatingOut;
using DAOlicious.Web.Import;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace DAOlicious.Web.Tests;

/// <summary>Menu photo (wish 14c): menu drafts, the read and rate jobs and the household's menus.json.</summary>
public sealed class MenuDraftTests : IDisposable
{
    /// <summary>dishes.json as <c>menu_photo --rate</c> writes it (contract v1).</summary>
    private const string Dishes = """
        {"v": 1, "dishes": [
          {"name": "Risotto ai funghi",
           "lines": [{"text": "funghi porcini", "likely": false, "canonical_name": "steinpilz", "role": "Defining"},
                     {"text": "Parmesan", "likely": true, "canonical_name": "Parmesan", "role": "Supporting"}],
           "flags": [{"display_name": "Parmesan", "role": "supporting", "histamine_class": "Avoid"}],
           "likely": ["Parmesan"], "flags_version": 6},
          {"name": " ", "lines": [], "flags": [], "likely": [], "flags_version": 6}
        ]}
        """;

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"menu-drafts-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private DraftStore Drafts() => new(Path.Combine(_root, "drafts"), TimeProvider.System);

    private MenuStore Menus() => new(Path.Combine(_root, MenuStore.FileName));

    private static string Folder(DraftStore drafts, string? menuJson = null, bool withPhoto = false)
    {
        var id = Guid.NewGuid().ToString("N");
        var dir = Directory.CreateDirectory(drafts.FolderOf(id)).FullName;
        if (menuJson is not null)
        {
            File.WriteAllText(Path.Combine(dir, "menu.json"), menuJson);
        }

        if (withPhoto)
        {
            File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(Path.Combine(dir, "input")).FullName, "01.jpg"), [1, 2, 3]);
        }

        return id;
    }

    [Fact]
    public void OpenMenus_ListsReadAndRatedDrafts_NotKeptOnesOrPhotosOnly()
    {
        var drafts = Drafts();
        const string Menu = """{"v": 1, "language": "it", "dishes": [{"name": "Risotto", "type": null, "lines": []}, {"name": "Tiramisu", "type": null, "lines": []}, {"name": "Caffè", "type": null, "lines": []}]}""";
        var toCheck = Folder(drafts, Menu);
        var rated = Folder(drafts, Menu);
        File.WriteAllText(Path.Combine(drafts.FolderOf(rated), "dishes.json"), Dishes);
        var kept = Folder(drafts, Menu);
        drafts.MarkSaved(kept);
        _ = Folder(drafts, withPhoto: true);
        _ = Folder(drafts, "{broken");

        var open = drafts.OpenMenus();

        Assert.Equal(new[] { rated, toCheck }.Order(), open.Select(m => m.Id).Order());
        Assert.True(Assert.Single(open, m => m.Id == rated).Rated);
        var check = Assert.Single(open, m => m.Id == toCheck);
        Assert.False(check.Rated);
        Assert.Equal(["Risotto", "Tiramisu"], check.Dishes);
        Assert.Equal("it", check.Language);
    }

    [Fact]
    public void MenuDraft_ReadsTheIngestShape_AndWritesCorrectionsBack()
    {
        var drafts = Drafts();
        var id = Folder(drafts, """
            {"v": 1, "language": "it", "dishes": [{"name": "Risotto", "type": "risotto",
              "lines": [{"text": "funghi porcini", "de": "Steinpilz", "main": true}]}]}
            """);

        var menu = drafts.ReadMenu(id);

        Assert.NotNull(menu);
        Assert.Equal("it", menu.Language);
        Assert.Equal(new MenuDraftLine("funghi porcini", "Steinpilz", true), Assert.Single(Assert.Single(menu.Dishes).Lines));
        drafts.WriteMenu(id, menu with { Dishes = [menu.Dishes[0] with { Name = "Risotto ai funghi" }] });
        Assert.Equal("Risotto ai funghi", drafts.ReadMenu(id)!.Dishes[0].Name);
        Assert.Contains("\"de\": \"Steinpilz\"", File.ReadAllText(Path.Combine(drafts.FolderOf(id), "menu.json")), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("""{"v": 2, "language": "it", "dishes": []}""")]
    [InlineData("kaputt")]
    public void MenuDraft_MissingOtherVersionOrBroken_IsNull(string? json)
    {
        var drafts = Drafts();

        Assert.Null(drafts.ReadMenu(Folder(drafts, json)));
        Assert.Null(drafts.ReadMenu("../etc"));
    }

    [Fact]
    public void Store_KeepsRatedDishes_OnceAndNewestFirst()
    {
        var menus = Menus();
        var at = new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

        var menu = menus.Add("a", "it", Dishes, at);
        _ = menus.Add("b", "de", Dishes, at.AddHours(1));
        _ = menus.Add("a", "it", Dishes, at.AddHours(2));

        var dish = Assert.Single(menu!.Dishes);
        Assert.Equal([new("funghi porcini", false, "steinpilz", "Defining"), new("Parmesan", true, "Parmesan", "Supporting")], dish.Lines);
        Assert.Equal(["Parmesan"], dish.Likely);
        Assert.StartsWith("[{", dish.FlagsJson, StringComparison.Ordinal);
        Assert.Equal(["b", "a"], Menus().Recent().Select(m => m.Id));
        Assert.Equal(dish.Lines, Menus().Find("a")!.Dishes[0].Lines);
    }

    [Fact]
    public void Store_WithoutDishes_KeepsNothing_AndRemoveCanBeUndone()
    {
        var menus = Menus();

        Assert.Null(menus.Add("x", "it", """{"v": 1, "dishes": []}""", DateTimeOffset.UnixEpoch));
        Assert.Null(menus.Add("y", "it", "kaputt", DateTimeOffset.UnixEpoch));
        var kept = menus.Add("a", "it", Dishes, DateTimeOffset.UnixEpoch)!;

        Assert.True(menus.Remove(kept.Id));
        Assert.Empty(menus.Recent());
        Assert.Null(menus.Find("a"));
        Assert.True(menus.Restore("a"));
        Assert.Equal("a", Assert.Single(menus.Recent()).Id);

        // A removed menu is gone for good once the next one comes in.
        Assert.True(menus.Remove("a"));
        _ = menus.Add("b", "it", Dishes, DateTimeOffset.UnixEpoch);
        Assert.False(menus.Restore("a"));
        Assert.False(menus.Remove("zzz"));
    }

    [Fact]
    public async Task Worker_ReadsTheMenuThenDropsThePhoto_AndRatesTheCheckedMenu()
    {
        var drafts = Drafts();
        var id = Folder(drafts, withPhoto: true);
        var importer = new FakeRecipeImporter();
        var services = new ServiceCollection();
        _ = services.AddScoped<IRecipeImporter>(_ => importer);
        _ = services.AddSingleton(drafts);
        await using var provider = services.BuildServiceProvider();
        var jobs = new ImportJobScheduler(TimeProvider.System);
        using var worker = new ImportJobWorker(
            jobs, provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<ImportJobWorker>.Instance);

        await worker.RunJobAsync(jobs.EnqueueReadMenu(id).Id, CancellationToken.None);
        await worker.RunJobAsync(jobs.EnqueueRateMenu(id).Id, CancellationToken.None);

        Assert.Equal(["read:" + drafts.FolderOf(id), "rate:" + drafts.FolderOf(id)], importer.MenuCalls);
        Assert.False(Directory.Exists(Path.Combine(drafts.FolderOf(id), "input")));
    }

    [Theory]
    [InlineData("not_menu", "Menu.Error.NotMenu")]
    [InlineData("rating_failed", "Menu.Error.Rating")]
    [InlineData("unreadable", "Draft.Error.FileType")]
    public void MenuErrorCodes_HaveTexts(string code, string key) =>
        Assert.Equal(key, RecipeImportHelper.ParseErrorCode($"Error-Code: {code}\n")?.Key);
}
