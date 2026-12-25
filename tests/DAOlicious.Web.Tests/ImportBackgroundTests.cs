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
    public async Task RecipeList_ShowsTheRunningImport_ThenTheNewRecipeUntilLookedAt()
    {
        var importer = new BlockingImporter();
        await using var factory = new ImportTestFactory(importer);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var jobs = factory.Services.GetRequiredService<IImportJobScheduler>();

        var job = jobs.EnqueueRecipe(TestData.ValidUrl);
        _ = jobs.RunInBackground(job);
        await WaitForAsync(jobs, job.Id, ImportJobState.Running);

        // Loaded ahead, nobody sees it yet: the notice stays for the real view.
        using var ahead = new HttpRequestMessage(HttpMethod.Get, new Uri("/recipes", UriKind.Relative)) { Headers = { { "Purpose", "prefetch" } } };
        using var guess = await client.SendAsync(ahead);
        Assert.DoesNotContain("Wird im Hintergrund gelesen", await guess.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        var running = await client.GetStringAsync(new Uri("/recipes", UriKind.Relative));
        Assert.Contains("Wird gelesen", running, StringComparison.Ordinal);
        Assert.Contains("data-autorefresh=\"3000\"", running, StringComparison.Ordinal);
        Assert.Contains("Wird im Hintergrund gelesen", running, StringComparison.Ordinal);
        Assert.DoesNotContain("Wird im Hintergrund gelesen", await client.GetStringAsync(new Uri("/recipes", UriKind.Relative)), StringComparison.Ordinal);

        importer.Release(ImportOutcome.Success("ok"));
        await WaitForAsync(jobs, job.Id, ImportJobState.Succeeded);
        var done = await client.GetStringAsync(new Uri("/recipes", UriKind.Relative));
        Assert.Contains("Rezept ist da", done, StringComparison.Ordinal);
        Assert.DoesNotContain("data-autorefresh", done, StringComparison.Ordinal);

        using var looked = await client.GetAsync(new Uri($"/import/status/{job.Id}", UriKind.Relative));
        Assert.DoesNotContain("Rezept ist da", await client.GetStringAsync(new Uri("/recipes", UriKind.Relative)), StringComparison.Ordinal);
    }
}
