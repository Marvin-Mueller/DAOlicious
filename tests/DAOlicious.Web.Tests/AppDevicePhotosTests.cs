using System.Net;
using System.Net.Http.Headers;
using DAOlicious.App.Core;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Api;
using DAOlicious.Web.Household;
using DAOlicious.Web.Recipes;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>Recipe pictures on the device (docs/plans/native-app.md, 18c-4g) against the real server.</summary>
public sealed class AppDevicePhotosTests : IAsyncDisposable
{
    private const string SourcePath = "/recipe-images/r1.jpg";
    private static readonly byte[] SourcePhoto = [0xFF, 0xD8, 0xFF, 1];
    private static readonly byte[] OwnPhoto = [0xFF, 0xD8, 0xFF, 2];

    private readonly string _dir = Directory.CreateTempSubdirectory("dao-devicephotos-").FullName;
    private readonly string _device;
    private readonly FakeRecipeQuery _query = new();
    private readonly Clock _clock = new();
    private readonly DeviceTestServer _factory;
    private readonly DeviceNetwork _network = new();
    private readonly AppApiClient _api;
    private DeviceData _data;

    public AppDevicePhotosTests()
    {
        _device = Directory.CreateDirectory(Path.Combine(_dir, "device")).FullName;
        WriteSource(SourcePhoto);
        AddRecipe("r1", "Suppe", SourcePath);
        AddRecipe("r2", "Salat", image: null);
        _factory = new DeviceTestServer(_dir, _query);
        _api = new AppApiClient(_factory.CreateDefaultClient(_network)) { Token = SignIn("a1") };
        _data = Open();
    }

    private HouseholdStores Home => _factory.Services.GetRequiredService<HouseholdRegistry>().Home;

    private string[] Files => [.. Directory.EnumerateFiles(Path.Combine(_device, "photos")).Select(f => Path.GetFileName(f))];

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        _data.Dispose();
        _network.Dispose();
        await _factory.DisposeAsync();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public async Task APictureSeenOnceShowsWithoutAConnection_AlsoAfterARestart()
    {
        _ = await _data.SyncAsync();
        Assert.Equal([SourcePath, null], Listed());
        Assert.Equal(SourcePhoto, await OpenAsync(SourcePath));

        _network.Offline = true;
        _data.Dispose();
        _data = Open();

        Assert.Equal([SourcePath, null], Listed());
        Assert.Equal(SourcePhoto, await OpenAsync(SourcePath));
    }

    [Fact]
    public async Task APictureThatCannotCome_IsLeftOutUntilTheServerAnswersAgain()
    {
        _ = await _data.SyncAsync();
        var told = 0;
        _data.Photos.Changed += (_, _) => told++;
        _network.Offline = true;

        Assert.Null(await OpenAsync(SourcePath));
        Assert.Null(await OpenAsync(SourcePath));
        Assert.Equal([null, null], Listed());
        Assert.Equal(1, told);

        _network.Offline = false;
        _data.Photos.TryAgain();
        Assert.Equal([SourcePath, null], Listed());
        Assert.Equal(SourcePhoto, await OpenAsync(SourcePath));
    }

    [Fact]
    public async Task APictureTheServerLost_IsLeftOutAlone()
    {
        AddRecipe("r3", "Kuchen", "/recipe-images/weg.jpg");
        _ = await _data.SyncAsync();

        Assert.Null(await OpenAsync("/recipe-images/weg.jpg"));

        Assert.Equal([SourcePath, null, null], Listed());
    }

    [Fact]
    public async Task TheOwnPhotoStandsForTheRecipeAsOnTheWeb()
    {
        var own = AddOwnPhoto("r1");
        Home.Extras.SetCover("r1", own);
        var other = AddOwnPhoto("r2");

        _ = await _data.SyncAsync();

        Assert.Equal([RecipeImage.PhotoPath(own), RecipeImage.PhotoPath(other)], Listed());
        Assert.Equal(OwnPhoto, await OpenAsync(RecipeImage.PhotoPath(own)));
    }

    [Fact]
    public async Task APictureNoRecipeShowsAnyMore_LeavesTheDevice()
    {
        _ = await _data.SyncAsync();
        _ = await OpenAsync(SourcePath);
        _ = Assert.Single(Files);

        Home.Extras.SetDeleted("r1", DateTimeOffset.UtcNow);
        _ = await _data.SyncAsync();

        Assert.Empty(Files);
    }

    [Fact]
    public async Task AProfilePhotoStaysOnTheDevice_AsLongAsThePersonHasIt()
    {
        await using var content = new MemoryStream(OwnPhoto);
        var id = Home.People.GetAll()[0].Id;
        _ = Home.PersonPhotos.Set(Home.People, id, content, OwnPhoto.Length);
        var path = RecipePhotoPaths.OfPerson(Home.People.Find(id)!.Photo)!;

        _ = await _data.SyncAsync();
        Assert.Equal(OwnPhoto, await OpenAsync(path));
        Home.Extras.SetDeleted("r1", DateTimeOffset.UtcNow);
        _ = await _data.SyncAsync();
        _ = Assert.Single(Files);

        Home.PersonPhotos.Remove(Home.People, id);
        Home.Extras.SetDeleted("r1", null);
        _ = await _data.SyncAsync();
        Assert.Empty(Files);
    }

