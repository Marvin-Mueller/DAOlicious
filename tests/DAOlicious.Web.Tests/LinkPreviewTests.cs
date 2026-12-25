using System.Net;
using System.Net.Http.Json;
using DAOlicious.Web.Import;
using DAOlicious.Web.Localization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>What a link leads to, before it is added (ADR 0095).</summary>
public sealed class LinkPreviewTests
{
    private sealed class FakePreview(LinkPreviewResult answer) : ILinkPreview
    {
        public List<string> Asked { get; } = [];

        public Task<LinkPreviewResult> LookAsync(string url, CancellationToken ct)
        {
            Asked.Add(url);
            return Task.FromResult(answer);
        }
    }

    private static async Task<LinkPreviewAnswer> AskAsync(FakePreview preview, string url)
    {
        await using var home = new ImportTestFactory(new FakeRecipeImporter());
        await using var app = home.WithWebHostBuilder(b => b.ConfigureServices(s => _ = s.RemoveAll<ILinkPreview>().AddSingleton<ILinkPreview>(preview)));
        using var client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var answer = await client.PostFormAsync("/import", LinkPreviewEndpoints.Path, [new("url", url)]);
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        return (await answer.Content.ReadFromJsonAsync<LinkPreviewAnswer>())!;
    }

    [Fact]
    public async Task ARecipe_IsNamedWithItsFacts()
    {
        var preview = new FakePreview(new LinkPreviewResult(new LinkPeek("Suppe", "data:image/jpeg;base64,AA", 9, 40), null));
        var answer = await AskAsync(preview, " https://example.com/suppe ");

        Assert.Equal(new LinkPreviewAnswer("Suppe", "data:image/jpeg;base64,AA", "9 Zutaten · 40 Min.", null), answer);
        Assert.Equal(["https://example.com/suppe"], preview.Asked);
    }

    [Fact]
    public async Task APageWithoutARecipe_SaysWhy()
    {
        var answer = await AskAsync(new FakePreview(new LinkPreviewResult(null, new TextRef("Import.Error.NoRecipe"))), "https://example.com/x");
        Assert.Contains("kein Rezept", answer.Refusal, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://www.tiktok.com/v/1", false)]
    [InlineData("https://kuchen/rezept", true)]
    public async Task PostsAndBrokenLinks_AreNeverFetched(string url, bool refused)
    {
        var preview = new FakePreview(LinkPreviewResult.Unknown);
        var answer = await AskAsync(preview, url);
        Assert.Equal(refused, answer.Refusal is not null);
        Assert.Empty(preview.Asked);
    }

    [Fact]
    public void PrintedLine_BecomesARecipe()
    {
        var found = PythonLinkPreview.Parse(ImportOutcome.Success("""Peek: {"title": "S\u00fcppchen", "image": null, "ingredients": 1, "minutes": null}"""));
        Assert.Equal(new LinkPeek("Süppchen", null, 1, null), found.Recipe);
        Assert.Equal("1 Zutat", LinkPreviewEndpoints.Answer(found, new Texts(UiLanguage.German, TextCatalog.Shared)).Facts);
    }

    [Theory]
    [InlineData("Import.Error.NoRecipe", true)]
    [InlineData("Import.Error.Robots", true)]
    [InlineData("Import.Error.Unreachable", false)]
    [InlineData("Import.Error.Timeout", false)]
    public void OnlyALastingReason_KeepsTheLinkFromBeingAdded(string reason, bool refuses) =>
        Assert.Equal(refuses, PythonLinkPreview.Parse(ImportOutcome.Failed(new TextRef(reason, 20))).Refusal is not null);

    [Fact]
    public void UnknownOutput_IsNoAnswer() =>
        Assert.Equal(LinkPreviewResult.Unknown, PythonLinkPreview.Parse(ImportOutcome.Success("Peek: {broken")));
}
