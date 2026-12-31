using System.Text;
using DAOlicious.Web.Import;
using Microsoft.AspNetCore.Http;

namespace DAOlicious.Web.Tests;

/// <summary>Draft folders: safe file names, reading and corrections (ADR 0011).</summary>
public sealed class DraftStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"drafts-{Guid.NewGuid():N}");
    private readonly TimeProvider _time = TimeProvider.System;

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private DraftStore Store() => new(_root, _time);

    private static DraftFile File(string name, string? type) =>
        new(name, type, new MemoryStream(Encoding.UTF8.GetBytes("x")));

    [Fact]
    public async Task Create_UsesOwnFileNames()
    {
        var id = await Store().CreateAsync(
            [File("../../evil.sh", "image/jpeg"), File("scan.pdf", "application/pdf")], "Text", "https://www.tiktok.com/@a/video/1", CancellationToken.None);

        Assert.True(DraftStore.IsValidId(id));
        var input = Path.Combine(_root, id, "input");
        Assert.Equal(["01.jpg", "02.pdf"], Directory.GetFiles(input).Select(Path.GetFileName).Order());
        Assert.Equal("Text", await System.IO.File.ReadAllTextAsync(Path.Combine(_root, id, "text.txt")));
        Assert.Equal("https://www.tiktok.com/@a/video/1", Store().LinkOf(id));
    }

    [Theory]
    [InlineData("../etc")]
    [InlineData("ABCDEF0123456789ABCDEF0123456789")]
    [InlineData("")]
    [InlineData(null)]
    public void InvalidIds_AreRejected(string? id)
    {
        Assert.False(DraftStore.IsValidId(id));
        Assert.Null(Store().Read(id ?? string.Empty));
    }

    [Fact]
    public void Read_And_SaveCorrections_KeepIngestFields()
    {
        var id = Guid.NewGuid().ToString("N");
        var dir = Directory.CreateDirectory(Path.Combine(_root, id)).FullName;
        System.IO.File.WriteAllText(Path.Combine(dir, "draft.json"), """
            {"title": "Kuchen", "ingredients": ["200 g Mehl"], "instructions": ["Backen"],
             "uncertain": ["2 EL Zucker?"], "source_kind": "photo", "prep_time": 15}
            """);

        var draft = Store().Read(id)!;
        Assert.Equal("Kuchen", draft.Title);
        Assert.Equal(["2 EL Zucker?"], draft.Uncertain);
        Assert.Equal("photo", draft.SourceKind);

        _ = Store().SaveCorrections(id, " Apfelkuchen ", ["200 g Mehl", "2 Äpfel"], ["Backen"]);
        var saved = Store().Read(id)!;
        Assert.Equal("Apfelkuchen", saved.Title);
        Assert.Equal(["200 g Mehl", "2 Äpfel"], saved.Ingredients);
        Assert.Contains("\"prep_time\": 15", System.IO.File.ReadAllText(Path.Combine(dir, "draft.json")), StringComparison.Ordinal);
    }

    [Fact]
    public void CreateEdit_WritesReadyDraftThatReplacesTheRecipe()
    {
        var id = Store().CreateEdit(new RecipeEdit(
            "chefkoch-1", " Gratin ", ["200 ml Sahne", " "], ["Backen"], 20, 55, null, null, "https://www.chefkoch.de/rezepte/1/x.html"));

        var draft = Store().Read(id)!;
        Assert.Equal("Gratin", draft.Title);
        Assert.Equal(["200 ml Sahne"], draft.Ingredients);
        Assert.Equal("edited", draft.SourceKind);
        var json = System.Text.Json.Nodes.JsonNode.Parse(System.IO.File.ReadAllText(Store().DraftFileOf(id)))!;
        Assert.Equal("chefkoch-1", (string?)json["id"]);
        Assert.Equal(20, (int?)json["prep_time_minutes"]);
        Assert.Null(json["total_time_minutes"]);
    }

    [Fact]
    public void CreateBlank_WritesEmptyReadyDraftWithoutSource()
    {
        var id = Store().CreateBlank();

        Assert.True(DraftStore.IsValidId(id));
        var draft = Store().Read(id)!;
        Assert.True(draft.Blank);
        Assert.Equal(string.Empty, draft.Title);
        Assert.Empty(draft.Ingredients);
        Assert.Empty(draft.Instructions);
        Assert.Equal("text", draft.SourceKind);
        Assert.Null(draft.SourceUrl);
        Assert.False(Directory.Exists(Path.Combine(_root, id, "input")));
    }

    [Fact]
    public void CreateBlank_SaveCorrections_KeepsItBlankAndSaveable()
    {
        var id = Store().CreateBlank();

        _ = Store().SaveCorrections(id, "Omas Hafersuppe", ["50 g Haferflocken", "1 l Wasser"], ["Kochen"]);

        var draft = Store().Read(id)!;
        Assert.True(draft.Blank);
        Assert.Equal("Omas Hafersuppe", draft.Title);
        Assert.Equal(["50 g Haferflocken", "1 l Wasser"], draft.Ingredients);
        var json = System.Text.Json.Nodes.JsonNode.Parse(System.IO.File.ReadAllText(Store().DraftFileOf(id)))!;
        Assert.Null(json["id"]);
    }

    [Fact]
    public void Read_DraftWithoutBlankField_IsNotBlank()
    {
        var id = Store().CreateEdit(new RecipeEdit("eigen-1", "Suppe", ["1 Karotte"], [], null, null, null, null, null));

        Assert.False(Store().Read(id)!.Blank);
    }

    [Fact]
    public void CreateEdit_DropsNonWebSource()
    {
        var id = Store().CreateEdit(new RecipeEdit("eigen-1", "Suppe", ["1 Karotte"], [], null, null, null, null, "manual"));

        Assert.Null(Store().Read(id)!.SourceUrl);
    }

    [Fact]
    public async Task Create_RemovesOldDrafts()
    {
        var old = await Store().CreateAsync([], "alt", null, CancellationToken.None);
        Directory.SetLastWriteTimeUtc(Path.Combine(_root, old), _time.GetUtcNow().UtcDateTime - TimeSpan.FromDays(4));

        _ = await Store().CreateAsync([], "neu", null, CancellationToken.None);

        Assert.False(Directory.Exists(Path.Combine(_root, old)));
    }

    [Theory]
    [InlineData("a.jpg", "image/jpeg", true)]
    [InlineData("a.heic", "image/heic", true)]
    [InlineData("a.pdf", "application/pdf", true)]
    [InlineData("a.exe", "application/octet-stream", false)]
    [InlineData("a.txt", null, false)]
    public void IsSupported_OnlyPhotosAndPdfs(string name, string? type, bool expected) =>
        Assert.Equal(expected, DraftStore.IsSupported(File(name, type)));
}

