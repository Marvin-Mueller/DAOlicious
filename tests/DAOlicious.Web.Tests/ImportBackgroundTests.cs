using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Localization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Imports in the background: the recipe list shows a running import and its end until it is
/// looked at, and the push names what came out.
/// </summary>
public sealed class ImportBackgroundTests
{
    private static async Task WaitForAsync(IImportJobScheduler jobs, Guid id, ImportJobState state)
    {
        for (var i = 0; i < 300 && jobs.Find(id)?.State != state; i++)
        {
            await Task.Delay(10);
        }

        Assert.Equal(state, jobs.Find(id)?.State);
    }

    [Fact]
    public void RunInBackground_MarksTheJob_SeenOnlyOnceFinished()
    {
        var jobs = new ImportJobScheduler(TimeProvider.System, device: () => new PushTarget("sub-1", "https://example.org"));
        var job = jobs.EnqueueRecipe(TestData.ValidUrl);

        _ = jobs.RunInBackground(job);
        jobs.MarkSeen(job.Id);

        var marked = jobs.Find(job.Id)!;
        Assert.True(marked.IsBackgroundImport);
        Assert.Equal("sub-1", marked.PushTo);
        Assert.Equal("https://example.org", marked.PushOrigin);
        Assert.False(marked.Seen); // still running: nothing to have seen yet
        jobs.Complete(job.Id, ImportOutcome.Success("ok"));
        jobs.MarkSeen(job.Id);
        Assert.True(jobs.Find(job.Id)!.Seen);
    }

    [Fact]
    public void TheSameImportFromAnotherDevice_KeepsTheFirstDevicesPush()
    {
        var device = new PushTarget("sub-a", "https://example.org");
        var jobs = new ImportJobScheduler(TimeProvider.System, device: () => device);

        _ = jobs.RunInBackground(jobs.EnqueueRecipe(TestData.ValidUrl));
        device = new PushTarget("sub-b", "https://example.org");
        var again = jobs.EnqueueRecipe(TestData.ValidUrl);
        _ = jobs.RunInBackground(again);

        Assert.Equal("sub-a", jobs.Find(again.Id)!.PushTo);
    }

    [Fact]
    public void Push_SaysWhatCameOut()
    {
        var texts = Texts.For(UiLanguage.German);
        var draft = new ImportJob(Guid.NewGuid(), ImportJobKind.ExtractDraft, null, ImportJobState.Succeeded, DateTimeOffset.UnixEpoch, InBackground: true);
        var recipe = draft with { Kind = ImportJobKind.Recipe };

        var read = ImportDonePush.Message(draft, ImportOutcome.Success("ok"), "Ei-Nudeln", texts);
        Assert.Equal("Rezept gelesen", read.Title);
        Assert.Equal("Prüf „Ei-Nudeln“ kurz und speichere es.", read.Body);
        Assert.Equal($"/import/status/{draft.Id}", read.Url);
        Assert.Equal("Rezept importiert", ImportDonePush.Message(recipe, ImportOutcome.Success("ok"), null, texts).Title);
        var failed = ImportDonePush.Message(recipe, ImportOutcome.Failed(new TextRef("Draft.Error.Off")), null, texts);
        Assert.Equal("Import hat nicht geklappt", failed.Title);
        Assert.Equal(texts["Draft.Error.Off"], failed.Body);
    }

    [Fact]
    public async Task EveryPage_ShowsTheRunningImport_AndSaysOnceThatItHasEnded()
    {
        var importer = new BlockingImporter();
        await using var factory = new ImportTestFactory(importer);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var jobs = factory.Services.GetRequiredService<IImportJobScheduler>();
        async Task<string> PageAsync(string path, bool ahead = false)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
            if (ahead)
            {
                request.Headers.Add("Purpose", "prefetch");
            }

            using var answer = await client.SendAsync(request);
            return System.Net.WebUtility.HtmlDecode(await answer.Content.ReadAsStringAsync());
        }

        var job = jobs.EnqueueRecipe(TestData.ValidUrl);
        _ = jobs.RunInBackground(job);
        await WaitForAsync(jobs, job.Id, ImportJobState.Running);
        jobs.Sketch(job.Id, new ImportSketch("Zitronenreis"));

        foreach (var path in (string[])["/", "/shopping", ImportActivity.Path])
        {
            var running = await PageAsync(path);
            Assert.Contains("data-import=\"adding\"", running, StringComparison.Ordinal);
            Assert.Contains($"href=\"{ImportActivity.StatusHref(job.Id)}\"", running, StringComparison.Ordinal);
            Assert.DoesNotContain("data-import-ended", running, StringComparison.Ordinal);
        }

        // On its own page the button is there for the next recipe.
        Assert.DoesNotContain("data-import=", await PageAsync(ImportActivity.StatusHref(job.Id)), StringComparison.Ordinal);
        Assert.Contains("\"done\":false", await PageAsync($"{ImportActivity.Path}/{job.Id}"), StringComparison.Ordinal);

        importer.Release(ImportOutcome.Success("ok"));
        await WaitForAsync(jobs, job.Id, ImportJobState.Succeeded);

        // A page that missed what was read can still show it.
        Assert.Contains("Zitronenreis", await PageAsync($"{ImportActivity.Path}/{job.Id}/forming"), StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"forming\"", await PageAsync($"{ImportActivity.Path}/{Guid.NewGuid()}/forming"), StringComparison.Ordinal);

