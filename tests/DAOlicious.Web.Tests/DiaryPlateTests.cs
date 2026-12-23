using System.Net;
using System.Net.Http.Headers;
using DAOlicious.Data;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Import;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>"Foto vom Teller" and today's cooked dishes in the meal sheet (docs/features/plate-photo.md).</summary>
public sealed partial class DiaryEndpointTests
{
    private WebApplicationFactory<Program> WithPhotos(FakeRecipeImporter importer) => _factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
    {
        _ = s.RemoveAll<DraftReading>().AddSingleton(new DraftReading(true));
        _ = s.RemoveAll<DraftStore>().AddSingleton(new DraftStore(Path.Combine(_dir, "drafts"), TimeProvider.System));
        _ = s.RemoveAll<IRecipeImporter>().AddSingleton<IRecipeImporter>(importer);
    }));

    private static async Task<HttpResponseMessage> UploadAsync(HttpClient client, string token, string fileName, string contentType, string from = "")
    {
        using var antiforgery = new StringContent(token);
        using var person = new StringContent(ProfileStore.DefaultId);
        using var origin = new StringContent(from);
        using var file = new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3]);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        using var form = new MultipartFormDataContent
        {
            { antiforgery, "__RequestVerificationToken" },
            { person, "personId" },
            { origin, PlateEndpoints.FromParam },
            { file, "file", fileName },
        };
        return await client.PostAsync(new Uri(PlateEndpoints.Path, UriKind.Relative), form);
    }

    private static async Task<string> TokenOfAsync(HttpClient client) =>
        TokenPattern().Match(await client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative))).Groups[1].Value;

    [Fact]
    public async Task MealSheet_OffersTodaysPlannedAndCookedDishes()
    {
        var today = _factory.Services.GetRequiredService<AudienceResolver>().Today();
        _ = _factory.Services.GetRequiredService<MealPlanStore>().Add(today, MealSlot.Dinner, "pasta", "Pasta mit Zucchini", "", today);
        _ = _factory.Services.GetRequiredService<RecipeExtrasStore>().SetRating("shak", ProfileStore.DefaultId, 4, today);

        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));

        Assert.Contains("Heute geplant oder gekocht", page, StringComparison.Ordinal);
        var pasta = page.IndexOf("value=\"pasta\"", StringComparison.Ordinal);
        var shak = page.IndexOf("value=\"shak\"", StringComparison.Ordinal);
        Assert.True(pasta > 0 && shak > pasta, "planned first, then cooked");
        Assert.DoesNotContain("Foto vom Teller", page, StringComparison.Ordinal); // no Claude key
    }

    [Fact]
    public async Task PlatePhoto_IsStoredWithTheCandidates_AndTheSheetWaitsThenOffersThem()
    {
        var today = _factory.Services.GetRequiredService<AudienceResolver>().Today();
        _ = _factory.Services.GetRequiredService<MealPlanStore>().Add(today, MealSlot.Dinner, "shak", "Shakshuka", "", today);
        var importer = new FakeRecipeImporter();
        await using var app = WithPhotos(importer);
        using var client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var page = await client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));
        Assert.Contains("Foto vom Teller", page, StringComparison.Ordinal);

        var resp = await UploadAsync(client, await TokenOfAsync(client), "teller.jpg", "image/jpeg");

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        var location = resp.Headers.Location!.OriginalString;
        Assert.StartsWith($"/diary?person={ProfileStore.DefaultId}&plate=", location, StringComparison.Ordinal);
        var id = location.Split("plate=")[1].Split('&')[0];
        var drafts = app.Services.GetRequiredService<DraftStore>();
        var sent = await File.ReadAllTextAsync(Path.Combine(drafts.FolderOf(id), "plate-candidates.json"));
        Assert.True(sent.IndexOf("\"shak\"", StringComparison.Ordinal) < sent.IndexOf("\"pasta\"", StringComparison.Ordinal), "planned first");
        Assert.Contains("\"Tomate\"", sent, StringComparison.Ordinal);

        // The job ran with the fake importer (no candidates written): the sheet says what to do instead.
        _ = await app.Services.GetRequiredService<IImportJobScheduler>().WaitForCompletionAsync(
            Guid.Parse(location.Split("job=")[1]), CancellationToken.None);
        page = await client.GetStringAsync(new Uri(location, UriKind.Relative));
        Assert.Contains("data-open", page, StringComparison.Ordinal);
        Assert.Contains("Erkennen hat gerade nicht geklappt.", page, StringComparison.Ordinal);
        Assert.Contains("Nochmals versuchen", page, StringComparison.Ordinal);
        Assert.Contains(drafts.FolderOf(id), importer.DraftCalls);
        Assert.False(Directory.Exists(Path.Combine(drafts.FolderOf(id), "input")), "the photo is gone after the job");

        // Matched: the candidates replace the chips, and picking one logs it and drops the folder.
        await File.WriteAllTextAsync(Path.Combine(drafts.FolderOf(id), "candidates.json"), """{"v":1,"recipes":["pasta","unknown"]}""");
        page = await client.GetStringAsync(new Uri(location, UriKind.Relative));
        Assert.Contains("Ist es eines davon?", page, StringComparison.Ordinal);
        Assert.Contains("form=\"diary-meal-form\" name=\"recipeId\" value=\"pasta\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("value=\"unknown\"", page, StringComparison.Ordinal);
        Assert.Contains("Keins davon", page, StringComparison.Ordinal);
        Assert.Contains($"name=\"plate\" value=\"{id}\"", page, StringComparison.Ordinal);

        using var meal = new FormUrlEncodedContent([
            new("__RequestVerificationToken", await TokenOfAsync(client)),
            new("personId", ProfileStore.DefaultId), new("recipeId", "pasta"), new("plate", id)]);
        resp = await client.PostAsync(new Uri("/diary/meal", UriKind.Relative), meal);

        Assert.EndsWith("added=mahlzeit", resp.Headers.Location!.OriginalString, StringComparison.Ordinal);
        Assert.Contains(Diary.For(ProfileStore.DefaultId), m => m.RecipeId == "pasta");
        Assert.False(Directory.Exists(drafts.FolderOf(id)));
    }

    [Fact]
    public async Task PlatePhoto_NothingFound_SaysToTypeIt()
    {
        await using var app = WithPhotos(new FakeRecipeImporter());
        var drafts = app.Services.GetRequiredService<DraftStore>();
        await using var photo = new MemoryStream([1]);
        var id = await drafts.CreatePlateAsync(new DraftFile("t.jpg", "image/jpeg", photo), ProfileStore.DefaultId, [], "de", CancellationToken.None);
        await File.WriteAllTextAsync(Path.Combine(drafts.FolderOf(id), "candidates.json"), """{"v":1,"recipes":[]}""");
        using var client = app.CreateClient();

        var page = await client.GetStringAsync(new Uri($"{DiaryEndpoints.PageHref(ProfileStore.DefaultId)}&plate={id}", UriKind.Relative));

        Assert.Contains("Kein eigenes Rezept erkannt.", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Ist es eines davon?", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PlatePhoto_RefusesOtherFiles_AndPostsWithoutToken()
    {
        await using var app = WithPhotos(new FakeRecipeImporter());
        using var client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var resp = await UploadAsync(client, await TokenOfAsync(client), "beleg.pdf", "application/pdf");
        Assert.EndsWith("plate-problem=type", resp.Headers.Location!.OriginalString, StringComparison.Ordinal);
        var page = await client.GetStringAsync(new Uri(resp.Headers.Location!.OriginalString, UriKind.Relative));
        Assert.Contains("Das geht nur mit einem Foto", page, StringComparison.Ordinal);

        resp = await UploadAsync(client, "", "teller.jpg", "image/jpeg");
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [Fact]
    public async Task PlatePhoto_WithoutAKey_IsRefused()
    {
        var resp = await UploadAsync(_client, await TokenOfAsync(_client), "teller.jpg", "image/jpeg");

        Assert.Equal(DiaryEndpoints.PagePath, resp.Headers.Location?.OriginalString);
    }
}