/// <summary>Share target and upload checks (ADR 0011).</summary>
public sealed class DraftEndpointsTests
{
    private static readonly FormFileCollection NoFiles = [];

    private static DraftEndpoints.ShareInput Input(string? url, string? text) => new(url, text, NoFiles);

    [Fact]
    public void Link_FromUrlField_Wins() =>
        Assert.Equal("https://a.ch/r", Input(" https://a.ch/r ", "see https://b.ch").Link);

    [Fact]
    public void Link_FromSharedText()
    {
        var input = Input(null, "Schau dir das an! https://www.instagram.com/p/abc/.");
        Assert.Equal("https://www.instagram.com/p/abc/", input.Link);
        Assert.Equal("Schau dir das an! .", input.TextWithoutLink);
    }

    [Theory]
    [InlineData("https://www.instagram.com/reel/x", true)]
    [InlineData("https://vm.tiktok.com/abc", true)]
    [InlineData("https://tiktok.com.evil.ch/x", false)]
    [InlineData("https://www.chefkoch.de/rezepte/1/a.html", false)]
    [InlineData(null, false)]
    public void IsSocial_MatchesHostOnly(string? link, bool expected) =>
        Assert.Equal(expected, DraftEndpoints.IsSocial(link));

    [Theory]
    [InlineData("none", true)]
    [InlineData("same-origin", true)]
    [InlineData("cross-site", false)]
    [InlineData("", false)]
    public void OnlyUserStartedShares_StartWork(string site, bool expected)
    {
        var ctx = new DefaultHttpContext();
        if (!string.IsNullOrEmpty(site))
        {
            ctx.Request.Headers["Sec-Fetch-Site"] = site;
        }

        Assert.Equal(expected, DraftEndpoints.IsUserInitiated(ctx.Request));
    }

    [Fact]
    public void Prefill_RecipePage_GoesToLinkField() =>
        Assert.Equal("/import?url=https%3A%2F%2Fa.ch%2Fr", DraftEndpoints.PrefillAddress(Input("https://a.ch/r", null)));

    [Theory]
    [InlineData("Schau (https://a.ch/r)!")]
    [InlineData("“https://a.ch/r”")]
    [InlineData("Kennst du „https://a.ch/r“?")]
    public void Prefill_LinkInASentence_DropsThePunctuationAroundIt(string text) =>
        Assert.Equal("/import?url=https%3A%2F%2Fa.ch%2Fr", DraftEndpoints.PrefillAddress(Input(null, text)));

