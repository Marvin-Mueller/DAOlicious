using System.Net;
using System.Text.RegularExpressions;
using DAOlicious.Data;
using DAOlicious.Web.Import;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Security;
using DAOlicious.Web.Shopping;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>Unit tests for the shared link and the page Bring! imports.</summary>
public sealed class ShoppingShareUnitTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-share-" + Guid.NewGuid().ToString("N"));
    private readonly ShoppingShareStore _store;

    public ShoppingShareUnitTests()
    {
        _store = new ShoppingShareStore(Path.Combine(_dir, "shopping-share.json"), TimeProvider.System);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private static ShoppingLine Line(string name, string qty = "", bool done = false) =>
        new(ShoppingList.KeyOf(name), name, qty, [], [], false, [], done);

    [Fact]
    public void NoLink_ByDefault_AndNothingIsValid()
    {
        Assert.Null(_store.Current());
        Assert.False(_store.IsValid("anything"));
        Assert.False(_store.IsValid(null));
    }

    [Fact]
    public void Ensure_IsStable_AndRevokeKillsTheOldToken()
    {
        var first = _store.Ensure();

        Assert.Equal(first.Token, _store.Ensure().Token);
        Assert.Equal(first.Token, new ShoppingShareStore(_store.FilePath, TimeProvider.System).Current()?.Token);
        Assert.True(first.Token.Length >= 32);
        Assert.True(_store.IsValid(first.Token));
        Assert.False(_store.IsValid(first.Token[..^1]));

        _store.Revoke();
        Assert.Null(_store.Current());
        Assert.False(_store.IsValid(first.Token));

        var second = _store.Ensure();
        Assert.NotEqual(first.Token, second.Token);
        Assert.False(_store.IsValid(first.Token));
    }

    [Fact]
    public void PreparedLink_OpensNothing_UntilActivated_AndRevokeDropsIt()
    {
        var prepared = _store.Prepare("en");

        Assert.Equal(prepared.Token, _store.Prepare().Token);
        Assert.Null(_store.Current());
        Assert.False(_store.IsValid(prepared.Token));

        var active = _store.Activate();
        Assert.Equal(prepared.Token, active.Token);
        Assert.Equal("en", active.Language);
        Assert.True(_store.IsValid(prepared.Token));

        _store.Revoke();
        Assert.NotEqual(prepared.Token, _store.Prepare().Token);
        Assert.False(_store.IsValid(prepared.Token));
    }

    [Fact]
    public void Ingredients_OnlyOpenLines_AmountFirst()
    {
        var items = ShoppingSharePage.Ingredients([Line("Hafermilch", "200 ml"), Line("Brot"), Line("Salz", done: true)]);

        Assert.Equal(["200 ml Hafermilch", "Brot"], items);
    }

    [Fact]
    public void Html_HasRecipeSchema_AndEncodesText()
    {
        var html = ShoppingSharePage.Html("Einkaufsliste", "de", ["200 ml Hafermilch", "<script>x</script>"]);

        Assert.Contains("\"@type\":\"Recipe\"", html, StringComparison.Ordinal);
        Assert.Contains("\"recipeIngredient\":[\"200 ml Hafermilch\"", html, StringComparison.Ordinal);
        Assert.Contains("itemtype=\"https://schema.org/Recipe\"", html, StringComparison.Ordinal);
        Assert.Equal(2, html.Split("itemprop=\"recipeIngredient\"").Length - 1);
        Assert.DoesNotContain("itemprop=\"ingredients\"", html, StringComparison.Ordinal);
        Assert.Contains("noindex", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>x", html, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;x", html, StringComparison.Ordinal);
    }

    [Fact]
    public void BringUrl_EncodesThePublicUrl()
    {
        var url = ShoppingSharePage.BringUrl(new Uri("https://daolicious.fly.dev/teilen/einkauf/abc")).AbsoluteUri;

        Assert.Equal(
            "https://api.getbring.com/rest/bringrecipes/deeplink?url=https%3A%2F%2Fdaolicious.fly.dev%2Fteilen%2Feinkauf%2Fabc&source=web",
            url);
    }

    [Fact]
    public void PublicUrl_FollowsTheProxyScheme()
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Scheme = "http";
        ctx.Request.Host = new HostString("daolicious.fly.dev");
        ctx.Request.Headers["X-Forwarded-Proto"] = "https";

        Assert.Equal("https://daolicious.fly.dev/teilen/einkauf/t1", ShoppingSharePage.PublicUrl(ctx.Request, "t1").AbsoluteUri);

        ctx.Request.Headers["X-Forwarded-Proto"] = "HTTPS";
        Assert.Equal("https", ShoppingSharePage.PublicUrl(ctx.Request, "t1").Scheme);

        ctx.Request.Headers["X-Forwarded-Proto"] = "javascript";
        Assert.Equal("http", ShoppingSharePage.PublicUrl(ctx.Request, "t1").Scheme);
    }

    [Fact]
    public void Ensure_KeepsTheToken_WhenTheLanguageChanges()
    {
        var first = _store.Ensure("en");
        Assert.Equal("en", first.Language);

        var second = _store.Ensure("es");

        Assert.Equal(first.Token, second.Token);
        Assert.Equal("es", _store.Current()!.Language);
        Assert.Equal("es", _store.Ensure().Language);
    }

    [Fact]
    public async Task SitePassword_LetsOnlyTheSharePathThrough()
    {
        Assert.True(SitePasswordMiddleware.IsPublicShare(ShoppingSharePage.PathFor("abc")));
        Assert.False(SitePasswordMiddleware.IsPublicShare("/einkauf"));
        Assert.False(SitePasswordMiddleware.IsPublicShare("/teilen"));

        var called = false;
        var middleware = new SitePasswordMiddleware(
            _ =>
            {
                called = true;
                return Task.CompletedTask;
            },
            new SitePasswordOptions { User = "dao", Password = "geheim" },
            new LoginThrottle(TimeProvider.System),
            new DAOlicious.Web.Accounts.AccountStore(Path.Combine(_dir, "accounts.json"), TimeProvider.System));
        var ctx = new DefaultHttpContext();
        ctx.Request.Path = ShoppingSharePage.PathFor("abc");

        await middleware.InvokeAsync(ctx);

        Assert.True(called);
    }
}

