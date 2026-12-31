using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Operations;
using DAOlicious.Web.Planning;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>Print designs of one's own (docs/features/menu-booklet.md point 11).</summary>
public sealed class MenuOwnDesignTests : IDisposable
{
    private readonly TestDataDir _dir = new("dao-designs-");

    /// <inheritdoc/>
    public void Dispose() => _dir.Dispose();

    private static MenuDesign Design(string? name = "Lavendel", MenuPalette palette = MenuPalette.Lavender) =>
        new(MenuDesignStore.IdOf(Guid.NewGuid().ToString("N")), palette, MenuOrnament.Lavender, MenuLettering.Italic, name);

    [Fact]
    public void Store_KeepsTheLatest_AndRefusesWhatIsNotFromTheSets()
    {
        var store = new MenuDesignStore(new HouseholdFolder(_dir));
        var designs = Enumerable.Range(0, MenuDesignStore.MaxDesigns + 1).Select(i => Design("D" + i)).ToList();

        Assert.All(designs, d => Assert.True(store.Add(d)));
        Assert.False(store.Add(Design(name: "")));
        Assert.False(store.Add(Design(name: new string('x', MenuDesignStore.MaxName + 1))));
        Assert.False(store.Add(Design(palette: (MenuPalette)99)));
        Assert.False(store.Add(Design() with { Key = "own-1\"><script>" }));

        var kept = new MenuDesignStore(new HouseholdFolder(_dir)).GetAll();
        Assert.Equal(designs.AsEnumerable().Reverse().Take(MenuDesignStore.MaxDesigns), kept);
        store.Delete(kept[0].Key);
        Assert.DoesNotContain(kept[0], store.GetAll());
    }

    [Fact]
    public void TheFile_IsPartOfTheBackup() => Assert.Contains(MenuDesignStore.FileName, DataFiles.NextToProfiles);

    [Fact]
    public void Draft_CarriesTheWordsOnly_AndIsCappedPerDay()
    {
        var drafts = new DraftStore(_dir, TimeProvider.System);

        var id = drafts.CreateDesign("  " + new string('a', DraftStore.MaxDesignText + 9))!;

        Assert.Equal(["kind.txt", "text.txt"], Directory.GetFiles(drafts.FolderOf(id)).Select(Path.GetFileName).Order());
        Assert.Equal(DraftStore.MaxDesignText, File.ReadAllText(Path.Combine(drafts.FolderOf(id), "text.txt")).Length);
        for (var i = 1; i < DraftStore.MaxDesignsPerDay; i++)
        {
            Assert.NotNull(drafts.CreateDesign("Herbst"));
        }

        Assert.False(drafts.CanDesign());
        Assert.Null(drafts.CreateDesign("Herbst"));
        // The recipes drafted from leftovers have a cap of their own.
        Assert.Equal(0, drafts.GeneratedToday());
    }

    [Theory]
    [InlineData("""{"v":1,"name":"Lavendel","palette":"lavender","ornament":"lavender","lettering":"italic"}""", true)]
    [InlineData("""{"v":1,"name":"Lavendel","palette":"neon","ornament":"lavender","lettering":"italic"}""", false)]
    [InlineData("""{"v":2,"name":"Lavendel","palette":"lavender","ornament":"lavender","lettering":"italic"}""", false)]
    [InlineData("nonsense", false)]
    public void DesignOf_ReadsOnlyKnownValues(string json, bool read)
    {
        var drafts = new DraftStore(_dir, TimeProvider.System);
        var id = drafts.CreateDesign("Lavendel")!;
        File.WriteAllText(Path.Combine(drafts.FolderOf(id), "design.json"), json);

        Assert.Equal(
            read ? new MenuDesign(MenuDesignStore.IdOf(id), MenuPalette.Lavender, MenuOrnament.Lavender, MenuLettering.Italic, "Lavendel") : null,
            drafts.DesignOf(id));
    }

