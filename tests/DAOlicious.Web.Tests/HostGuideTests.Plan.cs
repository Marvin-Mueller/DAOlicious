using System.Net;
using System.Text.RegularExpressions;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.EatingOut;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>Photos, links and whole recipes on the host's page, and giving one to the household.</summary>
public sealed partial class HostGuideTests
{
    private const string ReadFromPhoto =
        """{"title": "Rahmreis", "ingredients": ["2 dl Rahm"], "instructions": ["Kochen."], "source_kind": "photo", "source_url": ""}""";

    private const string ReadFromPage =
        """{"title": "Rahmreis", "ingredients": ["2 dl Rahm"], "instructions": ["Kochen."], "source_kind": "web", "source_url": "https://example.org/rahmreis"}""";

    private static readonly WebApplicationFactoryClientOptions NoRedirect = new() { AllowAutoRedirect = false };

    [Theory]
    [InlineData("  ", HostPlanKind.Empty)]
    [InlineData("Lasagne", HostPlanKind.Name)]
    [InlineData("200 g Reis\n2 dl Rahm", HostPlanKind.List)]
    [InlineData("https://example.org/rahmreis", HostPlanKind.Link)]
    [InlineData("Schau mal:\nhttps://example.org/rahmreis", HostPlanKind.Link)]
    [InlineData("Rahmreis\n200 g Reis\n2 dl Rahm\nhttps://example.org/rahmreis", HostPlanKind.List)]
    [InlineData("200 g Reis\n2 dl Rahm\n\nZubereitung:\nAlles kochen.", HostPlanKind.Whole)]
    [InlineData("200 g rice\n2 dl cream\nInstructions\nCook.", HostPlanKind.Whole)]
    [InlineData("200 g Reis\nDen Reis im Rahm bei kleiner Hitze unter gelegentlichem Rühren weich kochen. Danach salzen und sofort servieren.", HostPlanKind.Whole)]
    [InlineData("Reis, Rahm, Butter, Salz, Pfeffer, Zwiebeln, Knoblauch, Petersilie, Schnittlauch, Olivenöl, Zitrone, Parmesan", HostPlanKind.List)]
    [InlineData("200 g Reis\n2 dl Rahm\nZubereitung: Den Reis im Rahm weich kochen, dann salzen.", HostPlanKind.Whole)]
    [InlineData("200 g Reis\n2 dl Rahm\nSchritt 1: Kochen", HostPlanKind.Whole)]
    [InlineData("200 g Reis\n2 dl Rahm\n1. Reis kochen.\n2. Salzen.", HostPlanKind.Whole)]
    [InlineData("200 g Reis\n2 dl Rahm\n1. Reis kochen\n2. Rahm zugeben", HostPlanKind.Whole)]
    [InlineData("200 g Reis\n2 dl Rahm\nReis kochen. Salzen.", HostPlanKind.Whole)]
    [InlineData("200 g rice\n2 dl cream\nCook the rice.\nAdd the cream.", HostPlanKind.Whole)]
    [InlineData("1. 200 g Reis\n2. 2 dl Rahm\n3. Salz", HostPlanKind.List)]
    [InlineData("200 g Reis, 10 min. gekocht\n1 EL geh. Petersilie\nButter, geschmolzen\nSalz und Pfeffer.", HostPlanKind.List)]
    [InlineData("Dieses Rezept wollte ich am Samstag für euch kochen, wenn ihr zu uns kommt, sagt mir doch bitte kurz, ob das für alle geht\nhttps://example.org/rahmreis", HostPlanKind.Link)]
    [InlineData("Hallo zusammen\nDieses Rezept wollte ich am Samstag für euch kochen\nLiebe Grüsse\nhttps://example.org/rahmreis", HostPlanKind.Link)]
    [InlineData("Reis\nRahm\nSalz\nhttps://example.org/rahmreis", HostPlanKind.List)]
    [InlineData("Reis, Rahm, Butter, Salz, Pfeffer https://example.org/rahmreis", HostPlanKind.List)]
    public void Plan_TellsApartWhatAHostHandsOver(string text, object kind) =>
        Assert.Equal((HostPlanKind)kind, HostPlan.Of(text, new FormFileCollection()).Kind);

