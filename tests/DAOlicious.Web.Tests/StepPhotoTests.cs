using System.Net;
using System.Net.Http.Headers;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>The household's own step pictures in the store (docs/features/step-media.md point 4, wish 41b).</summary>
public sealed class StepPhotoStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-step-photos-" + Guid.NewGuid().ToString("N"));
    private readonly RecipeExtrasStore _extras;

    public StepPhotoStoreTests()
    {
        _extras = new RecipeExtrasStore(Path.Combine(_dir, RecipeExtrasStore.FileName));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void SetStepPhoto_ReplacesTheStepsPicture_AndReturnsTheOldFile()
    {
        Assert.Null(_extras.SetStepPhoto("r", 2, "a.jpg"));
        Assert.Equal("a.jpg", _extras.SetStepPhoto("r", 2, "b.jpg"));

        var extras = _extras.Get("r");
        Assert.Equal("b.jpg", extras.StepPhotoOf(2));
        Assert.Null(extras.StepPhotoOf(1));
        Assert.Equal(1, extras.PhotoCount);
    }

    [Fact]
    public void PhotoCount_CountsRecipePhotosAndStepPhotos()
    {
        _extras.AddPhotos("r", ["p.jpg"]);
        _ = _extras.SetStepPhoto("r", 1, "s.jpg");

        Assert.Equal(2, _extras.Get("r").PhotoCount);
    }

    [Fact]
    public void RemoveStepPhoto_ReturnsTheFile_AndDropsAnEmptyEntry()
    {
        _ = _extras.SetStepPhoto("r", 1, "s.jpg");

        Assert.Equal("s.jpg", _extras.RemoveStepPhoto("r", 1));
        Assert.Null(_extras.RemoveStepPhoto("r", 1));
        Assert.DoesNotContain("r", _extras.GetAll().Keys);
    }

    [Fact]
    public void KeepStepPhotos_MovesPicturesOfRemovedSteps_ToTheRecipesPhotos()
    {
        _ = _extras.SetStepPhoto("r", 1, "one.jpg");
        _ = _extras.SetStepPhoto("r", 3, "three.jpg");

        _extras.KeepStepPhotos("r", 2);

        var extras = _extras.Get("r");
        Assert.Equal("one.jpg", extras.StepPhotoOf(1));
        Assert.Null(extras.StepPhotoOf(3));
        Assert.Equal(["three.jpg"], extras.Photos);
        Assert.Equal(2, extras.PhotoCount);
    }

    [Fact]
    public void KeepStepPhotos_WithAllStepsLeft_ChangesNothing()
    {
        _ = _extras.SetStepPhoto("r", 2, "two.jpg");

        _extras.KeepStepPhotos("r", 2);

        Assert.Null(_extras.Get("r").Photos);
        Assert.Equal("two.jpg", _extras.Get("r").StepPhotoOf(2));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("x", null)]
    [InlineData("3", 3)]
    [InlineData("3:voll", 3)]
    public void Read_TakesTheScreen(string? value, int? screen) =>
        Assert.Equal(screen, StepPhotoEndpoints.Read(value)?.Screen);

    [Fact]
    public void CookingAddress_KeepsVersionAndEscapesTheExtra() =>
        Assert.Equal(
            "/recipe/r%201/kochen?original=1&fassung=original&schrittfoto=2%3Avoll#schritt-2",
            CookingAddress.For("r 1", "1", "original", 2, (StepPhotoEndpoints.Param, "2:voll")));
}

/// <summary>Adding and removing an own step picture in the cooking mode, end to end on the server.</summary>
public sealed class StepPhotoEndpointTests : IDisposable
{
    private readonly RecipeListEndpointTests _host = new();

    public StepPhotoEndpointTests()
    {
        _host.Setup(new RecipeDetail(
            "brot", "Brot", "https://www.example.org/brot", Verdict.Green, false,
            [new("500 g Mehl", "mehl", 500, "g", "Defining")], [], ["Den Teig kneten.", "Backen."])
        {
            StepMedia = [new StepMedia(null, null), new StepMedia("/recipe-images/brot-s2.jpg", null)],
        });
    }

    /// <inheritdoc/>
    public void Dispose() => _host.Dispose();