    /// <summary>The names the ingest may answer with are the names of the enums (menu_design.py).</summary>
    [Fact]
    public void Ingest_OffersExactlyTheSetsOfTheApp()
    {
        var python = File.ReadAllText(Path.Combine(DataFilesTests.RepoRoot(), "ingest", "daolicious_ingest", "menu_design.py"));

        // The accent is a setting of the person, not a look of one's own.
        Assert.Equal(Names<MenuPalette>().Where(n => n != "accent"), Keys("PALETTES"));
        Assert.Equal(Names<MenuOrnament>(), Keys("ORNAMENTS"));
        Assert.Equal(Names<MenuLettering>(), Keys("LETTERINGS"));

        static IEnumerable<string> Names<T>()
            where T : struct, Enum
        {
            return Enum.GetNames<T>().Select(JsonNamingPolicy.CamelCase.ConvertName).Order();
        }

        IEnumerable<string> Keys(string set)
        {
            var from = python.IndexOf(set + " = {", StringComparison.Ordinal);
            var lines = python[from..python.IndexOf("\n}", from, StringComparison.Ordinal)].Split('\n').Skip(1);
            return lines.Select(l => l.Split('"')[1]).Order();
        }
    }
}

/// <summary>From the description to the design on <c>/week/menu</c>.</summary>
public sealed partial class MealPlanEndpointsTests
{
    private HttpClient WithClaude(FakeRecipeImporter importer) => _factory.WithWebHostBuilder(b =>
    {
        // The day's sentences are counted next to the database: each test counts its own.
        _ = b.UseSetting("Daolicious:DbPath", Path.Combine(_dir, "recipes.db"));
        _ = b.ConfigureServices(s =>
        {
            _ = s.RemoveAll<DraftReading>().AddSingleton(new DraftReading(true));
            _ = s.RemoveAll<IRecipeImporter>().AddSingleton<IRecipeImporter>(importer);
        });
    }).CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private async Task<HttpResponseMessage> DescribeAsync(HttpClient client, string action, Dictionary<string, string> fields)
    {
        fields["from"] = fields["to"] = Iso(_today);
        return await client.PostFormAsync("/week/menu" + Days(0, 0), action, fields);
    }

    private static async Task<string> FinishedAsync(HttpClient client, Uri address)
    {
        for (var i = 0; ; i++)
        {
            var page = WebUtility.HtmlDecode(await client.GetStringAsync(address));
            if (i == 300 || !page.Contains("Dein Design entsteht", StringComparison.Ordinal))
            {
                return page;
            }

            await Task.Delay(10);
        }
    }