    [Fact]
    public async Task Plan_APhotoIsReadAndGone_AndBecomesADraftOnlyWhenTheHostSharesIt()
    {
        var importer = new FakeRecipeImporter
        {
            RatedList = CreamList,
            OnRateHostList = folder => File.WriteAllText(Path.Combine(folder, "recipe.json"), ReadFromPhoto),
        };
        await using var factory = new HostFactory(_dir, _recipes, importer: importer, reading: true);
        using var client = factory.CreateClient(NoRedirect);
        var (home, url) = Open(factory);

        var answer = await PostPhotoAsync(client, url);
        var html = await AnswerAsync(client, answer);

        Assert.Contains("verdict-panel", html, StringComparison.Ordinal);
        Assert.Contains("Rezept mit ihnen teilen", html, StringComparison.Ordinal);
        Assert.Equal(1, Assert.Single(home.HostGuides.Open(DateOnly.MinValue)).Readings);
        Assert.False(Directory.Exists(Path.Combine(Assert.Single(Directory.GetDirectories(home.Drafts.Root)), "input")));
        Assert.Empty(home.Drafts.Open());

        var list = new KeyValuePair<string, string>("list", JobOf(answer));
        for (var i = 0; i < 2; i++)
        {
            using var shared = await client.PostFormAsync(url, $"{url}/share", [list]);
            Assert.Equal(answer, shared.Headers.Location!.OriginalString);
        }

        Assert.Equal("Rahmreis", Assert.Single(home.Drafts.Open()).Title);
        var after = await AnswerAsync(client, answer);
        Assert.Contains("Geteilt", after, StringComparison.Ordinal);
        Assert.DoesNotContain("Rezept mit ihnen teilen", after, StringComparison.Ordinal);

        // Nothing is read a second time: the household only has to check it.
        var jobs = factory.Services.GetRequiredService<IImportJobScheduler>();
        var job = await FinishedAsync(jobs, ImportJobKind.ExtractDraft);
        Assert.Equal(ImportJobState.Succeeded, job.State);
        Assert.Empty(importer.DraftCalls);
        Assert.Equal(ImportActivityState.Check, ImportActivity.Of(jobs, home.Drafts, home.Id).State);
    }

    [Fact]
    public async Task Plan_ASharedPageIsImportedLikeAnyLink()
    {
        var importer = new FakeRecipeImporter
        {
            RatedList = CreamList,
            OnRateHostList = folder => File.WriteAllText(Path.Combine(folder, "recipe.json"), ReadFromPage),
        };
        await using var factory = new HostFactory(_dir, _recipes, importer: importer);
        using var client = factory.CreateClient(NoRedirect);
        var (home, url) = Open(factory);

        var answer = await PostAsync(client, url, "https://example.org/rahmreis");
        _ = await AnswerAsync(client, answer);
        Assert.Equal(0, importer.ImportCallCount);
        using var shared = await client.PostFormAsync(url, $"{url}/share", [new("list", JobOf(answer))]);

        var job = await FinishedAsync(factory.Services.GetRequiredService<IImportJobScheduler>(), ImportJobKind.Recipe);
        Assert.Equal("https://example.org/rahmreis", job.Url);
        Assert.Equal(1, importer.ImportCallCount);
        Assert.Empty(home.Drafts.Open());
    }

    [Fact]
    public async Task Plan_AListIsNoRecipeToShare()
    {
        await using var factory = new HostFactory(_dir, _recipes, importer: new FakeRecipeImporter { RatedList = CreamList });
        using var client = factory.CreateClient(NoRedirect);
        var (home, url) = Open(factory);

        var answer = await PostAsync(client, url, "2 dl Rahm\n100 g Reis");

        Assert.DoesNotContain("Rezept mit ihnen teilen", await AnswerAsync(client, answer), StringComparison.Ordinal);
        using var shared = await client.PostFormAsync(url, $"{url}/share", [new("list", JobOf(answer))]);
        Assert.Empty(home.Drafts.Open());
    }

