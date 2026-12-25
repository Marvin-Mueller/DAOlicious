using System.Text.Json.Nodes;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Import;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>
/// The draft check page: correcting the measuring convention of a translated recipe
/// (draft_units), a link as the source of an own recipe, and open drafts named on the recipe list.
/// </summary>
public sealed class DraftSourceAndUnitsTests : IDisposable
{
    private readonly RecipeListEndpointTests _host = new();

    public DraftSourceAndUnitsTests()
    {
        _host.Setup(new RecipeDetail(
            "risotto", "Risotto", "https://example.org/risotto", Verdict.Green, false,
            [new("200 g Reis", "reis", 200, "g", "Defining")], [], ["Kochen."]));
    }

    /// <inheritdoc/>
    public void Dispose() => _host.Dispose();

    private DraftStore Drafts => _host.Services.GetRequiredService<DraftStore>();

    private async Task<string> ReadDraftAsync(Action<JsonObject> change)
    {
        var id = Drafts.CreateBlank();
        var file = Drafts.DraftFileOf(id);
        var json = JsonNode.Parse(await File.ReadAllTextAsync(file))!.AsObject();
        json["blank"] = false;
        json["title"] = "Ei-Nudeln";
        json["ingredients"] = new JsonArray("75 g Champignons");
        json["source_kind"] = "photo";
        change(json);
        await File.WriteAllTextAsync(file, json.ToJsonString());
        return id;
    }

    private Task<string> PageAsync(string path) => _host.Client.GetStringAsync(new Uri(path, UriKind.Relative));

    [Fact]
    public async Task TranslatedDraft_OffersTheConventionItWasConvertedWith()
    {
        var id = await ReadDraftAsync(json =>
        {
            json["translated_from"] = "en";
            json["unit_origin"] = "uk";
            json["source_ingredients"] = new JsonArray("1 cup mushrooms");
        });

        var page = await PageAsync($"/import/draft/{id}");

        Assert.Contains("Maße aus", page, StringComparison.Ordinal);
        Assert.Contains("<option value=\"uk\" selected", page, StringComparison.Ordinal);
        Assert.Contains("Indien (Cup 240 ml)", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DraftWithoutSourceLines_OffersNoConvention()
    {
        var id = await ReadDraftAsync(json =>
        {
            json["translated_from"] = "en";
            json["unit_origin"] = "uk";
        });

        Assert.Null(Drafts.Read(id)!.UnitOrigin);
        Assert.DoesNotContain("Maße aus", await PageAsync($"/import/draft/{id}"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RequestUnits_WritesOnlyKnownConventions()
    {
        var id = await ReadDraftAsync(_ => { });
        var file = Path.Combine(Drafts.FolderOf(id), "units.txt");

        Assert.False(Drafts.RequestUnits(id, "mars"));
        Assert.False(File.Exists(file));
        Assert.True(Drafts.RequestUnits(id, "jp"));
        Assert.Equal("jp", await File.ReadAllTextAsync(file));
    }

    [Fact]
    public async Task PhotoDraft_OffersALink_APostKeepsItsAddress()
    {
        var photo = await ReadDraftAsync(json => json["source_url"] = "https://www.instagram.com/p/abc/");
        var post = await ReadDraftAsync(json =>
        {
            json["source_kind"] = "social";
            json["source_url"] = "https://www.tiktok.com/@cook/video/1";
        });

        var photoPage = await PageAsync($"/import/draft/{photo}");
        Assert.Contains("Woher stammt es?", photoPage, StringComparison.Ordinal);
        Assert.Contains("value=\"https://www.instagram.com/p/abc/\"", photoPage, StringComparison.Ordinal);
        var postPage = await PageAsync($"/import/draft/{post}");
        Assert.Contains("Aus einem Buch?", postPage, StringComparison.Ordinal);
        Assert.DoesNotContain("id=\"source-link\"", postPage, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("instagram.com/p/abc", "https://instagram.com/p/abc")]
    [InlineData(" https://www.tiktok.com/@a/video/1 ", "https://www.tiktok.com/@a/video/1")]
    [InlineData("", null)]
    [InlineData("nur Text", null)]
    [InlineData("javascript:alert(1)", null)]
    public void SourceUrl_IsAnAbsoluteWebAddress(string typed, string? expected) =>
        Assert.Equal(expected, new RecipeFormInput { SourceLink = typed }.SourceUrl);

    [Fact]
    public void Check_RefusesALinkThatIsNoWebAddress()
    {
        var form = new RecipeFormInput { Title = "Kuchen", Ingredients = "200 g Mehl", SourceLink = "nur Text" };

        Assert.Equal("Source.Error", form.Check(out _)?.Key);
    }

    [Fact]
    public async Task RecipeList_NamesOpenDrafts()
    {
        var id = await ReadDraftAsync(_ => { });
        var list = await PageAsync("/recipes");

        // Other tests may leave drafts in the shared folder: one opens directly, several the import page.
        Assert.Contains("open-drafts-link", list, StringComparison.Ordinal);
        Assert.True(
            list.Contains($"href=\"/import/draft/{id}\"", StringComparison.Ordinal)
            || list.Contains("href=\"/import#drafts-heading\"", StringComparison.Ordinal));
    }
}