        // A device that never showed it running is not told, and takes nothing from the one that did.
        using var other = factory.CreateClient();
        Assert.DoesNotContain("data-import-ended", await other.GetStringAsync(new Uri("/", UriKind.Relative)), StringComparison.Ordinal);

        // Loaded ahead, nobody sees it yet: the message stays for the real view.
        Assert.DoesNotContain("data-import-ended", await PageAsync("/", ahead: true), StringComparison.Ordinal);
        var done = await PageAsync(ImportActivity.Path);
        Assert.Contains("data-import-ended", done, StringComparison.Ordinal);
        Assert.Contains("Zitronenreis", done, StringComparison.Ordinal);
        Assert.DoesNotContain("data-import=", done, StringComparison.Ordinal);
        Assert.DoesNotContain("data-import-ended", await PageAsync("/"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task FailedImport_StaysOnTheButtonUntilLookedAt()
    {
        var importer = new BlockingImporter();
        await using var factory = new ImportTestFactory(importer);
        using var client = factory.CreateClient();
        var jobs = factory.Services.GetRequiredService<IImportJobScheduler>();
        var job = jobs.EnqueueRecipe(TestData.ValidUrl);
        _ = jobs.RunInBackground(job);
        await WaitForAsync(jobs, job.Id, ImportJobState.Running);
        _ = await client.GetStringAsync(new Uri("/", UriKind.Relative));
        importer.Release(ImportOutcome.Failed("nein"));
        await WaitForAsync(jobs, job.Id, ImportJobState.Failed);

        Assert.Contains("data-import-ended", await client.GetStringAsync(new Uri("/", UriKind.Relative)), StringComparison.Ordinal);
        Assert.Contains("data-import=\"failed\"", await client.GetStringAsync(new Uri("/", UriKind.Relative)), StringComparison.Ordinal);
        _ = await client.GetStringAsync(new Uri(ImportActivity.StatusHref(job.Id), UriKind.Relative));
        Assert.DoesNotContain("data-import=", await client.GetStringAsync(new Uri("/", UriKind.Relative)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task EachWaitingDevice_IsToldOnce_AlsoAfterAnotherOneLooked()
    {
        var importer = new BlockingImporter();
        await using var factory = new ImportTestFactory(importer);
        using var first = factory.CreateClient();
        using var second = factory.CreateClient();
        var home = new Uri("/", UriKind.Relative);
        var jobs = factory.Services.GetRequiredService<IImportJobScheduler>();
        var job = jobs.EnqueueRecipe(TestData.ValidUrl);
        _ = jobs.RunInBackground(job);
        await WaitForAsync(jobs, job.Id, ImportJobState.Running);
        _ = await first.GetStringAsync(home);
        _ = await second.GetStringAsync(home);
        importer.Release(ImportOutcome.Failed("nein"));
        await WaitForAsync(jobs, job.Id, ImportJobState.Failed);

        // The first one opens the page of the import: it knows, the other does not yet.
        _ = await first.GetStringAsync(new Uri(ImportActivity.StatusHref(job.Id), UriKind.Relative));
        Assert.True(jobs.Find(job.Id)!.Seen);
        Assert.DoesNotContain("data-import-ended", await first.GetStringAsync(home), StringComparison.Ordinal);

        using var told = await second.GetAsync(home);
        Assert.Contains("data-import-ended", await told.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.True(told.Headers.Contains(Accounts.OneTimeSecret.OnceHeader)); // not stored, or it would come back
        using var later = await second.GetAsync(home);
        Assert.DoesNotContain("data-import-ended", await later.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.False(later.Headers.Contains(Accounts.OneTimeSecret.OnceHeader));
    }

    [Fact]
    public void WhatNobodyStarted_LeavesTheButtonAlone()
    {
        var jobs = new ImportJobScheduler(TimeProvider.System);
        var drafts = new DraftStore(Path.Combine(Path.GetTempPath(), $"no-drafts-{Guid.NewGuid():N}"), TimeProvider.System);
        var restored = jobs.EnqueueRecipe(TestData.ValidUrl); // as restoring a backup does
        Assert.Equal(ImportActivityState.None, ImportActivity.Of(jobs, drafts, HouseholdRegistry.HomeId).State);

        _ = jobs.RunInBackground(restored);
        Assert.Equal(ImportActivityState.Adding, ImportActivity.Of(jobs, drafts, HouseholdRegistry.HomeId).State);
    }

    [Theory]
    [InlineData("Found: {\"title\":\"Suppe\",\"ingredients\":[\"1 Karotte\"]}", "Suppe")]
    [InlineData("Found: {kaputt", null)]
    [InlineData("Progress: 1/1 https://example.com", null)]
    public void Sketch_IsReadFromTheImportsOutput(string line, string? title) =>
        Assert.Equal(title, ImportSketch.ParseLine(line)?.Title);

    [Fact]
    public void Sketch_KeepsThePictureOfTheLookAtTheLink()
    {
        var both = new ImportSketch("Suppe", "data:image/jpeg;base64,AA").With(new ImportSketch("Rüeblisuppe", null, ["1 Rüebli"]));
        Assert.Equal("Rüeblisuppe", both.Title);
        Assert.Equal("data:image/jpeg;base64,AA", both.Image);
        Assert.Equal(["1 Rüebli"], both.Ingredients);
    }
}