    [Fact]
    public async Task Plan_ReadingHasItsOwnLimit_AndListsStillWork()
    {
        await using var factory = new HostFactory(_dir, _recipes, importer: new FakeRecipeImporter { RatedList = CreamList }, reading: true);
        using var client = factory.CreateClient(NoRedirect);
        var (home, url) = Open(factory);
        var link = Assert.Single(home.HostGuides.Open(DateOnly.MinValue));
        for (var i = 0; i < HostGuideStore.MaxReadings; i++)
        {
            Assert.True(home.HostGuides.TakeReading(link.Id));
        }

        Assert.Contains("problem=reads", await PostPhotoAsync(client, url), StringComparison.Ordinal);
        Assert.Contains("problem=reads", await PostAsync(client, url, "https://example.org/rahmreis"), StringComparison.Ordinal);
        Assert.Contains("list=", await PostAsync(client, url, "2 dl Rahm\n100 g Reis"), StringComparison.Ordinal);
    }

    [Fact]
    public void Plan_ReadingsAreCountedOverAllLinksOfADay()
    {
        var drafts = new DraftStore(Path.Combine(_dir, "drafts"), TimeProvider.System);

        Assert.All(Enumerable.Range(0, DraftStore.MaxHostReadingsPerDay), _ => Assert.True(drafts.CountHostReading()));
        Assert.False(drafts.CountHostReading());
        Assert.True(drafts.CountRescan());
    }

    [Theory]
    [InlineData("http://localhost/rezept", "problem=link")]
    [InlineData("https://www.tiktok.com/@koch/video/1", "problem=read")]
    [InlineData("200 g Reis\n\nZubereitung:\nAlles kochen.", "problem=steps")]
    public async Task Plan_RefusesWhatItCannotRead_WithoutCounting(string text, string problem)
    {
        await using var factory = new HostFactory(_dir, _recipes, importer: new FakeRecipeImporter { RatedList = CreamList });
        using var client = factory.CreateClient(NoRedirect);
        var (home, url) = Open(factory);

        Assert.Contains(problem, await PostAsync(client, url, text), StringComparison.Ordinal);
        Assert.Contains("problem=read", await PostPhotoAsync(client, url), StringComparison.Ordinal);
        Assert.Equal(0, Assert.Single(home.HostGuides.Open(DateOnly.MinValue)).Readings);
    }