/// <summary>Integration tests: turning the link on and off, the public page behind the token.</summary>
public sealed partial class ShoppingShareEndpointsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-share-int-" + Guid.NewGuid().ToString("N"));
    private readonly ShoppingListStore _list;
    private readonly ShoppingShareStore _share;
    private readonly ShareFactory _factory;
    private readonly HttpClient _client;

    public ShoppingShareEndpointsTests()
    {
        _list = new ShoppingListStore(Path.Combine(_dir, "shopping-list.json"));
        _share = new ShoppingShareStore(Path.Combine(_dir, "shopping-share.json"), TimeProvider.System);
        _factory = new ShareFactory(_dir, _list, _share);
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial Regex TokenPattern();

    private async Task<HttpResponseMessage> PostAsync(string action)
    {
        var html = await _client.GetStringAsync(new Uri("/einkauf", UriKind.Relative));
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = TokenPattern().Match(html).Groups[1].Value,
        });
        return await _client.PostAsync(new Uri(action, UriKind.Relative), form);
    }

    [Fact]
    public async Task CreateLink_ShowsBringButton_AndPublicPageListsOpenItems()
    {
        _ = _list.AddOwn("Brot");
        _ = _list.AddOwn("Salz");
        _list.Toggle(ShoppingList.KeyOf("Salz"));
        var before = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/einkauf", UriKind.Relative)));
        Assert.Contains("In Bring! öffnen", before, StringComparison.Ordinal);
        Assert.DoesNotContain("Link beenden", before, StringComparison.Ordinal);

        // The button already points at Bring! (plain GET in a new tab) with a prepared link
        // that opens nothing yet; showing the page again reuses it.
        var token = _share.Prepare().Token;
        Assert.Contains("api.getbring.com/rest/bringrecipes/deeplink?url=", before, StringComparison.Ordinal);
        Assert.Contains(Uri.EscapeDataString(token), before, StringComparison.Ordinal);
        Assert.Null(_share.Current());
        var pending = await _client.GetAsync(new Uri(ShoppingSharePage.PathFor(token), UriKind.Relative));
        Assert.Equal(HttpStatusCode.NotFound, pending.StatusCode);

        // The same tap posts from the app (its cookies) and turns the link on.
        var resp = await PostAsync(ShoppingShareEndpoints.BringPath);

        Assert.Equal(HttpStatusCode.NoContent, resp.StatusCode);
        Assert.Equal(token, _share.Current()!.Token);
        _ = await PostAsync(ShoppingShareEndpoints.BringPath);
        Assert.Equal(token, _share.Current()!.Token);
        var after = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/einkauf", UriKind.Relative)));
        Assert.Contains("Link beenden", after, StringComparison.Ordinal);

        var shared = await _client.GetAsync(new Uri(ShoppingSharePage.PathFor(token), UriKind.Relative));
        var html = await shared.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, shared.StatusCode);
        Assert.Contains("\"recipeIngredient\":[\"Brot\"]", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Salz", html, StringComparison.Ordinal);
        Assert.Equal("no-store", shared.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task ShareButton_OpensOneSheet_ThatReopensAfterEndingTheLink()
    {
        var empty = await _client.GetStringAsync(new Uri("/einkauf", UriKind.Relative));
        Assert.DoesNotContain("popovertarget=\"share\"", empty, StringComparison.Ordinal);

        _ = _list.AddOwn("Brot");
        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/einkauf", UriKind.Relative)));
        Assert.Contains("popovertarget=\"share\"", page, StringComparison.Ordinal);
        Assert.Contains("data-share-from=\"shop-text\"", page, StringComparison.Ordinal);
        Assert.Contains("Mit App teilen", page, StringComparison.Ordinal);
        Assert.Contains("Text kopieren", page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-open", page, StringComparison.Ordinal);

        Assert.Contains($"data-after=\"{ShoppingShareEndpoints.ShareSheetPath}\"", page, StringComparison.Ordinal);
        _ = _share.Ensure();
        var resp = await PostAsync("/einkauf/link-beenden");

        Assert.Equal("/einkauf?teilen=1", resp.Headers.Location?.OriginalString);
        var reopened = await _client.GetStringAsync(new Uri("/einkauf?teilen=1", UriKind.Relative));
        Assert.Contains("data-open", reopened, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WrongOrRevokedToken_IsNotFound()
    {
        _ = _list.AddOwn("Brot");
        var token = _share.Ensure().Token;

        var wrong = await _client.GetAsync(new Uri(ShoppingSharePage.PathFor("falsch"), UriKind.Relative));
        Assert.Equal(HttpStatusCode.NotFound, wrong.StatusCode);

        var resp = await PostAsync("/einkauf/link-beenden");
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);

        var revoked = await _client.GetAsync(new Uri(ShoppingSharePage.PathFor(token), UriKind.Relative));
        Assert.Equal(HttpStatusCode.NotFound, revoked.StatusCode);
    }

    [Fact]
    public async Task RevokeButton_StaysWhenNothingIsLeftToBuy()
    {
        _ = _list.AddOwn("Brot");
        var token = _share.Ensure().Token;
        _list.Clear();

        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/einkauf", UriKind.Relative)));
        Assert.Contains("Link beenden", page, StringComparison.Ordinal);
        Assert.DoesNotContain("In Bring! öffnen", page, StringComparison.Ordinal);

        _ = await PostAsync("/einkauf/link-beenden");

        Assert.Null(_share.Current());
        var revoked = await _client.GetAsync(new Uri(ShoppingSharePage.PathFor(token), UriKind.Relative));
        Assert.Equal(HttpStatusCode.NotFound, revoked.StatusCode);
    }

    [Theory]
    [InlineData("/teilen/einkauf/falsch")]
    [InlineData("/teilen/einkauf/falsch/mehr")]
    [InlineData("/teilen/einkauf")]
    public async Task ShareErrors_AreBare_WithoutTheAppShell(string path)
    {
        var resp = await _client.GetAsync(new Uri(path, UriKind.Relative));
        var body = await resp.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
        Assert.DoesNotContain("<nav", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<html", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PublicPage_UsesTheLanguageOfTheLink_NotOfTheFetcher()
    {
        _ = _list.AddOwn("Brot");
        var token = _share.Ensure("en").Token;
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(ShoppingSharePage.PathFor(token), UriKind.Relative));
        request.Headers.AcceptLanguage.ParseAdd("es");

        var html = await (await _client.SendAsync(request)).Content.ReadAsStringAsync();

        Assert.Contains("<html lang=\"en\"", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/einkauf/bring")]
    [InlineData("/einkauf/link-beenden")]
    public async Task Posts_WithoutAntiforgeryToken_AreRejected(string action)
    {
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>());

        var resp = await _client.PostAsync(new Uri(action, UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        Assert.Null(_share.Current());
    }

    private sealed class ShareFactory(string dir, ShoppingListStore list, ShoppingShareStore share)
        : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            _ = builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?> { ["Daolicious:DbPath"] = ":memory:" }));

            _ = builder.ConfigureServices(services =>
            {
                _ = services.RemoveAll<IRecipeQuery>();
                _ = services.RemoveAll<IRecipeImporter>();
                _ = services.RemoveAll<ProfileStore>();
                _ = services.RemoveAll<GroupStore>();
                _ = services.RemoveAll<ShoppingListStore>();
                _ = services.RemoveAll<ShoppingShareStore>();
                _ = services.AddSingleton<IRecipeQuery>(new FakeRecipeQuery());
                _ = services.AddSingleton(new ProfileStore(Path.Combine(dir, "profiles.json")));
                _ = services.AddSingleton(new GroupStore(Path.Combine(dir, "groups.json")));
                _ = services.AddSingleton(list);
                _ = services.AddSingleton(share);
                _ = services.AddScoped<IRecipeImporter>(_ => new FakeRecipeImporter());
            });
        }
    }
}
