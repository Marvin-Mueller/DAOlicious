using System.Net;
using System.Net.Http.Headers;
using DAOlicious.Web.Household;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>Recordings of someone telling a recipe (docs/features/family-voices.md): files, limits and the recipe page's posts.</summary>
public sealed class FamilyVoiceTests : IDisposable
{
    /// <summary>The start of an MP4 file, as Safari records it.</summary>
    internal static readonly byte[] Mp4 = [0, 0, 0, 0x1C, 0x66, 0x74, 0x79, 0x70, 0x69, 0x73, 0x6F, 0x35, 1, 2, 3, 4];

    private const string Page = "/recipe/gratin";

    private readonly TestDataDir _dir = new("dao-voices-");
    private readonly RecipeListEndpointTests _host = new();
    private readonly RecipeVoiceStore _store;

    public FamilyVoiceTests()
    {
        _store = new RecipeVoiceStore(new HouseholdFolder(_dir));
    }

    private IReadOnlyList<VoiceRecording> Voices => _host.Extras.Get("gratin").Voices ?? [];

    /// <inheritdoc/>
    public void Dispose()
    {
        _host.Dispose();
        _dir.Dispose();
    }

    [Theory]
    [InlineData(new byte[] { 0, 0, 0, 0x1C, 0x66, 0x74, 0x79, 0x70, 0, 0, 0, 0 }, "audio/mp4")]
    [InlineData(new byte[] { 0x1A, 0x45, 0xDF, 0xA3, 0, 0, 0, 0, 0, 0, 0, 0 }, "audio/webm")]
    [InlineData(new byte[] { 0x4F, 0x67, 0x67, 0x53, 0, 0, 0, 0, 0, 0, 0, 0 }, "audio/ogg")]
    [InlineData(new byte[] { 0x49, 0x44, 0x33, 4, 0, 0, 0, 0, 0, 0, 0, 0 }, "audio/mpeg")]
    [InlineData(new byte[] { 0xFF, 0xFB, 0x90, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, "audio/mpeg")]
    public void TheFirstBytes_DecideTheType(byte[] content, string type)
    {
        ArgumentNullException.ThrowIfNull(content);
        var (result, name) = _store.Save(new MemoryStream(content), content.Length);

        Assert.Equal(RecipePhotoStore.SaveResult.Saved, result);
        var found = Assert.NotNull(_store.Find(name));
        Assert.Equal(type, found.ContentType);
        Assert.Equal(content, File.ReadAllBytes(found.Path));
    }

    [Fact]
    public void OtherFiles_TooLargeOnes_AndAFullStore_AreRefused()
    {
        Assert.Equal(RecipePhotoStore.SaveResult.WrongType, _store.Save(new MemoryStream("<svg/>"u8.ToArray()), 6).Result);
        Assert.Equal(RecipePhotoStore.SaveResult.TooLarge, _store.Save(new MemoryStream(Mp4), RecipeVoiceStore.MaxFileBytes + 1).Result);

        _ = Directory.CreateDirectory(_store.Folder);
        using (var big = File.Create(Path.Combine(_store.Folder, "big")))
        {
            big.SetLength(RecipeVoiceStore.MaxTotalBytes);
        }

        Assert.Equal(RecipePhotoStore.SaveResult.StoreFull, _store.Save(new MemoryStream(Mp4), Mp4.Length).Result);
    }

    [Fact]
    public void AVolumeNearlyFull_TakesNoRecording_ForTheOtherHouseholdsSake()
    {
        var free = RecipeVoiceStore.KeepFreeBytes + Mp4.Length;
        var store = new RecipeVoiceStore(new HouseholdFolder(_dir), _ => free);
        Assert.Equal(RecipePhotoStore.SaveResult.Saved, store.Save(new MemoryStream(Mp4), Mp4.Length).Result);

        free--;
        Assert.Equal(RecipePhotoStore.SaveResult.StoreFull, store.Save(new MemoryStream(Mp4), Mp4.Length).Result);
    }

    [Fact]
    public void ABrokenOffCopy_LeavesNothingBehind()
    {
        using var broken = new BrokenStream();

        _ = Assert.Throws<IOException>(() => _store.Save(broken, 1000));

        Assert.Empty(Directory.EnumerateFiles(_store.Folder));
    }

    [Fact]
    public void ARestore_KeepsRecordingsWhoseFileIsHere_AndDropsTheOthers()
    {
        var day = new DateOnly(2026, 12, 1);
        var here = new VoiceRecording(_store.Save(new MemoryStream(Mp4), Mp4.Length).Name, day);
        var newer = new VoiceRecording(_store.Save(new MemoryStream(Mp4), Mp4.Length).Name, day);
        var gone = new VoiceRecording("0123456789abcdef0123456789abcdef.m4a", day);
        var extras = new RecipeExtrasStore(Path.Combine(_dir, RecipeExtrasStore.FileName));
        extras.SetVoices("a", [here, gone]);
        var before = new Dictionary<string, RecipeExtras>(StringComparer.Ordinal)
        {
            ["a"] = new("a", Voices: [here]),
            ["b"] = new("b", Voices: [newer]),
        };

        _store.KeepAfterRestore(before, extras);

        Assert.Equal([here], extras.Get("a").Voices);
        Assert.Equal([newer], extras.Get("b").Voices);
    }

    /// <summary>A person without a recording has no file to look for; one whose recording is gone keeps their name.</summary>
    [Fact]
    public void ARestore_KeepsThePeople()
    {
        var day = new DateOnly(2026, 12, 1);
        const string lost = "0123456789abcdef0123456789abcdef.m4a";
        var extras = new RecipeExtrasStore(Path.Combine(_dir, RecipeExtrasStore.FileName));
        extras.SetVoices("a", [new VoiceRecording(null, day, "Oma", Id: "p1"), new VoiceRecording(lost, day, "Opa")]);

        _store.KeepAfterRestore(new Dictionary<string, RecipeExtras>(StringComparer.Ordinal), extras);

        Assert.Equal([new VoiceRecording(null, day, "Oma", Id: "p1"), new VoiceRecording(null, day, "Opa", Id: lost)], extras.Get("a").Voices);
    }

    /// <summary>The ZIP holds the people: who was added later goes, and who was added again appears once, with their recording.</summary>
    [Fact]
    public void ARestore_BringsThePeopleOfTheZip_AndNobodyTwice()
    {
        var day = new DateOnly(2026, 12, 1);
        var file = _store.Save(new MemoryStream(Mp4), Mp4.Length).Name;
        var (replaced, kept, dropped, alone) = (Photo(), Photo(), Photo(), Photo());
        var extras = new RecipeExtrasStore(Path.Combine(_dir, RecipeExtrasStore.FileName));
        extras.SetVoices("a", [new VoiceRecording(null, day, "Oma", replaced, "p1"), new VoiceRecording(null, day, "Opa", Id: "p2")]);
        var before = new Dictionary<string, RecipeExtras>(StringComparer.Ordinal)
        {
            ["a"] = new("a", Voices: [new(null, day, "Opa", Id: "p3"), new(file, day, "Oma", kept), new(null, day, "Rosa", dropped, "p4")]),
            ["b"] = new("b", Voices: [new(null, day, "Rosa", alone, "p5")]),
        };

        _store.KeepAfterRestore(before, extras);

        Assert.Equal([new VoiceRecording(file, day, "Oma", kept, "p1"), new VoiceRecording(null, day, "Opa", Id: "p2")], extras.Get("a").Voices);
        Assert.Null(extras.Get("b").Voices);
        // Files nobody names any more would stay in the backups and count towards the limit for ever.
        Assert.Equal(new[] { file, kept }.Order(StringComparer.Ordinal), Directory.EnumerateFiles(_store.Folder).Select(Path.GetFileName).Order(StringComparer.Ordinal));

        string? Photo()
        {
            return _store.SavePhoto(new MemoryStream(RecipeMediaTests.Jpeg), RecipeMediaTests.Jpeg.Length).Name;
        }
    }

    /// <summary>The photo was added or replaced after the ZIP was made, which deleted the older file.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("0123456789abcdef0123456789abcdef.jpg")]
    public void ARestore_KeepsThePhotoThatIsStillHere(string? photoInZip)
    {
        var day = new DateOnly(2026, 12, 1);
        var photo = _store.SavePhoto(new MemoryStream(RecipeMediaTests.Jpeg), RecipeMediaTests.Jpeg.Length).Name;
        var voice = new VoiceRecording(_store.Save(new MemoryStream(Mp4), Mp4.Length).Name, day, "Oma", photo);
        var extras = new RecipeExtrasStore(Path.Combine(_dir, RecipeExtrasStore.FileName));
        extras.SetVoices("a", [voice with { Photo = photoInZip }]);

        _store.KeepAfterRestore(new Dictionary<string, RecipeExtras>(StringComparer.Ordinal) { ["a"] = new("a", Voices: [voice]) }, extras);

        Assert.Equal([voice], extras.Get("a").Voices);
    }

    [Theory]
    [InlineData("../recipe-extras.json")]
    [InlineData("0123456789abcdef0123456789abcdef.m4a")]
    [InlineData("0123456789abcdef0123456789abcdef.html")]
    [InlineData(null)]
    public void UnknownNames_FindNothing(string? name) => Assert.Null(_store.Find(name));

    [Theory]
    [InlineData("  Oma  ", "Oma")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void Names_AreTrimmed(string? typed, string? stored) => Assert.Equal(stored, VoiceRecording.CleanName(typed));

    [Fact]
    public async Task ARecording_ShowsOnTheRecipe_AndPlaysFromAnyPlace()
    {
        Assert.Equal($"{Page}?voice=saved#voices", await AddAsync(Mp4, RecipeMediaTests.Jpeg, ("by", " Oma ")));

        var voice = Assert.Single(Voices);
        Assert.Equal("Oma", voice.By);
        var page = await _host.Client.GetStringAsync(new Uri(Page, UriKind.Relative));
        Assert.Contains(RecipeVoiceEndpoints.FilePath(voice.File!), page, StringComparison.Ordinal);
        Assert.Contains(RecipeVoiceEndpoints.FilePath(voice.Photo!), page, StringComparison.Ordinal);

        using var request = new HttpRequestMessage(HttpMethod.Get, RecipeVoiceEndpoints.FilePath(voice.File!));
        request.Headers.Range = new RangeHeaderValue(4, 7);
        using var part = await _host.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.PartialContent, part.StatusCode);
        Assert.Equal(Mp4[4..8], await part.Content.ReadAsByteArrayAsync());
        Assert.True(part.Headers.CacheControl is { Private: true });
    }

    [Fact]
    public async Task ABadPhoto_NeverCostsTheRecording()
    {
        Assert.Equal($"{Page}?voice=foto#voices", await AddAsync(Mp4, "<svg/>"u8.ToArray()));

        Assert.Null(Assert.Single(Voices).Photo);
    }

    [Fact]
    public async Task WhatCannotBeStored_IsNamed()
    {
        Assert.Equal($"{Page}?voice=leer#voices", await AddAsync([], null));
        Assert.Equal($"{Page}?voice=typ#voices", await AddAsync("text"u8.ToArray(), null));
        Assert.Empty(Voices);

        for (var i = 0; i < RecipeVoiceStore.MaxPerRecipe; i++)
        {
            _ = _host.Extras.AddVoice("gratin", new VoiceRecording($"{i}.m4a", new DateOnly(2026, 12, 1)));
        }

        Assert.Equal($"{Page}?voice=voll#voices", await AddAsync(Mp4, null));
        Assert.Equal(RecipeVoiceStore.MaxPerRecipe, Voices.Count);
    }

    [Fact]
    public async Task APerson_NeedsNoRecording_AndGetsItLater()
    {
        Assert.Equal($"{Page}?voice=saved#voices", await SendAsync(RecipeVoiceEndpoints.AddPath, null, RecipeMediaTests.Jpeg, ("by", "Oma")));
        var person = Assert.Single(Voices);
        Assert.Null(person.File);
        var page = await _host.Client.GetStringAsync(new Uri(Page, UriKind.Relative));
        Assert.Contains("Von Oma", page, StringComparison.Ordinal);
        Assert.DoesNotContain("<audio class=\"voice__player\" controls preload", page, StringComparison.Ordinal);

        _ = await SendAsync(RecipeVoiceEndpoints.ChangePath, null, null, ("key", person.Key), ("by", " "));
        Assert.Equal("Oma", Assert.Single(Voices).By);

        _ = await AddAsync(Mp4, null, ("by", "oma"));
        var told = Assert.Single(Voices);
        Assert.Equal((person.Key, "Oma", person.Photo), (told.Key, told.By, told.Photo));
        Assert.NotNull(told.File);
    }

    /// <summary>An upload takes long: the entry it was meant for can be filled or gone once it is there.</summary>
    [Fact]
    public async Task UploadsAtTheSameTime_LoseNoRecording()
    {
        _ = await SendAsync(RecipeVoiceEndpoints.AddPath, null, null, ("by", "Oma"));

        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => AddAsync(Mp4, null, ("by", "Oma"))));

