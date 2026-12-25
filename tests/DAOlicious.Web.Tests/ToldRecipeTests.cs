using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Recipes;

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
    public void WithoutTheRecording_OnlyThePersonStays_AndNobodyWithoutAName()
    {
        var draft = _drafts.CreateBlank();
        _drafts.KeepVoice(draft, new ToldBy("Oma", Day), Audio());
        // Saving failed, and the person changed their mind.
        _drafts.KeepVoice(draft, new ToldBy("Oma", Day), null);
        HandOver(draft);

        Assert.Null(Assert.Single(Voices).File);
        Assert.False(Directory.Exists(_voices.Folder));

        var nobody = _drafts.CreateBlank();
        _drafts.KeepVoice(nobody, new ToldBy(null, Day), null);
        HandOver(nobody);
        _ = Assert.Single(Voices);
    }

    [Fact]
    public void ARecordingWithoutRoom_StaysWithTheDraft()
    {
        var draft = _drafts.CreateBlank();
        _drafts.KeepVoice(draft, new ToldBy("Oma", Day), Audio());

        _drafts.HandOverVoice(draft, "eigen-1", _extras, new RecipeVoiceStore(new HouseholdFolder(_dir), static _ => 0));

        Assert.Empty(Voices);
        Assert.Equal(2, Directory.GetFiles(_drafts.FolderOf(draft), "voice.*").Length);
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
        _ = Directory.CreateDirectory(Path.Combine(_dir, "speech", "1"));
        var newest = Directory.CreateDirectory(Path.Combine(_dir, "speech", "2")).FullName;
        File.WriteAllBytes(Path.Combine(newest, "model.onnx"), new byte[1_200_000]);

        var files = SpeechFiles.In(Path.Combine(_dir, "speech"));

        Assert.Equal(("/speech/2", 2), (files.Address, files.Megabytes));
        Assert.Null(SpeechFiles.In(null).Address);
        Assert.Null(SpeechFiles.In(Path.Combine(_dir, "none")).Address);
    }
}