    [Fact]
    public async Task Plan_ARefusedTextStaysInTheField_ButNotInTheAddress()
    {
        await using var factory = new HostFactory(_dir, _recipes, importer: new FakeRecipeImporter { RatedList = CreamList });
        using var client = factory.CreateClient(NoRedirect);
        var (home, url) = Open(factory);

        var address = await PostAsync(client, url, "200 g Reis\n\nZubereitung:\nAlles kochen.");

        Assert.DoesNotContain("Reis", address, StringComparison.Ordinal);
        Assert.Contains("200 g Reis", await client.GetStringAsync(new Uri(address, UriKind.Relative)), StringComparison.Ordinal);
        Assert.Equal(1, Assert.Single(home.HostGuides.Open(DateOnly.MinValue)).Checks);
        Assert.Empty(home.Drafts.Open());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Plan_AReadyDraftIsStillConvertedWhenTheHouseholdAsks(bool asksForUnits)
    {
        var drafts = new DraftStore(Path.Combine(_dir, "drafts"), TimeProvider.System);
        var id = await drafts.CreateHostPlanAsync([], text: null, "https://www.instagram.com/p/x", isWhole: false, CancellationToken.None);
        await File.WriteAllTextAsync(Path.Combine(drafts.FolderOf(id), "recipe.json"), ReadFromPhoto);
        Assert.True(drafts.ShareHostRecipe(id, out var draft));
        if (asksForUnits)
        {
            Assert.True(drafts.RequestUnits(draft!, "us"));
        }

        Assert.Equal(!asksForUnits, drafts.TakeReady(draft!));
        Assert.False(drafts.TakeReady(draft!));
    }

    [Fact]
    public async Task Plan_AnUploadBrokenOffOnTheWayIsSweptLikeAnyList()
    {
        var drafts = new DraftStore(Path.Combine(_dir, "drafts"), TimeProvider.System);
        await using var photo = new MemoryStream([1]);
        await using var breaking = new BreakingStream();

        _ = await Assert.ThrowsAsync<IOException>(() => drafts.CreateHostPlanAsync(
            [new DraftFile("a.jpg", "image/jpeg", photo), new DraftFile("b.jpg", "image/jpeg", breaking)], text: null, url: null, isWhole: false, CancellationToken.None));
        var folder = Assert.Single(Directory.GetDirectories(drafts.Root));
        Directory.SetLastWriteTimeUtc(folder, DateTime.UtcNow - DraftStore.HostListLifetime - TimeSpan.FromMinutes(5));
        drafts.SweepHostLists();

        Assert.Empty(Directory.GetDirectories(drafts.Root));
    }

    [Fact]
    public async Task Plan_ScanPageHasTheAppsWaysIn_ButAddsNothing()
    {
        await using var factory = new HostFactory(_dir, _recipes, reading: true);
        using var client = factory.CreateClient();
        var (_, url) = Open(factory);

        var plain = await client.GetStringAsync(new Uri(url, UriKind.Relative));
        var scan = await client.GetStringAsync(new Uri($"{url}?scan=1", UriKind.Relative));

        Assert.DoesNotContain("data-scan-any", plain, StringComparison.Ordinal);
        Assert.Contains("data-scan-shutter", scan, StringComparison.Ordinal);
        Assert.Contains("data-scan-paste", scan, StringComparison.Ordinal);
        Assert.Contains($"action=\"{url}/check\" enctype", scan, StringComparison.Ordinal);
        Assert.DoesNotContain("data-scan-preview", scan, StringComparison.Ordinal);
        Assert.DoesNotContain("\"/import", scan, StringComparison.Ordinal);
        Assert.DoesNotContain("Robin", scan, StringComparison.Ordinal);
    }

    [Fact]
    public void Check_NeverCallsAHardToReadLineFine()
    {
        var list = List([Line("100 g Re.s", "reis")], []);

        var answer = HostCheck.ForList(list with { Uncertain = ["100 g Re.s"] }, Table(Robin));

        Assert.Equal(Verdict.Green, HostCheck.ForList(list, Table(Robin)).Verdict);
        Assert.Equal(Verdict.Yellow, answer.Verdict);
        Assert.Equal(["100 g Re.s"], answer.Open);
    }

    [Fact]
    public void Check_SaysOnceThatALineWasHardToRead()
    {
        FlaggedIngredientDto[] flags =
        [
            Flag("Sahne", "sahne", "Supporting", new SubstitutionDto("Laktosefreie Sahne", "Any", "Equivalent", "")),
            Flag("Tom.ten", "tom.ten", "Supporting") with { Lactose = "None", Gap = "unknown" },
        ];
        var list = List([Line("2 dl Sahne", "sahne"), Line("1 Dose Tom.ten", "tom.ten"), Line("100 g Re.s", "reis")], flags);

        var answer = HostCheck.ForList(list with { Uncertain = ["2 dl Sahne", "1 Dose Tom.ten", "100 g Re.s"] }, Table(Robin));

        var change = Assert.Single(answer.Changes);
        Assert.NotNull(change.To);
        Assert.True(change.IsUnsure);
        Assert.Equal(["Tom.ten", "100 g Re.s"], answer.Open);
    }

    [Theory]
    [InlineData("Milch", "Milch", true, "Milch")]
    [InlineData("Milch", "2 dl Milch", true, "Milch")]
    [InlineData("Buttermilch (?)", "Milch", false, null)]
    public void Check_AHardToReadLine_IsOnlyItsOwnIngredient(string unsure, string other, bool isListed, string? open)
    {
        var flag = Flag("Buttermilch", "buttermilch", "Supporting", new SubstitutionDto("Laktosefreie Buttermilch", "Any", "Equivalent", ""));
        var list = List([Line("Buttermilch", "buttermilch"), Line(other, "milch")], [flag]);

        var answer = HostCheck.ForList(list with { Uncertain = [unsure] }, Table(Robin));

        Assert.Equal(!isListed, Assert.Single(answer.Changes).IsUnsure);
        Assert.Equal(open is null ? [] : [open], answer.Open);
    }

    [Fact]
    public void Check_AHardToReadLineOfTwoIngredients_IsListedUnlessBothAreShown()
    {
        var flag = Flag("Sahne", "sahne", "Supporting", new SubstitutionDto("Laktosefreie Sahne", "Any", "Equivalent", ""));
        var list = List([Line("2 dl Sahne", "sahne"), Line("Sahne aus Hafer", "hafersahne")], [flag]);

        var answer = HostCheck.ForList(list with { Uncertain = ["Sahne"] }, Table(Robin));

        Assert.True(Assert.Single(answer.Changes).IsUnsure);
        Assert.Equal(["Sahne"], answer.Open);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Check_ComparesTheNameOfARecipe_AlsoWithASubHeading(bool hasSubHeading)
    {
        var robin = Robin with { Dislikes = ["Pilz"] };
        Add("Pilzpfanne", [Line("Pilz", "pilz")]);
        var plain = List([Line("200 g Reis", "reis")], []);
        var list = plain with
        {
            Lines = plain.Lines with { Title = "Pilzrisotto" },
            Headings = hasSubHeading ? [List([Line("F\u00fcr den Reis", "reis")], []).Lines] : [],
        };

        var answer = HostCheck.ForList(list, Table(robin));

        Assert.Equal(Verdict.Yellow, answer.Verdict);
        Assert.Equal(["Pilzrisotto"], answer.Open);
    }

    [Fact]
    public async Task Plan_ARefusedReadingUsesUpNeitherLimit()
    {
        await using var factory = new HostFactory(_dir, _recipes, importer: new FakeRecipeImporter { RatedList = CreamList }, reading: true);
        using var client = factory.CreateClient(NoRedirect);
        var (home, url) = Open(factory);
        while (home.Drafts.CountHostReading())
        {
        }

        Assert.Contains("problem=reads", await PostPhotoAsync(client, url), StringComparison.Ordinal);
        Assert.Equal(0, Assert.Single(home.HostGuides.Open(DateOnly.MinValue)).Readings);
        var page = await client.GetStringAsync(new Uri($"{url}?problem=reads", UriKind.Relative));
        Assert.Contains("keine weiteren Fotos", page, StringComparison.Ordinal);
    }

    /// <summary>An upload whose connection breaks.</summary>
    private sealed class BreakingStream : MemoryStream
    {
        public override Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken) => throw new IOException("gone");
    }

    private static string JobOf(string address) => JobParam().Match(address).Groups[1].Value;

    private static async Task<string> PostPhotoAsync(HttpClient client, string url)
    {
        using var form = new MultipartFormDataContent();
        using var token = new StringContent(await client.TokenAsync(url));
        using var photo = new ByteArrayContent([1, 2, 3]);
        photo.Headers.ContentType = new("image/jpeg");
        form.Add(token, "__RequestVerificationToken");
        form.Add(photo, "files", "rezept.jpg");
        using var response = await client.PostAsync(new Uri($"{url}/check", UriKind.Relative), form);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response.Headers.Location!.OriginalString;
    }

    private static async Task<ImportJob> FinishedAsync(IImportJobScheduler jobs, ImportJobKind kind)
    {
        for (var i = 0; i < 100; i++)
        {
            if (jobs.Recent(10).FirstOrDefault(j => j.Kind == kind) is { IsFinished: true } job)
            {
                return job;
            }

            await Task.Delay(50);
        }

        throw new TimeoutException($"No finished {kind}.");
    }

    [GeneratedRegex("list=([0-9a-f]+)")]
    private static partial Regex JobParam();
}
