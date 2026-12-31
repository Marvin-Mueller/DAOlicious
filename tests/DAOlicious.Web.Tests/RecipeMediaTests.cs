using System.Net;
using System.Net.Http.Headers;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>Own photos (type by content, limits, safe names) and video links.</summary>
public sealed class RecipeMediaTests : IDisposable
{
    internal static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, 0x4A, 0x46, 0x49, 0x46];

    private readonly TestDataDir _dir = new("dao-photos-");

    /// <inheritdoc/>
    public void Dispose() => _dir.Dispose();

    [Fact]
    public void Photo_IsStoredUnderRandomName_AndFoundAgain()
    {
        var store = new RecipePhotoStore(_dir);

        var (result, name) = store.Save(new MemoryStream(Jpeg), Jpeg.Length);

        Assert.Equal(RecipePhotoStore.SaveResult.Saved, result);
        Assert.Matches("^[0-9a-f]{32}\\.jpg$", name);
        Assert.Equal("image/jpeg", store.Find(name)?.ContentType);
        store.Delete(name);
        Assert.Null(store.Find(name));
    }

    [Theory]
    [InlineData("../profiles.json")]
    [InlineData("recipes.db")]
    [InlineData("0123456789abcdef0123456789abcdef.svg")]
    [InlineData(null)]
    public void Find_RefusesForeignNames(string? name) =>
        Assert.Null(new RecipePhotoStore(_dir).Find(name));

    [Fact]
    public void Photo_TypeComesFromContent_NotFromName()
    {
        var html = "<html><script>alert(1)</script>"u8.ToArray();

        Assert.Equal(RecipePhotoStore.SaveResult.WrongType, new RecipePhotoStore(_dir).Save(new MemoryStream(html), html.Length).Result);
    }

    [Fact]
    public void Photo_TooLarge_IsRefused() =>
        Assert.Equal(
            RecipePhotoStore.SaveResult.TooLarge,
            new RecipePhotoStore(_dir).Save(new MemoryStream(Jpeg), RecipePhotoStore.MaxFileBytes + 1).Result);

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=10", "https://www.youtube-nocookie.com/embed/dQw4w9WgXcQ")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ", "https://www.youtube-nocookie.com/embed/dQw4w9WgXcQ")]
    [InlineData("https://m.youtube.com/shorts/dQw4w9WgXcQ", "https://www.youtube-nocookie.com/embed/dQw4w9WgXcQ")]
    [InlineData("https://vimeo.com/76979871", "https://player.vimeo.com/video/76979871?dnt=1")]
    [InlineData("https://www.instagram.com/reel/abc/", null)]
    public void Video_EmbedsOnlyYouTubeAndVimeo(string url, string? embed) =>
        Assert.Equal(embed, RecipeVideo.From(url)?.EmbedUrl);

    [Theory]
    [InlineData("http://youtu.be/dQw4w9WgXcQ")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://user:pw@example.com/v")]
    [InlineData("not a link")]
    public void Video_OnlyPlainHttpsLinks(string url) =>
        Assert.Null(RecipeVideo.From(url));
}

/// <summary>Upload, serving and removal through the endpoints.</summary>
public sealed class RecipeMediaEndpointTests : IDisposable
{
    private readonly RecipeListEndpointTests _host = new();

    /// <inheritdoc/>
    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task Photo_Upload_Serve_AndRemove()
    {
        var token = await _host.TokenAsync("/recipe/gratin");
        using var recipe = new StringContent("gratin");
        using var antiforgery = new StringContent(token);
        using var file = new ByteArrayContent(RecipeMediaTests.Jpeg);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        using var form = new MultipartFormDataContent
        {
            { recipe, "recipeId" },
            { antiforgery, PageForm.TokenField },
            { file, "files", "IMG_1234.jpg" },
        };

        var resp = await _host.Client.PostAsync(new Uri("/recipes/photos", UriKind.Relative), form);

        Assert.Equal("/recipe/gratin?media=photo#fotos", resp.Headers.Location?.OriginalString);
        var name = Assert.Single(_host.Extras.Get("gratin").Photos ?? []);
        var served = await _host.Client.GetAsync(new Uri($"/recipes/photo/{name}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, served.StatusCode);
        Assert.Equal("image/jpeg", served.Content.Headers.ContentType?.MediaType);
        Assert.Contains($"/recipes/photo/{name}", await _host.Client.GetStringAsync(new Uri("/recipe/gratin", UriKind.Relative)), StringComparison.Ordinal);

        _ = await _host.PostAsync("/recipes/photo/delete", token, ("recipeId", "gratin"), ("photo", name));
        Assert.Empty(_host.Extras.Get("gratin").Photos ?? []);
        Assert.Equal(HttpStatusCode.NotFound, (await _host.Client.GetAsync(new Uri($"/recipes/photo/{name}", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task Delete_HidesFromList_OffersUndo_AndRestores()
    {
        var token = await _host.TokenAsync("/recipe/gratin");

        var resp = await _host.PostAsync("/recipes/delete", token, ("recipeId", "gratin"));

        Assert.Equal("/recipes?deleted=gratin", resp.Headers.Location?.OriginalString);
        var list = await _host.Client.GetStringAsync(new Uri("/recipes?deleted=gratin", UriKind.Relative));
        Assert.DoesNotContain("href=\"/recipe/gratin\"", list, StringComparison.Ordinal);
        Assert.Contains("action=\"/recipes/restore\"", list, StringComparison.Ordinal);
        Assert.Contains("Kartoffelgratin", list, StringComparison.Ordinal);

        _ = await _host.PostAsync("/recipes/restore", token, ("recipeId", "gratin"));
        Assert.Contains("href=\"/recipe/gratin\"", await _host.Client.GetStringAsync(new Uri("/recipes", UriKind.Relative)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Video_Add_ShowsPlayer_BadLinkSaysSo()
    {
        var token = await _host.TokenAsync("/recipe/gratin");

        _ = await _host.PostAsync("/recipes/video", token, ("recipeId", "gratin"), ("url", "https://youtu.be/dQw4w9WgXcQ"));
        var bad = await _host.PostAsync("/recipes/video", token, ("recipeId", "gratin"), ("url", "ftp://x"));

        Assert.Equal("/recipe/gratin?media=link#medien", bad.Headers.Location?.OriginalString);
        var page = await _host.Client.GetStringAsync(new Uri("/recipe/gratin?media=link", UriKind.Relative));
        Assert.Contains("youtube-nocookie.com/embed/dQw4w9WgXcQ", page, StringComparison.Ordinal);
        Assert.Contains("https://", page, StringComparison.Ordinal);
        Assert.Contains("role=\"alert\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FirstPhoto_IsThePictureAtTheTop_SoThePageStaysThere()
    {
        var token = await _host.TokenAsync("/recipe/gratin");
        _ = await _host.PostAsync("/recipes/video", token, ("recipeId", "gratin"), ("url", "https://youtu.be/dQw4w9WgXcQ"));
        _host.Extras.AddPhotos("gratin", ["0123456789abcdef0123456789abcdef.jpg"]);

        Assert.DoesNotContain("data-scroll-here", await _host.Client.GetStringAsync(new Uri("/recipe/gratin?media=photo", UriKind.Relative)), StringComparison.Ordinal);
        Assert.Contains("data-scroll-here", await _host.Client.GetStringAsync(new Uri("/recipe/gratin?media=video", UriKind.Relative)), StringComparison.Ordinal);
    }
}
