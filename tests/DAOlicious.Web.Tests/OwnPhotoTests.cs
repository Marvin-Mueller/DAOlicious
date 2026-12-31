using System.Net.Http.Headers;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>Which picture stands for a recipe and the viewer's order (docs/features/own-photos.md).</summary>
public sealed class RecipeImageTests
{
    [Fact]
    public void SourcePicture_Wins_UntilAnOwnPhotoIsChosen()
    {
        var extras = new RecipeExtras("r", Photos: ["a.jpg", "b.jpg"]);

        Assert.Equal("/recipe-images/r.jpg", RecipeImage.For("/recipe-images/r.jpg", extras));
        Assert.Equal("/recipes/photo/b.jpg", RecipeImage.For("/recipe-images/r.jpg", extras with { Cover = "b.jpg" }));
    }

    [Fact]
    public void WithoutASourcePicture_TheFirstOwnPhotoStandsIn()
    {
        Assert.Equal("/recipes/photo/a.jpg", RecipeImage.For(null, new RecipeExtras("r", Photos: ["a.jpg", "b.jpg"])));
        Assert.Null(RecipeImage.For("", new RecipeExtras("r")));
    }

    [Fact]
    public void ACoverThatIsGone_IsIgnored()
    {
        var extras = new RecipeExtras("r", Photos: ["a.jpg"], Cover: "gone.jpg");

        Assert.Equal("/recipe-images/r.jpg", RecipeImage.For("/recipe-images/r.jpg", extras));
    }

    [Fact]
    public void Gallery_ShownPhotoFirst_ThenRecipePhotos_ThenStepsByNumber()
    {
        var extras = new RecipeExtras("r", Photos: ["a.jpg", "b.jpg"], StepPhotos: [new(3, "s3.jpg"), new(1, "s1.jpg")], Cover: "b.jpg");

        var items = RecipeGalleryItems.For("/recipe-images/r.jpg", extras);

        Assert.Equal(["b.jpg", "a.jpg", "s1.jpg", "s3.jpg"], items.Select(i => i.Photo));
        Assert.True(items[0].Shown);
        Assert.Equal(3, RecipeGalleryItems.IndexOfStep(items, 3));
        Assert.Null(RecipeGalleryItems.IndexOfStep(items, 2));
    }
}

/// <summary>The recipe picture in the store and through the recipe page's posts.</summary>
public sealed class OwnPhotoEndpointTests : IDisposable
{
    private readonly RecipeListEndpointTests _host = new();

    /// <inheritdoc/>
    public void Dispose() => _host.Dispose();

    [Fact]
    public void SetCover_OnlyTakesOwnPhotos_AndRemovingThePhotoClearsIt()
    {
        _host.Extras.AddPhotos("gratin", ["a.jpg"]);

        _host.Extras.SetCover("gratin", "other.jpg");
        Assert.Null(_host.Extras.Get("gratin").Cover);

        _host.Extras.SetCover("gratin", "a.jpg");
        Assert.Equal("a.jpg", _host.Extras.Get("gratin").Cover);

        Assert.True(_host.Extras.RemovePhoto("gratin", "a.jpg"));
        Assert.Null(_host.Extras.Get("gratin").Cover);
    }

    [Fact]
    public async Task DishPhoto_BecomesTheRecipePicture_InTheListToo()
    {
        var token = await _host.TokenAsync("/recipe/gratin");

        var resp = await Upload(token, "gratin", ("titelbild", "1"));

        Assert.Equal("/recipe/gratin", resp.Headers.Location?.OriginalString);
        var extras = _host.Extras.Get("gratin");
        var name = Assert.Single(extras.Photos ?? []);
        Assert.Equal(name, extras.Cover);
        Assert.Contains($"/recipes/photo/{name}", await _host.Client.GetStringAsync(new Uri("/recipes", UriKind.Relative)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PhotoForAStep_FromTheRecipePage_IsTheStepsPicture()
    {
        _host.Setup(new RecipeDetail(
            "brot", "Brot", "https://www.example.org/brot", Verdict.Green, false,
            [new("500 g Mehl", "mehl", 500, "g", "Defining")], [], ["Den Teig kneten.", "Backen."]));
        var token = await _host.TokenAsync("/recipe/brot");

        var resp = await Upload(token, "brot", ("schritt", "1"));

        Assert.Equal("/recipe/brot?media=photo#fotos", resp.Headers.Location?.OriginalString);
        var extras = _host.Extras.Get("brot");
        Assert.Empty(extras.Photos ?? []);
        var step = extras.StepPhotoOf(1);
        Assert.NotNull(step);

        _ = await _host.PostAsync("/recipes/photo/delete", token, ("recipeId", "brot"), ("schritt", "1"));
        Assert.Null(_host.Extras.Get("brot").StepPhotoOf(1));
    }

    [Fact]
    public async Task WholeRecipe_InTheAddSheet_SendsAnEmptyStep_AndKeepsARecipePhoto()
    {
        var token = await _host.TokenAsync("/recipe/gratin");

        var resp = await Upload(token, "gratin", ("schritt", ""));

        Assert.Equal("/recipe/gratin?media=photo#fotos", resp.Headers.Location?.OriginalString);
        _ = Assert.Single(_host.Extras.Get("gratin").Photos ?? []);
    }

    [Fact]
    public async Task MakeCover_AndBack()
    {
        var token = await _host.TokenAsync("/recipe/gratin");
        _host.Extras.AddPhotos("gratin", ["0123456789abcdef0123456789abcdef.jpg"]);

        _ = await _host.PostAsync("/recipes/photo/cover", token, ("recipeId", "gratin"), ("photo", "0123456789abcdef0123456789abcdef.jpg"));
        Assert.Equal("0123456789abcdef0123456789abcdef.jpg", _host.Extras.Get("gratin").Cover);

        _ = await _host.PostAsync("/recipes/photo/cover", token, ("recipeId", "gratin"));
        Assert.Null(_host.Extras.Get("gratin").Cover);
    }

    private async Task<HttpResponseMessage> Upload(string token, string recipeId, params (string Name, string Value)[] fields)
    {
        using var recipe = new StringContent(recipeId);
        using var antiforgery = new StringContent(token);
        using var file = new ByteArrayContent(RecipeMediaTests.Jpeg);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        using var form = new MultipartFormDataContent
        {
            { recipe, "recipeId" },
            { antiforgery, PageForm.TokenField },
            { file, "files", "IMG_1234.jpg" },
        };
        var extra = fields.Select(f => (f.Name, Content: new StringContent(f.Value))).ToList();
        foreach (var (name, content) in extra)
        {
            form.Add(content, name);
        }

        return await _host.Client.PostAsync(new Uri("/recipes/photos", UriKind.Relative), form);
    }
}