        Assert.All(results, r => Assert.Equal($"{Page}?voice=saved#voices", r));
        Assert.Equal(4, Voices.Select(v => v.File).OfType<string>().Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(4, Voices.Count);
    }

    [Fact]
    public void ARecording_StandsOnItsOwn_WhenItsPersonWasFilledOrRemoved()
    {
        var day = new DateOnly(2026, 12, 1);
        var extras = new RecipeExtrasStore(Path.Combine(_dir, RecipeExtrasStore.FileName));
        var first = new VoiceRecording("1.m4a", day, "Oma");
        var second = new VoiceRecording("2.m4a", day, "Oma");

        _ = extras.AddVoice("a", new VoiceRecording(null, day, "Oma", Id: "p1"));
        Assert.True(extras.AddVoice("a", first).Stored);
        Assert.True(extras.AddVoice("a", second).Stored);
        Assert.Equal([first with { Id = "p1" }, second], extras.Get("a").Voices);

        // Removing the person from a page that shows no recording never takes one along.
        Assert.Null(extras.RemoveVoice("a", "p1", null));
        Assert.NotNull(extras.RemoveVoice("a", "p1", "1.m4a"));
        Assert.NotNull(extras.RemoveVoice("a", "p1", null));
        Assert.True(extras.AddVoice("a", first).Stored);
        Assert.Equal([second, first], extras.Get("a").Voices);
    }