    [Fact]
    public async Task OwnDesign_IsMadeFromADescription_PrintsAndCanBeDeleted()
    {
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        using var client = WithClaude(new FakeRecipeImporter
        {
            OnExtract = folder => File.WriteAllText(
                Path.Combine(folder, "design.json"),
                """{"v":1,"name":"Lavendel","palette":"lavender","ornament":"lavender","lettering":"italic","title":"Omas 80. Geburtstag"}"""),
        });

        using var sent = await DescribeAsync(client, MenuDesignEndpoints.CreatePath, new() { [MenuDesignEndpoints.TextField] = "Omas 80., Lavendel", ["design"] = "summer", ["title"] = "Alt" });
        var page = await FinishedAsync(client, sent.Headers.Location!);

        // Its name stands in the field, and one tap leads back to what was there.
        Assert.Contains("value=\"Omas 80. Geburtstag\"", page, StringComparison.Ordinal);
        Assert.Contains("title=Alt&design=summer\"", page, StringComparison.Ordinal);

        Assert.Contains("menu-look--lavender menu-lettering--italic", Sheets(page), StringComparison.Ordinal);
        Assert.Contains("„Lavendel“ löschen", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Das hat nicht geklappt", page, StringComparison.Ordinal);

        var key = Assert.Single(new MenuDesignStore(new HouseholdFolder(_dir)).GetAll()).Key;
        using var gone = await DescribeAsync(client, MenuDesignEndpoints.DeletePath, new() { ["design"] = key });
        Assert.Empty(new MenuDesignStore(new HouseholdFolder(_dir)).GetAll());
        Assert.DoesNotContain("design=", gone.Headers.Location!.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task OwnDesign_InTheMaking_SurvivesChangedOptionsAndSaving_AndIsNoImport()
    {
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        using var answer = new ManualResetEventSlim();
        using var client = WithClaude(new FakeRecipeImporter
        {
            OnExtract = folder =>
            {
                _ = answer.Wait(TimeSpan.FromSeconds(30));
                File.WriteAllText(
                    Path.Combine(folder, "design.json"),
                    """{"v":1,"name":"Lavendel","palette":"lavender","ornament":"lavender","lettering":"italic"}""");
            },
        });

        using var sent = await DescribeAsync(client, MenuDesignEndpoints.CreatePath, new() { [MenuDesignEndpoints.TextField] = "Lavendel" });
        var waiting = await client.GetStringAsync(sent.Headers.Location);
        var job = DesigningPattern().Match(waiting).Groups[1].Value;
        Assert.True(Guid.TryParse(job, out _));
        Assert.Contains("data-autorefresh-polite", waiting, StringComparison.Ordinal);

        // What the options form and the save sheet send while the design is being made.
        var changed = new Uri($"/week/menu{Days(0, 0)}&design=&{MenuDesignEndpoints.JobParam}={job}&show=menu", UriKind.Relative);
        Assert.Contains("Dein Design entsteht", WebUtility.HtmlDecode(await client.GetStringAsync(changed)), StringComparison.Ordinal);
        using var saved = await DescribeAsync(client, SavedMenuEndpoints.SavePath, new() { ["name"] = "Fest", [MenuDesignEndpoints.JobParam] = job });
        Assert.Contains($"{MenuDesignEndpoints.JobParam}={job}", saved.Headers.Location!.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("Dein Design entsteht", WebUtility.HtmlDecode(await client.GetStringAsync(new Uri("/import", UriKind.Relative))), StringComparison.Ordinal);

        answer.Set();
        foreach (var address in new[] { changed, saved.Headers.Location! })
        {
            var page = await FinishedAsync(client, address);
            Assert.Contains("menu-look--lavender", Sheets(page), StringComparison.Ordinal);
            Assert.DoesNotMatch(DesigningPattern(), page);
        }
    }

    [Fact]
    public async Task OwnDesign_WhenAllPlacesAreTaken_NamesTheOneThatGoes()
    {
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        var store = new MenuDesignStore(new HouseholdFolder(_dir));
        using var client = WithClaude(new FakeRecipeImporter());
        for (var i = 1; i <= MenuDesignStore.MaxDesigns; i++)
        {
            Assert.DoesNotContain("ältestes Design", await PageAsync(), StringComparison.Ordinal);
            Assert.True(store.Add(new MenuDesign(
                MenuDesignStore.IdOf(Guid.NewGuid().ToString("N")), MenuPalette.Wine, MenuOrnament.Vine, MenuLettering.Upright, "Wein " + i)));
        }

        Assert.Contains("Ersetzt euer ältestes Design „Wein 1“.", await PageAsync(), StringComparison.Ordinal);

        async Task<string> PageAsync()
        {
            return WebUtility.HtmlDecode(await client.GetStringAsync(new Uri("/week/menu" + Days(0, 0), UriKind.Relative)));
        }
    }

    [GeneratedRegex("name=\"designing\" value=\"([^\"]+)\"")]
    private static partial Regex DesigningPattern();

    [Fact]
    public async Task OwnDesign_WithoutAnAnswer_SaysSo_AndTheMenuKeepsItsLook()
    {
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        using var client = WithClaude(new FakeRecipeImporter());

        using var sent = await DescribeAsync(client, MenuDesignEndpoints.CreatePath, new() { [MenuDesignEndpoints.TextField] = "Herbst", ["title"] = "Geburtstag" });
        var page = await FinishedAsync(client, sent.Headers.Location!);

        Assert.Contains("Das hat nicht geklappt", page, StringComparison.Ordinal);
        Assert.Contains("menu-look--petrol", Sheets(page), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ALookPickedByHand_StaysWhileWaiting_AndWhenTheSentenceFails()
    {
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        using var answer = new ManualResetEventSlim();
        using var client = WithClaude(new FakeRecipeImporter { OnExtract = _ => answer.Wait(TimeSpan.FromSeconds(30)) });
        var summer = Sheets(WebUtility.HtmlDecode(await client.GetStringAsync(new Uri($"/week/menu{Days(0, 0)}&design=summer", UriKind.Relative))));

        using var sent = await DescribeAsync(client, MenuDesignEndpoints.CreatePath, new() { [MenuDesignEndpoints.TextField] = "Weniger verspielt", ["design"] = "summer" });
        var waiting = WebUtility.HtmlDecode(await client.GetStringAsync(sent.Headers.Location));
        Assert.Equal(LookPattern().Match(summer).Value, LookPattern().Match(Sheets(waiting)).Value);
        Assert.Contains("name=\"design\" value=\"summer\"", waiting, StringComparison.Ordinal);
        Assert.Contains("name=\"before\" value=\"summer\"", waiting, StringComparison.Ordinal);

        var job = DesigningPattern().Match(waiting).Groups[1].Value;

        // The suggested look is a choice too: its tile sends no key.
        var plain = Sheets(WebUtility.HtmlDecode(await client.GetStringAsync(new Uri($"/week/menu{Days(0, 0)}", UriKind.Relative))));
        var suggested = WebUtility.HtmlDecode(await client.GetStringAsync(
            new Uri($"/week/menu{Days(0, 0)}&design=&{MenuDesignEndpoints.JobParam}={job}&{MenuDesignEndpoints.BeforeParam}=summer", UriKind.Relative)));
        Assert.NotEqual(LookPattern().Match(summer).Value, LookPattern().Match(plain).Value);
        Assert.Equal(LookPattern().Match(plain).Value, LookPattern().Match(Sheets(suggested)).Value);

        // The save sheet leads back to the same wait, with the look to go back to.
        using var saved = await DescribeAsync(client, SavedMenuEndpoints.SavePath, new() { ["name"] = "Fest", ["design"] = "summer", [MenuDesignEndpoints.JobParam] = job, [MenuDesignEndpoints.BeforeParam] = "summer" });
        Assert.Contains("&before=summer", saved.Headers.Location!.ToString(), StringComparison.Ordinal);

        answer.Set();
        foreach (var address in new[] { sent.Headers.Location!, saved.Headers.Location! })
        {
            var page = await FinishedAsync(client, address);
            Assert.Contains("Das hat nicht geklappt", page, StringComparison.Ordinal);
            Assert.Contains("menu-look--", Sheets(page), StringComparison.Ordinal);
            Assert.DoesNotContain(">R\u00fcckg\u00e4ngig</a>", page, StringComparison.Ordinal);
            Assert.Equal(LookPattern().Match(summer).Value, LookPattern().Match(Sheets(page)).Value);
        }
    }

    [Fact]
    public async Task AChange_StartsFromTheNameAndLookShown_AlsoWhenTheyFollowTheOccasion()
    {
        var now = "";
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        using var client = WithClaude(new FakeRecipeImporter { OnExtract = folder => now = File.ReadAllText(Path.Combine(folder, "now.json")) });

        using var sent = await DescribeAsync(client, MenuDesignEndpoints.CreatePath, new()
        {
            [MenuDesignEndpoints.TextField] = "Festlicher",
            [MenuDesignEndpoints.ShownTitleField] = "Weihnachten",
            [MenuDesignEndpoints.ShownDesignField] = "christmas",
        });
        _ = await FinishedAsync(client, sent.Headers.Location!);

        using var read = JsonDocument.Parse(now);
        Assert.Equal("Weihnachten", read.RootElement.GetProperty("title").GetString());
        Assert.Equal("fir", read.RootElement.GetProperty("ornament").GetString());
        var page = WebUtility.HtmlDecode(await client.GetStringAsync(new Uri($"/week/menu{Days(0, 0)}&title=Weihnachten", UriKind.Relative)));
        Assert.Contains("name=\"shown-title\" value=\"Weihnachten\"", page, StringComparison.Ordinal);
        Assert.Contains("name=\"shown-design\" value=\"christmas\"", page, StringComparison.Ordinal);
    }

    [GeneratedRegex("menu-look--[a-z]+")]
    private static partial Regex LookPattern();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OwnDesign_AfterTodaysLastSentence_OnlyTheFieldIsGone(bool answered)
    {
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        using var client = WithClaude(new FakeRecipeImporter
        {
            OnExtract = !answered ? null : folder => File.WriteAllText(
                Path.Combine(folder, "design.json"),
                """{"v":1,"name":"Lavendel","palette":"lavender","ornament":"lavender","lettering":"italic"}"""),
        });
        var used = new DraftStore(Path.Combine(_dir, "import-drafts"), TimeProvider.System);
        for (var i = 1; i < DraftStore.MaxDesignsPerDay; i++)
        {
            Assert.NotNull(used.CreateDesign("Herbst"));
        }

        using var sent = await DescribeAsync(client, MenuDesignEndpoints.CreatePath, new() { [MenuDesignEndpoints.TextField] = "Lavendel" });
        var page = await FinishedAsync(client, sent.Headers.Location!);

        Assert.DoesNotContain("menu-own__form", page, StringComparison.Ordinal);
        Assert.Equal(answered, page.Contains(">Rückgängig</a>", StringComparison.Ordinal));
        Assert.Equal(!answered, page.Contains("Das hat nicht geklappt. Morgen geht es weiter.", StringComparison.Ordinal));
    }

    [Fact]
    public async Task OwnDesign_WithoutClaude_IsNotOffered()
    {
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);

        Assert.DoesNotContain("menu-own", await MenuPage(Days(0, 0)), StringComparison.Ordinal);
    }
}
