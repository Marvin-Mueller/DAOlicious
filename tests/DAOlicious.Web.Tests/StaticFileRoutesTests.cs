using DAOlicious.Web.Appearance;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;

namespace DAOlicious.Web.Tests;

/// <summary>Only files a browser asks for by name are static assets; the bundles' sources would hold memory for nothing (ADR 0003).</summary>
public sealed class StaticFileRoutesTests : IDisposable
{
    private static readonly string WebRoot = Path.Combine(AppFrameTests.Root, "src", "DAOlicious.Web", "wwwroot");

    private readonly TestDataDir _dir = new("dao-static-");
    private readonly ProfileStore _people;

    public StaticFileRoutesTests()
    {
        _people = new ProfileStore(Path.Combine(_dir, "profiles.json"));
    }

    /// <inheritdoc/>
    public void Dispose() => _dir.Dispose();

    /// <summary>Asks the routes, not the files: in development the app also serves files without a route.</summary>
    [Fact]
    public void EveryFileOutsideTheBundles_HasARoute_TheirSourcesHaveNone()
    {
        using var factory = new ProfileTestFactory(new FakeRecipeQuery(), _people);
        var routes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Select(e => e.RoutePattern.RawText?.TrimStart('/'))
            .ToHashSet(StringComparer.Ordinal);
        using var files = new PhysicalFileProvider(WebRoot);
        var bundled = PageAssets.Styles(files).Concat(PageAssets.Scripts(files)).ToHashSet(StringComparer.Ordinal);

        var routed = Directory.EnumerateFiles(WebRoot, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(WebRoot, f).Replace('\\', '/'))
            .ToLookup(routes.Contains);

        Assert.DoesNotContain(routed[true], bundled.Contains);
        Assert.All(routed[false], f => Assert.Contains(f, bundled));
    }

    [Fact]
    public async Task ImportMap_LeavesOutTheBundledScripts()
    {
        await using var factory = new ProfileTestFactory(new FakeRecipeQuery(), _people);
        using var client = factory.CreateClient();

        var html = await client.GetStringAsync(new Uri("/", UriKind.Relative));

        Assert.Contains("js/pages/scanner.js", html, StringComparison.Ordinal);
        Assert.DoesNotContain("js/cooking.js", html, StringComparison.Ordinal);
    }
}
