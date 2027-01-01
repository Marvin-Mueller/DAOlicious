using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Recipes;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>Recipes somebody told (docs/features/family-voices.md): what the draft keeps and hands to the saved recipe.</summary>
public sealed class ToldRecipeTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 12, 25);

    private readonly TestDataDir _dir = new("dao-told-");
    private readonly DraftStore _drafts;
    private readonly RecipeExtrasStore _extras;
    private readonly RecipeVoiceStore _voices;

    public ToldRecipeTests()
    {
        _drafts = new DraftStore(Path.Combine(_dir, "import-drafts"), TimeProvider.System);
        _extras = new RecipeExtrasStore(Path.Combine(_dir, "recipe-extras.json"));
        _voices = new RecipeVoiceStore(new HouseholdFolder(_dir), static _ => long.MaxValue);
    }

    /// <inheritdoc/>
    public void Dispose() => _dir.Dispose();

    private IReadOnlyList<VoiceRecording> Voices => _extras.Get("eigen-1").Voices ?? [];

    private void HandOver(string draft) => _drafts.HandOverVoice(draft, "eigen-1", _extras, _voices);

    private static MemoryStream Audio() => new(FamilyVoiceTests.Mp4);

    [Fact]
    public void ToldDraft_KnowsTheRecordingOnTheDevice_AnyOtherNone()
    {
        var told = _drafts.CreateBlank();
        _drafts.MarkTold(told, 1_798_000_000_000);

        Assert.Equal(1_798_000_000_000, _drafts.ToldRecording(told));
        Assert.Null(_drafts.ToldRecording(_drafts.CreateBlank()));
        Assert.Null(_drafts.ToldRecording("../x"));
    }

    [Fact]
    public void KeptRecording_GoesToTheRecipe_OnceOnly()
    {
        var draft = _drafts.CreateBlank();
        _drafts.KeepVoice(draft, new ToldBy("Oma", Day), Audio());

        HandOver(draft);
        HandOver(draft);

        var voice = Assert.Single(Voices);
        Assert.Equal(("Oma", Day), (voice.By, voice.On));
        Assert.Equal(FamilyVoiceTests.Mp4, File.ReadAllBytes(Assert.NotNull(_voices.Find(voice.File)).Path));
        Assert.Empty(Directory.GetFiles(_drafts.FolderOf(draft), "voice.*"));
    }

    [Fact]
    public void SavedAgain_WhileTheDeviceStillHasItsCopy_TheRecipeKeepsOneRecording()
    {
        var draft = _drafts.CreateBlank();
        _drafts.MarkTold(draft, 7);
        _drafts.KeepVoice(draft, new ToldBy("Oma", Day), Audio());
        HandOver(draft);
        var file = Assert.Single(Voices).File;

        _drafts.KeepVoice(draft, new ToldBy(null, Day), Audio());
        HandOver(draft);
        Assert.Equal(("Oma", file), (Assert.Single(Voices).By, Voices[0].File));

        // From another device, without a copy, and with the name put right.
        _drafts.KeepVoice(draft, new ToldBy("Oma Rosa", Day), null);
        HandOver(draft);
        Assert.Equal(("Oma Rosa", file), (Assert.Single(Voices).By, Voices[0].File));
        Assert.Equal("?told=7", TellEndpoints.AfterSave(_drafts, draft));
        _ = Assert.Single(Directory.GetFiles(_voices.Folder));

        _drafts.KeepVoice(draft, new ToldBy("Oma Rosa", Day, Keep: false), null);
        HandOver(draft);
        Assert.Null(Assert.Single(Voices).File);
        Assert.Empty(Directory.GetFiles(_voices.Folder));
    }

    [Fact]
    public async Task ADeviceThatNeverSawTheSavedRecipe_AsksWhatBecameOfItsRecording()
    {
        using var host = new RecipeListEndpointTests();
        var drafts = host.Services.GetRequiredService<DraftStore>();
        var draft = drafts.CreateBlank();
        // Its own number: the folder of drafts is shared with other tests.
        const long recording = 1_798_000_000_123;
        drafts.MarkTold(draft, recording);
        Task<string> AskAsync()
        {
            return host.Client.GetStringAsync(new Uri($"{TellEndpoints.PostPath}/{recording}", UriKind.Relative));
        }

        Assert.Contains("\"open\"", await AskAsync(), StringComparison.Ordinal);

        drafts.MarkSaved(draft, "eigen-1");
        var left = await AskAsync();
        Assert.Contains("\"left\"", left, StringComparison.Ordinal);
        Assert.Contains("\"recipe\":\"eigen-1\"", left, StringComparison.Ordinal);

        drafts.KeepVoice(draft, new ToldBy(null, Day, Keep: false), null);
        drafts.HandOverVoice(draft, "eigen-1", _extras, _voices);
        Assert.Contains("\"taken\"", await AskAsync(), StringComparison.Ordinal);

        // The words were sent a second time, and that draft is still open.
        var second = drafts.CreateBlank();
        drafts.MarkTold(second, recording);
        Assert.Contains("\"taken\"", await AskAsync(), StringComparison.Ordinal);
        drafts.Delete(second);

        drafts.Delete(draft);
        Assert.Contains("\"gone\"", await AskAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutTheRecording_OnlyThePersonStays_AndNobodyWithoutAName()
    {
        var draft = _drafts.CreateBlank();
        _drafts.KeepVoice(draft, new ToldBy("Oma", Day), Audio());
        // Saving failed, and the person changed their mind.
        _drafts.KeepVoice(draft, new ToldBy("Oma", Day, Keep: false), null);
        HandOver(draft);

        Assert.Null(Assert.Single(Voices).File);
        Assert.False(Directory.Exists(_voices.Folder));

        var nobody = _drafts.CreateBlank();
        _drafts.KeepVoice(nobody, new ToldBy(null, Day), null);
        HandOver(nobody);
        _ = Assert.Single(Voices);
    }

    [Fact]
    public void ACorrectedName_ChangesThePerson_AlsoWithoutARecording()
    {
        var draft = _drafts.CreateBlank();
        _drafts.KeepVoice(draft, new ToldBy("Oma", Day, Keep: false), null);
        HandOver(draft);

        _drafts.KeepVoice(draft, new ToldBy("Oma Rosa", Day, Keep: false), null);
        HandOver(draft);

        var voice = Assert.Single(Voices);
        Assert.Equal("Oma Rosa", voice.By);
        Assert.Null(voice.File);
    }

    [Fact]
    public void ARecordingThatComesLater_JoinsThePersonOfTheFirstSave()
    {
        var draft = _drafts.CreateBlank();
        _drafts.MarkTold(draft, 7);
        // The switch was on, but the recording did not arrive in time.
        _drafts.KeepVoice(draft, new ToldBy("Oma", Day), null);
        HandOver(draft);
        Assert.False(_drafts.IsVoiceSettled(draft));

        _drafts.KeepVoice(draft, new ToldBy("Oma Rosa", Day), Audio());
        HandOver(draft);

        var voice = Assert.Single(Voices);
        Assert.Equal("Oma Rosa", voice.By);
        Assert.NotNull(voice.File);
        Assert.True(_drafts.IsVoiceSettled(draft));

        // And once it is there, "do not keep" takes the recording, not the person.
        _drafts.KeepVoice(draft, new ToldBy("Oma Rosa", Day, Keep: false), null);
        HandOver(draft);
        Assert.Null(Assert.Single(Voices).File);
    }

    [Fact]
    public void AfterAFailedSave_TheRecordingWaitsForTheNextOne()
    {
        var draft = _drafts.CreateBlank();
        _drafts.KeepVoice(draft, new ToldBy("Oma", Day), Audio());

        // Saved again on another device, which has no copy.
        _drafts.KeepVoice(draft, new ToldBy("Oma Rosa", Day), null);
        HandOver(draft);

        var voice = Assert.Single(Voices);
        Assert.Equal("Oma Rosa", voice.By);
        Assert.NotNull(voice.File);
    }

    [Fact]
    public void TheDevicesCopy_GoesOnlyOnceTheRecipeHasIt_OrNobodyWantsIt()
    {
        var draft = _drafts.CreateBlank();
        _drafts.MarkTold(draft, 7);
        Assert.Equal("?told-left=7", TellEndpoints.AfterSave(_drafts, draft));

        // The switch is on, but no recording came along: the device has the only one.
        _drafts.KeepVoice(draft, new ToldBy("Oma", Day), null);
        HandOver(draft);
        Assert.Equal("?told-left=7", TellEndpoints.AfterSave(_drafts, draft));

        _drafts.KeepVoice(draft, new ToldBy("Oma", Day), Audio());
        Assert.False(_drafts.IsVoiceSettled(draft));
        HandOver(draft);
        // Also when the person sees it only later: the answer stays with the draft.
        Assert.Equal("?told=7", TellEndpoints.AfterSave(_drafts, draft));

        var declined = _drafts.CreateBlank();
        _drafts.MarkTold(declined, 8);
        _drafts.KeepVoice(declined, new ToldBy(null, Day, Keep: false), null);
        HandOver(declined);
        Assert.Equal("?told=8", TellEndpoints.AfterSave(_drafts, declined));

        var typed = _drafts.CreateBlank();
        _drafts.MarkTold(typed, 0);
        Assert.Null(TellEndpoints.AfterSave(_drafts, typed));
        Assert.Null(TellEndpoints.AfterSave(_drafts, _drafts.CreateBlank()));
    }

    [Fact]
    public async Task FailBackSave_KeepsRecordingNameAndSwitch()
    {
        var importer = new FakeRecipeImporter();
        importer.SetupOutcome(ImportOutcome.Failed("failed"));
        using var host = new RecipeListEndpointTests();
        var app = host.With(importer);
        using var client = app.CreateClient(new() { AllowAutoRedirect = false });
        var drafts = app.Services.GetRequiredService<DraftStore>();
        var jobs = app.Services.GetRequiredService<IImportJobScheduler>();
        var draft = drafts.CreateBlank();
        drafts.MarkTold(draft, 7);
        var page = new Uri($"/import/draft/{draft}", UriKind.Relative);

        Assert.Contains("data-told-voice hidden", await client.GetStringAsync(page), StringComparison.Ordinal);

        var status = await SaveAsync(client, page, "Oma", withAudio: true);
        _ = await jobs.WaitForCompletionAsync(Guid.Parse(status.Split('/')[^1]), CancellationToken.None);
        // The device keeps its copy: the draft's goes with the draft after a few days.
        Assert.DoesNotContain("data-told-taken", await client.GetStringAsync(new Uri(status, UriKind.RelativeOrAbsolute)), StringComparison.Ordinal);

        var again = await client.GetStringAsync(page);
        Assert.DoesNotContain("data-told-voice hidden", again, StringComparison.Ordinal);
        Assert.Contains("name=\"Form.By\" value=\"Oma\"", again, StringComparison.Ordinal);

        status = await SaveAsync(client, page, "Oma", withAudio: false);
        _ = await jobs.WaitForCompletionAsync(Guid.Parse(status.Split('/')[^1]), CancellationToken.None);
        Assert.True(drafts.HasVoice(draft));
    }

    [Fact]
    public async Task AReadingThatFailed_GivesTheRecordingBackToTheTellPage()
    {
        var importer = new FakeRecipeImporter();
        importer.SetupOutcome(ImportOutcome.Failed("failed"));
        using var host = new RecipeListEndpointTests();
        var app = host.With(importer);
        using var client = app.CreateClient(new() { AllowAutoRedirect = false });
        var drafts = app.Services.GetRequiredService<DraftStore>();
        var jobs = app.Services.GetRequiredService<IImportJobScheduler>();
        var draft = await drafts.CreateAsync([], "Zwei Pastinaken anbraten.", url: null, CancellationToken.None);
        // Its own number: the folder of drafts is shared with other tests.
        const long recording = 1_798_000_000_456;
        drafts.MarkTold(draft, recording);

        var job = jobs.RunInBackground(jobs.EnqueueExtractDraft(draft));
        _ = await jobs.WaitForCompletionAsync(job, CancellationToken.None);
        var status = await client.GetStringAsync(new Uri(ImportActivity.StatusHref(job), UriKind.Relative));

        Assert.Contains("data-told-back=\"1798000000456\"", status, StringComparison.Ordinal);
        Assert.DoesNotContain("data-told-sent", status, StringComparison.Ordinal);
        Assert.Contains($"href=\"{TellEndpoints.Page}\"", status, StringComparison.Ordinal);
        // "Erzählen" learns it without that page.
        Assert.Equal("failed", TellEndpoints.Outcome(drafts, jobs, recording).State);

        // Sent again, and that draft was read: the old job's page must not take the recording from it.
        var retry = drafts.CreateBlank();
        drafts.MarkTold(retry, recording);
        Assert.Equal("open", TellEndpoints.Outcome(drafts, jobs, recording).State);
        var later = await client.GetStringAsync(new Uri(ImportActivity.StatusHref(job), UriKind.Relative));
        Assert.DoesNotContain("data-told-back", later, StringComparison.Ordinal);
        drafts.Delete(retry);
        drafts.Delete(draft);
    }

    [Fact]
    public void ANameThatJoinsAPersonWithARecording_IsCorrectedThere_AndTheirRecordingStays()
    {
        _ = _extras.AddVoice("eigen-1", new VoiceRecording("vom-rezept.m4a", Day, "Oma"));
        var draft = _drafts.CreateBlank();
        _drafts.KeepVoice(draft, new ToldBy("oma", Day, Keep: false), null);
        HandOver(draft);

        _drafts.KeepVoice(draft, new ToldBy("Oma Rosa", Day, Keep: false), null);
        HandOver(draft);

        var voice = Assert.Single(Voices);
        Assert.Equal(("Oma Rosa", "vom-rezept.m4a"), (voice.By, voice.File));
    }

    [Fact]
    public void ARecordingThePersonGotOnTheRecipePage_IsNotTakenForTheDraftsOwn()
    {
        var draft = _drafts.CreateBlank();
        _drafts.MarkTold(draft, 7);
        _drafts.KeepVoice(draft, new ToldBy("Oma", Day), null);
        HandOver(draft);
        _ = _extras.AddVoice("eigen-1", new VoiceRecording("vom-rezept.m4a", Day, "Oma"));

        _drafts.KeepVoice(draft, new ToldBy("Oma", Day), Audio());
        HandOver(draft);

        Assert.Equal(2, Voices.Count);
        Assert.All(Voices, v => Assert.NotNull(v.File));
        Assert.True(_drafts.IsVoiceSettled(draft));
    }

    [Fact]
    public async Task ARefusedForm_RemembersNameAndDeclinedRecording()
    {
        using var host = new RecipeListEndpointTests();
        var drafts = host.Services.GetRequiredService<DraftStore>();
        var draft = drafts.CreateBlank();
        drafts.MarkTold(draft, 7);
        var page = $"/import/draft/{draft}";

        // Servings out of range; the switch is off, so the form does not name it.
        using var answer = await host.PostAsync(page, await host.TokenAsync(page), ("_handler", "draft-form"), ("Form.Action", "save"),
            ("Form.Title", "Suppe"), ("Form.Ingredients", "1 l Wasser"), ("Form.Servings", "0"), ("Form.By", "Oma"));

        Assert.Equal(("Oma", false), (drafts.Teller(draft)?.By, drafts.Teller(draft)?.Keep));
        var again = await host.Client.GetStringAsync(new Uri(page, UriKind.Relative));
        Assert.Contains("name=\"Form.By\" value=\"Oma\"", again, StringComparison.Ordinal);
        Assert.DoesNotMatch("id=\"told-keep\"[^>]* checked", again);
    }

    private static async Task<string> SaveAsync(HttpClient client, Uri page, string by, bool withAudio)
    {
        var token = await client.TokenAsync(page.OriginalString);
        var values = new (string Name, string Value)[]
        {
            (PageForm.TokenField, token), ("_handler", "draft-form"), ("Form.Action", "save"), ("Form.Title", "Suppe"),
            ("Form.Ingredients", "1 l Wasser"), ("Form.By", by), ("Form.KeepVoice", "true"),
        }.Select(v => (v.Name, Content: new StringContent(v.Value))).ToList();
        using var audio = new ByteArrayContent(FamilyVoiceTests.Mp4);
        using var form = new MultipartFormDataContent();
        values.ForEach(v => form.Add(v.Content, v.Name));
        if (withAudio)
        {
            form.Add(audio, "audio", "aufnahme.m4a");
        }

        using var answer = await client.PostAsync(page, form);
        return answer.Headers.Location!.OriginalString;
    }

    [Fact]
    public void ARecordingWithoutRoom_StaysWithTheDraft()
    {
        var draft = _drafts.CreateBlank();
        _drafts.KeepVoice(draft, new ToldBy("Oma", Day), Audio());

        _drafts.HandOverVoice(draft, "eigen-1", _extras, new RecipeVoiceStore(new HouseholdFolder(_dir), static _ => 0));

        Assert.Empty(Voices);
        Assert.Equal(2, Directory.GetFiles(_drafts.FolderOf(draft), "voice.*").Length);
        _drafts.MarkTold(draft, 7);
        Assert.Equal("?told-left=7&voice=speicher", TellEndpoints.AfterSave(_drafts, draft));
    }

    [Fact]
    public void ADraftDiscardedMeanwhile_TakesNoVoice_AndIsNoError()
    {
        var draft = _drafts.CreateBlank();
        _drafts.MarkTold(draft, 7);
        _drafts.Delete(draft);

        _drafts.KeepVoice(draft, new ToldBy("Oma", Day), Audio());
        _drafts.KeepVoice(draft, new ToldBy("Oma", Day, Keep: false), null);
        HandOver(draft);

        Assert.Empty(Voices);
        Assert.False(Directory.Exists(_drafts.FolderOf(draft)));
    }

    [Fact]
    public void Check_SaysBeforehand_WhatSavingWouldRefuse()
    {
        Assert.Equal(RecipePhotoStore.SaveResult.Saved, _voices.Check(Audio(), FamilyVoiceTests.Mp4.Length));
        Assert.Equal(RecipePhotoStore.SaveResult.TooLarge, _voices.Check(Audio(), RecipeVoiceStore.MaxFileBytes + 1));
        Assert.Equal(RecipePhotoStore.SaveResult.WrongType, _voices.Check(new MemoryStream("<svg/>"u8.ToArray()), 6));
        Assert.Equal(RecipePhotoStore.SaveResult.StoreFull,
            new RecipeVoiceStore(new HouseholdFolder(_dir), static _ => 0).Check(Audio(), FamilyVoiceTests.Mp4.Length));
    }

    [Fact]
    public void SpeechFiles_AreServedUnderTheNewestVersion_AndMissingOnesTurnTheOfferOff()
    {
        _ = Directory.CreateDirectory(Path.Combine(_dir, "speech", "9"));
        var newest = Directory.CreateDirectory(Path.Combine(_dir, "speech", "10")).FullName;
        File.WriteAllBytes(Path.Combine(newest, "model.onnx"), new byte[1_200_000]);

        var files = SpeechFiles.In(Path.Combine(_dir, "speech"));

        Assert.Equal(("/speech/10", 2), (files.Address, files.Megabytes));
        Assert.Null(SpeechFiles.In(null).Address);
        Assert.Null(SpeechFiles.In(Path.Combine(_dir, "none")).Address);
    }
}