    [Fact]
    public async Task SigningOutDeletesThePictures_AlsoOneStillOnItsWay()
    {
        _ = await _data.SyncAsync();
        _ = await OpenAsync(SourcePath);
        await _data.ForgetAsync();
        Assert.Empty(Files);

        _ = await _data.SyncAsync();
        _network.OnRequest = path =>
        {
            if (path.EndsWith(SourcePath, StringComparison.Ordinal))
            {
                _data.ForgetAsync().GetAwaiter().GetResult();
            }
        };
        Assert.Equal(SourcePhoto, await OpenAsync(SourcePath));
        Assert.Empty(Files);
    }

    [Fact]
    public async Task AnotherAccountsSignInDeletesThePictures()
    {
        _ = await _data.SyncAsync();
        _ = await OpenAsync(SourcePath);

        _api.Token = SignIn("a2");
        _ = await _data.SendAsync();

        Assert.Empty(Files);
    }

    [Fact]
    public async Task AnOldPictureIsLoadedAgain_AndStaysWhileItCannotBe()
    {
        _ = await _data.SyncAsync();
        _ = await OpenAsync(SourcePath);
        byte[] replaced = [0xFF, 0xD8, 0xFF, 9];
        WriteSource(replaced);
        Assert.Equal(SourcePhoto, await OpenAsync(SourcePath));

        _clock.Now += DevicePhotos.Fresh;
        _network.Offline = true;
        Assert.Equal(SourcePhoto, await OpenAsync(SourcePath));
        Assert.Equal([SourcePath, null], Listed());

        _network.Offline = false;
        _data.Photos.TryAgain();
        Assert.Equal(replaced, await OpenAsync(SourcePath));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WithoutADeviceTokenThereIsNoPicture(bool own)
    {
        var address = AppApiContract.Prefix + (own ? RecipeImage.PhotoPath(AddOwnPhoto("r1")) : SourcePath);
        using var http = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(new Uri(address, UriKind.Relative))).StatusCode);

        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _api.Token);
        using var answer = await http.GetAsync(new Uri(address, UriKind.Relative));
        Assert.Equal((HttpStatusCode.OK, "image/jpeg"), (answer.StatusCode, answer.Content.Headers.ContentType?.MediaType));
    }

    [Theory]
    [InlineData("/recipe-images/..%2Fprofiles.json")]
    [InlineData("/recipe-images/.hidden")]
    [InlineData("/recipes/photo/..%2F..%2Fprofiles.json")]
    [InlineData("/recipes/photo/profiles.json")]
    public async Task OnlyPicturesAreServed(string path)
    {
        await File.WriteAllTextAsync(Path.Combine(_dir, "recipe-images", ".hidden"), "x");
        Assert.Null(await _api.PhotoAsync(path));
    }

    [Theory]
    [InlineData("/recipe-images/r1.jpg", "image/jpeg")]
    [InlineData("/recipes/photo/0a.webp", "image/webp")]
    [InlineData("/profile/photo/0a.jpg", "image/jpeg")]
    [InlineData("/profile/person/0a.jpg", null)]
    [InlineData("/recipe-images/../r1.jpg", null)]
    [InlineData("/recipe-images/a/r1.jpg", null)]
    [InlineData("/recipe-images/r1.jpg\n", null)]
    [InlineData("/css/tokens.css", null)]
    public void OnlyPicturePathsAreAnsweredByTheDevice(string path, string? type) =>
        Assert.Equal(type, DevicePhotos.TypeOf(path));

    private DeviceData Open() => new(Path.Combine(_device, "household.db"), _api, _clock);

    private List<string?> Listed() => [.. _data.RecipesFor(_data.Today()!.Party).Select(r => r.ImagePath)];

    private async Task<byte[]?> OpenAsync(string path)
    {
        await using var photo = await _data.Photos.OpenAsync(path);
        if (photo is null)
        {
            return null;
        }

        await using var bytes = new MemoryStream();
        await photo.CopyToAsync(bytes);
        return bytes.ToArray();
    }

    private void WriteSource(byte[] photo) =>
        File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(Path.Combine(_dir, "recipe-images")).FullName, "r1.jpg"), photo);

    private string AddOwnPhoto(string recipeId)
    {
        var folder = Path.Combine(_dir, RecipePhotoStore.FolderName);
        using var content = new MemoryStream(OwnPhoto);
        var (_, name) = new RecipePhotoStore(folder).Save(content, OwnPhoto.Length);
        Home.Extras.AddPhotos(recipeId, [name!]);
        return name!;
    }

    private void AddRecipe(string id, string title, string? image)
    {
        _query.Setup(id, new RecipeDetail(id, title, TestData.ValidUrl, Verdict.Green, HasUnfixableCore: false, [], [], [], ImagePath: image));
        _query.Items.Add(new RecipeListItem(id, title, TestData.ValidUrl, Verdict.Green, false, []));
    }

    private string SignIn(string id)
    {
        var accounts = _factory.Services.GetRequiredService<AccountStore>();
        Assert.True(accounts.TryCreate(new Account { Id = id, Name = id, SecurityStamp = "s1", CreatedAt = DateTimeOffset.UnixEpoch }));
        return accounts.CreateDeviceToken(id, "iPhone")!.Value.Token;
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