    [Fact]
    public async Task NameAndPhoto_ForSomebodyWithARecording_JoinTheirCard()
    {
        _ = await AddAsync(Mp4, RecipeMediaTests.Jpeg, ("by", "Oma"));
        var before = Assert.Single(Voices);

        Assert.Equal($"{Page}?voice=saved#voices", await SendAsync(RecipeVoiceEndpoints.AddPath, null, RecipeMediaTests.Jpeg, ("by", "oma")));

        var after = Assert.Single(Voices);
        Assert.Equal(before with { Photo = after.Photo }, after);
        Assert.NotEqual(before.Photo, after.Photo);
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(before.Photo!));
    }

    [Fact]
    public async Task WithFivePeople_OneWithoutARecording_CanStillGetIt()
    {
        var day = new DateOnly(2026, 12, 1);
        const string sheet = "id=\"voice-add\"";
        for (var i = 1; i < RecipeVoiceStore.MaxPerRecipe; i++)
        {
            _ = _host.Extras.AddVoice("gratin", new VoiceRecording($"{i}.m4a", day));
        }

        _ = _host.Extras.AddVoice("gratin", new VoiceRecording(null, day, "Oma", Id: "p1"));
        Assert.Contains(sheet, await _host.Client.GetStringAsync(new Uri(Page, UriKind.Relative)), StringComparison.Ordinal);
        Assert.Equal($"{Page}?voice=voll#voices", await AddAsync(Mp4, null, ("by", "Opa")));

        Assert.Equal($"{Page}?voice=saved#voices", await AddAsync(Mp4, null, ("by", "Oma")));
        Assert.Equal(RecipeVoiceStore.MaxPerRecipe, Voices.Count);
        Assert.DoesNotContain(sheet, await _host.Client.GetStringAsync(new Uri(Page, UriKind.Relative)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task DeletingTheRecording_KeepsThePerson_UntilTheyAreRemoved()
    {
        _ = await AddAsync(Mp4, RecipeMediaTests.Jpeg, ("by", "Oma"));
        var voice = Assert.Single(Voices);
        var token = await _host.TokenAsync(Page);

        _ = await _host.PostAsync(RecipeVoiceEndpoints.DeletePath, token, ("recipeId", "gratin"), ("key", voice.Key), ("file", voice.File!));
        // The same tap from a page that still shows the recording.
        _ = await _host.PostAsync(RecipeVoiceEndpoints.DeletePath, token, ("recipeId", "gratin"), ("key", voice.Key), ("file", voice.File!));
        var person = Assert.Single(Voices);
        Assert.Equal((null, "Oma", voice.Photo, voice.Key), (person.File, person.By, person.Photo, person.Key));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(voice.File!));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(voice.Photo!));

        _ = await _host.PostAsync(RecipeVoiceEndpoints.DeletePath, token, ("recipeId", "gratin"), ("key", person.Key));
        Assert.Empty(Voices);
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(voice.Photo!));
    }

    [Fact]
    public async Task NameAndPhoto_CanChangeLater_AndTheOldPhotoGoes()
    {
        _ = await AddAsync(Mp4, RecipeMediaTests.Jpeg, ("by", "Oma"));
        var before = Assert.Single(Voices);

        _ = await SendAsync(RecipeVoiceEndpoints.ChangePath, null, RecipeMediaTests.Jpeg, ("key", before.Key), ("by", "Grossmutter"));

        var after = Assert.Single(Voices);
        Assert.Equal((before.File, "Grossmutter"), (after.File, after.By));
        Assert.NotEqual(before.Photo, after.Photo);
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(before.Photo!));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(after.Photo!));

        Assert.Equal($"{Page}?voice=foto-wechsel#voices",
            await SendAsync(RecipeVoiceEndpoints.ChangePath, null, "<svg/>"u8.ToArray(), ("key", before.Key), ("by", "Oma")));
        Assert.Equal(after.Photo, Assert.Single(Voices).Photo);
    }

    [Fact]
    public async Task Deleting_RemovesTheVoiceAndThePhoto_OnlyOfThatRecipe()
    {
        _ = await AddAsync(Mp4, RecipeMediaTests.Jpeg);
        var voice = Assert.Single(Voices);
        var token = await _host.TokenAsync(Page);

        _ = await _host.PostAsync(RecipeVoiceEndpoints.DeletePath, token, ("recipeId", "other"), ("key", voice.Key), ("file", voice.File!));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(voice.File!));

        _ = await _host.PostAsync(RecipeVoiceEndpoints.DeletePath, token, ("recipeId", "gratin"), ("key", voice.Key), ("file", voice.File!));
        Assert.Empty(Voices);
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(voice.File!));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(voice.Photo!));
    }

    /// <summary>Only an add that stored the audio lets the device drop its own copy.</summary>
    [Theory]
    [InlineData(RecipeVoiceEndpoints.Saved, true)]
    [InlineData(RecipeVoiceEndpoints.SavedWithoutPhoto, true)]
    [InlineData(RecipeVoiceEndpoints.PhotoNotChanged, false)]
    [InlineData("typ", false)]
    public async Task TheDevicesCopy_GoesOnlyOnceStored_AlsoWithoutRoomForMore(string result, bool stored)
    {
        for (var i = 0; i < RecipeVoiceStore.MaxPerRecipe; i++)
        {
            _ = _host.Extras.AddVoice("gratin", new VoiceRecording($"{i}.m4a", new DateOnly(2026, 12, 1)));
        }

        var page = await _host.Client.GetStringAsync(new Uri($"{Page}?voice={result}", UriKind.Relative));

        Assert.Contains("data-voice-of=\"home/gratin\"", page, StringComparison.Ordinal);
        Assert.Equal(stored, page.Contains("data-voice-stored", StringComparison.Ordinal));
    }

    private async Task<HttpStatusCode> StatusAsync(string name)
    {
        using var response = await _host.Client.GetAsync(new Uri(RecipeVoiceEndpoints.FilePath(name), UriKind.Relative));
        return response.StatusCode;
    }

    private Task<string?> AddAsync(byte[] audio, byte[]? photo, params (string Name, string Value)[] fields) =>
        SendAsync(RecipeVoiceEndpoints.AddPath, audio, photo, fields);

    private async Task<string?> SendAsync(string path, byte[]? audio, byte[]? photo, params (string Name, string Value)[] fields)
    {
        var token = await _host.TokenAsync(Page);
        var values = fields.Append(("recipeId", "gratin")).Append((PageForm.TokenField, token))
            .Select(f => (f.Item1, Content: new StringContent(f.Item2))).ToList();
        var files = new[] { ("audio", Bytes: audio), ("photo", Bytes: photo) }.Where(f => f.Bytes is not null)
            .Select(f => (f.Item1, Content: new ByteArrayContent(f.Bytes!))).ToList();
        using var form = new MultipartFormDataContent();
        values.ForEach(v => form.Add(v.Content, v.Item1));
        files.ForEach(f => form.Add(f.Content, f.Item1, f.Item1));

        using var response = await _host.Client.PostAsync(new Uri(path, UriKind.Relative), form);
        return response.Headers.Location?.OriginalString;
    }

    /// <summary>Starts like a recording, then the connection to the disk or person breaks.</summary>
    private sealed class BrokenStream : MemoryStream
    {
        public BrokenStream()
            : base([.. Mp4])
        {
        }

        public override void CopyTo(Stream destination, int bufferSize) => throw new IOException("broken");
    }
}