    [Fact]
    public void Prefill_Post_OpensTextWithLink() =>
        Assert.Equal(
            "/import?text=Rezept&url=https%3A%2F%2Fwww.tiktok.com%2Fv%2F1#text",
            DraftEndpoints.PrefillAddress(Input(null, "Rezept https://www.tiktok.com/v/1")));

    [Fact]
    public void Prefill_InstagramPost_OffersScreenshots() =>
        Assert.Equal(
            "/import?url=https%3A%2F%2Fwww.instagram.com%2Fshare%2FBAX&problem=instagram#foto",
            DraftEndpoints.PrefillAddress(Input(null, "Schau mal https://www.instagram.com/share/BAX")));

    [Fact]
    public void ShareAddress_UnencodedLink_AsksToUpdateTheShortcut() =>
        Assert.Equal(
            "/import?url=https%3A%2F%2Fwww.chefkoch.de%2Frezepte%2F1&shortcut=old",
            DraftEndpoints.ShareAddress(new QueryString("?url=https://www.chefkoch.de/rezepte/1"), "https://www.chefkoch.de/rezepte/1", ""));

    [Fact]
    public void ShareAddress_EncodedLink_NoHint() =>
        Assert.Equal(
            "/import?url=https%3A%2F%2Fwww.chefkoch.de%2Frezepte%2F1",
            DraftEndpoints.ShareAddress(new QueryString("?url=https%3A%2F%2Fwww.chefkoch.de%2Frezepte%2F1"), "https://www.chefkoch.de/rezepte/1", ""));

    [Theory]
    [InlineData("/import?url=x#foto", "/import?url=x&shortcut=old#foto")]
    [InlineData("/import", "/import?shortcut=old")]
    public void WithQuery_KeepsTheFragmentLast(string address, string expected) =>
        Assert.Equal(expected, DraftEndpoints.WithQuery(address, "shortcut=old"));

    [Fact]
    public void ShareAddress_NothingShared_SaysSo() =>
        Assert.Equal("/import?problem=share-empty", DraftEndpoints.ShareAddress(new QueryString("?url="), "", ""));

    [Fact]
    public void ShareAddress_LinkSplitOverParameters_FindsIt() =>
        Assert.Equal(
            "/import?url=https%3A%2F%2Fwww.instagram.com%2Freel%2FX%2F&problem=instagram&shortcut=old#foto",
            DraftEndpoints.ShareAddress(new QueryString("?url=&x=https://www.instagram.com/reel/X/"), "", ""));

    [Theory]
    [InlineData("https://www.instagram.com/share/BAX", true)]
    [InlineData("https://m.instagram.com/reel/x", true)]
    [InlineData("https://www.tiktok.com/v/1", false)]
    [InlineData("https://notinstagram.com/p/1", false)]
    public void IsInstagram_OnlyInstagramHosts(string link, bool expected) =>
        Assert.Equal(expected, DraftEndpoints.IsInstagram(link));

    [Fact]
    public void Check_ReportsProblems()
    {
        var on = new DraftReading(Enabled: true);
        Assert.Equal("off", DraftEndpoints.Check([], "text", null, new DraftReading(Enabled: false)));
        Assert.Equal("empty", DraftEndpoints.Check([], " ", null, on));
        Assert.Null(DraftEndpoints.Check([], null, "https://www.instagram.com/p/a", on));
        Assert.Equal("large", DraftEndpoints.Check([], new string('a', DraftEndpoints.MaxTextChars + 1), null, on));
        Assert.Equal("type", DraftEndpoints.Check([FormFile("a.exe", "application/x-msdownload")], null, null, on));
        Assert.Null(DraftEndpoints.Check([FormFile("a.jpg", "image/jpeg")], null, null, on));
    }

    [Theory]
    [InlineData("no_caption", "Draft.Error.NoCaption")]
    [InlineData("no_caption_instagram", "Draft.Error.NoCaptionInstagram")]
    [InlineData("not_recipe", "Draft.Error.NotRecipe")]
    [InlineData("llm_off", "Draft.Error.Off")]
    [InlineData("llm_failed", "Draft.Error.Failed")]
    [InlineData("too_large", "Draft.Error.TooLarge")]
    [InlineData("unsupported_file", "Draft.Error.FileType")]
    [InlineData("invalid_draft", "Draft.Error.Invalid")]
    public void DraftErrorCodes_BecomeMessages(string code, string key) =>
        Assert.Equal(key, RecipeImportHelper.ParseErrorCode($"Error-Code: {code}\n")?.Key);

    private static FormFile FormFile(string name, string type) =>
        new(Stream.Null, 0, 1, "files", name) { Headers = new HeaderDictionary(), ContentType = type };
}