    private async Task<HttpResponseMessage> Upload(string token, int step, int screen, byte[] bytes)
    {
        using var recipe = new StringContent("brot");
        using var antiforgery = new StringContent(token);
        using var schritt = new StringContent($"{step}");
        using var bildschirm = new StringContent($"{screen}");
        using var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        using var form = new MultipartFormDataContent
        {
            { recipe, "recipeId" },
            { antiforgery, "__RequestVerificationToken" },
            { schritt, "schritt" },
            { bildschirm, "bildschirm" },
            { file, "file", "IMG_1.jpg" },
        };
        return await _host.Client.PostAsync(new Uri(StepPhotoEndpoints.AddPath, UriKind.Relative), form);
    }

    private async Task<string> Cook(string query = "") =>
        WebUtility.HtmlDecode(await _host.Client.GetStringAsync(new Uri($"/recipe/brot/kochen{query}", UriKind.Relative)));

    [Fact]
    public async Task OwnPicture_ReplacesTheSourcePicture_AndRemovingBringsItBack()
    {
        var token = await _host.TokenAsync("/recipe/brot/kochen");

        var resp = await Upload(token, 2, 2, RecipeMediaTests.Jpeg);

        Assert.Equal("/recipe/brot/kochen?schrittfoto=2#schritt-2", resp.Headers.Location?.OriginalString);
        var name = _host.Extras.Get("brot").StepPhotoOf(2);
        Assert.NotNull(name);
        var page = await Cook("?schrittfoto=2");
        Assert.Contains($"<img src=\"/rezept/foto/{name}\"", page, StringComparison.Ordinal);
        Assert.Contains("Euer Foto", page, StringComparison.Ordinal);
        Assert.DoesNotContain("brot-s2.jpg", page, StringComparison.Ordinal);
        Assert.Contains("data-cook-here=\"2\"", page, StringComparison.Ordinal);
        // Step 1 has no picture: it still offers one.
        Assert.Contains("Foto zu diesem Schritt", page, StringComparison.Ordinal);
        Assert.Contains("steps__media", await _host.Client.GetStringAsync(new Uri("/recipe/brot", UriKind.Relative)), StringComparison.Ordinal);

        _ = await _host.PostAsync(StepPhotoEndpoints.RemovePath, token, ("recipeId", "brot"), ("schritt", "2"), ("bildschirm", "2"));

        Assert.Null(_host.Extras.Get("brot").StepPhotoOf(2));
        Assert.Contains("brot-s2.jpg", await Cook(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, (await _host.Client.GetAsync(new Uri($"/rezept/foto/{name}", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task ReplacingAPicture_DeletesTheOldFile()
    {
        var token = await _host.TokenAsync("/recipe/brot/kochen");
        _ = await Upload(token, 1, 1, RecipeMediaTests.Jpeg);
        var first = _host.Extras.Get("brot").StepPhotoOf(1);

        _ = await Upload(token, 1, 1, RecipeMediaTests.Jpeg);

        Assert.NotEqual(first, _host.Extras.Get("brot").StepPhotoOf(1));
        Assert.Equal(HttpStatusCode.NotFound, (await _host.Client.GetAsync(new Uri($"/rezept/foto/{first}", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task FullRecipe_SaysSo_AndHidesTheButton()
    {
        var token = await _host.TokenAsync("/recipe/brot/kochen");
        _host.Extras.AddPhotos("brot", [.. Enumerable.Range(0, RecipePhotoStore.MaxPerRecipe).Select(i => $"{i:x32}.jpg")]);

        var resp = await Upload(token, 1, 1, RecipeMediaTests.Jpeg);

        Assert.Equal("/recipe/brot/kochen?schrittfoto=1%3Avoll#schritt-1", resp.Headers.Location?.OriginalString);
        Assert.Null(_host.Extras.Get("brot").StepPhotoOf(1));
        var page = await Cook("?schrittfoto=1%3Avoll");
        Assert.Contains("role=\"alert\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Foto zu diesem Schritt", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WrongFile_IsRefused_WithAMessage()
    {
        var token = await _host.TokenAsync("/recipe/brot/kochen");

        var resp = await Upload(token, 1, 1, [1, 2, 3, 4]);

        Assert.Equal("/recipe/brot/kochen?schrittfoto=1%3Atyp#schritt-1", resp.Headers.Location?.OriginalString);
        Assert.Null(_host.Extras.Get("brot").StepPhotoOf(1));
    }

    [Fact]
    public async Task StepOutsideTheRecipe_IsIgnored()
    {
        var token = await _host.TokenAsync("/recipe/brot/kochen");

        var resp = await Upload(token, 3, 1, RecipeMediaTests.Jpeg);

        Assert.Equal("/", resp.Headers.Location?.OriginalString);
        Assert.Null(_host.Extras.Get("brot").StepPhotos);
    }
}
