using System.Text.RegularExpressions;
using DAOlicious.Web.Appearance;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>Every page loads one script that holds all of wwwroot/js; page-only scripts load on demand (ADR 0023).</summary>
public sealed partial class ScriptBundleTests : IAsyncDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-scripts-" + Guid.NewGuid().ToString("N"));
    private readonly ProfileTestFactory _factory;

    public ScriptBundleTests()
    {
        _factory = new ProfileTestFactory(new FakeRecipeQuery(), new ProfileStore(Path.Combine(_dir, "profiles.json")));
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void Join_RunsEachScriptOnItsOwn_SoOneFailureStopsNoOther()
    {
        var text = ScriptBundle.Join([("js/app.js", "\uFEFFa(); // last"), ("js/tour.js", "b();\n")]);

        Assert.Equal(
            "/* js/app.js */\ntry {\na(); // last\n} catch (e) { setTimeout(() => { throw e; }); }\n" +
            "/* js/tour.js */\ntry {\nb();\n} catch (e) { setTimeout(() => { throw e; }); }\n",
            text);
    }

    [Fact]
    public async Task Page_LoadsBlazorThenTheBundle_WhichHoldsTheSharedScriptsOnly()
    {
        using var client = _factory.CreateClient();
        var html = await client.GetStringAsync(new Uri("/", UriKind.Relative));

        var sources = ScriptSource().Matches(html).Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(2, sources.Count);
        Assert.StartsWith("_framework/blazor.web", sources[0], StringComparison.Ordinal);
        Assert.Matches("^js/bundle\\.[0-9a-f]{12}\\.js$", sources[1]);

        using var response = await client.GetAsync(new Uri("/" + sources[1], UriKind.Relative));
        Assert.Equal("text/javascript", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("immutable", response.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        var js = await response.Content.ReadAsStringAsync();
        Assert.StartsWith("/* js/app.js */", js, StringComparison.Ordinal);
        Assert.Contains("/* js/offline.js */", js, StringComparison.Ordinal);
        Assert.Contains("/* js/print.js */", js, StringComparison.Ordinal);
        Assert.DoesNotContain("/* js/pages/", js, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ShoppingPage_NamesTheScannerScript_AndItIsServed()
    {
        using var client = _factory.CreateClient();
        var html = await client.GetStringAsync(new Uri("/shopping", UriKind.Relative));

        var source = PageScript().Match(html).Groups[1].Value;

        Assert.StartsWith("js/pages/scanner", source, StringComparison.Ordinal);
        using var response = await client.GetAsync(new Uri("/" + source, UriKind.Relative));
        Assert.True(response.IsSuccessStatusCode);
    }

    [GeneratedRegex("<script src=\"([^\"]+)\"")]
    private static partial Regex ScriptSource();

    [GeneratedRegex("data-page-script=\"([^\"]+)\"")]
    private static partial Regex PageScript();
}
