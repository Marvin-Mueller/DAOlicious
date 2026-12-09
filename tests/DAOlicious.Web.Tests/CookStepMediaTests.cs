using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>Pictures per step (docs/features/step-media.md, wish 41b): shown in the cooking mode, marked on the recipe page.</summary>
public sealed class CookStepMediaTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-step-media-" + Guid.NewGuid().ToString("N"));
    private readonly FakeRecipeQuery _query = new();
    private readonly ProfileTestFactory _factory;

    private const string LongStep =
        "Die Zwiebeln schälen und in feine Würfel schneiden, dabei die Wurzel stehen lassen, damit nichts zerfällt. "
        + "Die Sahne in einem kleinen Topf langsam erhitzen und 5 Minuten leicht köcheln lassen, bis sie etwas eindickt.";

    public CookStepMediaTests()
    {
        _query.Setup(TestData.ValidId, TestData.MakeDetail(TestData.ValidId, Verdict.Green) with
        {
            SourceUrl = "https://www.example.org/rezept/brot",
            Instructions = ["Den Teig kneten.", LongStep],
            StepMedia =
            [
                new StepMedia(null, "https://video.example.org/kneten"),
                new StepMedia("/recipe-images/brot-s2.jpg", null),
            ],
        });
        _factory = new ProfileTestFactory(_query, new ProfileStore(Path.Combine(_dir, "profiles.json")));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _factory.Dispose();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private async Task<string> Get(string path)
    {
        using var client = _factory.CreateClient();
        return WebUtility.HtmlDecode(await client.GetStringAsync(new Uri(path, UriKind.Relative)));
    }

    private static string Screen(string html, int n)
    {
        var start = html.IndexOf($"id=\"schritt-{n}\"", StringComparison.Ordinal);
        var end = html.IndexOf($"id=\"schritt-{n + 1}\"", start, StringComparison.Ordinal);
        return end < 0 ? html[start..] : html[start..end];
    }

    [Fact]
    public async Task CookingMode_ShowsThePictureOnTheLastPartOfItsStep()
    {
        var html = await Get($"/recipe/{TestData.ValidId}/kochen");

        // Screen 1 = step 1, screens 2 and 3 = the two parts of the long step 2.
        Assert.DoesNotContain("brot-s2.jpg", Screen(html, 2), StringComparison.Ordinal);
        var last = Screen(html, 3);
        Assert.Contains("<img src=\"/recipe-images/brot-s2.jpg\"", last, StringComparison.Ordinal);
        Assert.Contains("alt=\"So sieht Schritt 2 aus\"", last, StringComparison.Ordinal);
        Assert.Contains("Bild: example.org", last, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CookingMode_LinksTheVideo_WithoutEmbeddingIt()
    {
        var html = await Get($"/recipe/{TestData.ValidId}/kochen");

        var first = Screen(html, 1);
        Assert.Contains("href=\"https://video.example.org/kneten\"", first, StringComparison.Ordinal);
        Assert.Contains("Video zum Schritt", first, StringComparison.Ordinal);
        Assert.DoesNotContain("<iframe", first, StringComparison.Ordinal);
        Assert.DoesNotContain("<img", first, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RecipePage_MarksStepsWithMedia_WithoutShowingThem()
    {
        var html = await Get($"/recipe/{TestData.ValidId}");

        Assert.Equal(2, html.Split("class=\"steps__media\"").Length - 1);
        Assert.DoesNotContain("brot-s2.jpg", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RecipeWithoutMedia_ShowsNoMark()
    {
        _query.Setup(TestData.ValidId, TestData.MakeDetail(TestData.ValidId, Verdict.Green) with { Instructions = ["Kneten."] });

        Assert.DoesNotContain("steps__media", await Get($"/recipe/{TestData.ValidId}"), StringComparison.Ordinal);
        Assert.DoesNotContain("cook-step__media", await Get($"/recipe/{TestData.ValidId}/kochen"), StringComparison.Ordinal);
    }
}
