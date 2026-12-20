using System.IO.Compression;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using DAOlicious.Web.Appearance;
using DAOlicious.Web.Profiles;
using Microsoft.Extensions.FileProviders;

namespace DAOlicious.Web.Tests;

/// <summary>Every page loads one stylesheet that holds all of wwwroot/css in load order (ADR 0023).</summary>
public sealed partial class StyleBundleTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-bundle-" + Guid.NewGuid().ToString("N"));
    private readonly ProfileStore _people;

    public StyleBundleTests()
    {
        _people = new ProfileStore(Path.Combine(_dir, "profiles.json"));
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
    public void Join_KeepsOrderAndText_MarksEachFile_DropsTheByteOrderMark()
    {
        var text = StyleBundle.Join([("css/tokens.css", "\uFEFF:root { --a: 1; }"), ("css/print.css", "@media print { a { b: c; } }\n")]);

        Assert.Equal("/* css/tokens.css */\n:root { --a: 1; }\n/* css/print.css */\n@media print { a { b: c; } }\n", text);
    }

    [Fact]
    public void Bundle_HoldsEveryStylesheet_TokensFirst_PrintLast()
    {
        var root = Path.Combine(FindRoot(), "src", "DAOlicious.Web", "wwwroot");
        using var files = new PhysicalFileProvider(root);
        var styles = PageAssets.Styles(files);

        var bundle = new StyleBundle(files, styles);

        var marks = FileMark().Matches(bundle.Text).Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(styles, marks);
        Assert.Equal("css/tokens.css", marks[0]);
        Assert.Equal("css/print.css", marks[^1]);
        Assert.Matches("^css/bundle\\.[0-9a-f]{12}\\.css$", bundle.Href);
    }

    [Fact]
    public async Task Page_LinksTheBundle_ServedCompressedAndCachedForever()
    {
        await using var factory = new ProfileTestFactory(new FakeRecipeQuery(), _people);
        using var client = factory.CreateClient();
        var html = await client.GetStringAsync(new Uri("/", UriKind.Relative));
        var href = BundleLink().Match(html).Groups[1].Value;
        Assert.DoesNotContain("css/print.css", html, StringComparison.Ordinal);

        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/" + href, UriKind.Relative));
        request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("br"));
        using var response = await client.SendAsync(request);

        Assert.True(response.IsSuccessStatusCode);
        Assert.Equal("text/css", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(["br"], response.Content.Headers.ContentEncoding);
        Assert.Contains("immutable", response.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        await using var brotli = new BrotliStream(await response.Content.ReadAsStreamAsync(), CompressionMode.Decompress);
        using var reader = new StreamReader(brotli);
        var css = await reader.ReadToEndAsync();
        Assert.StartsWith("/* css/tokens.css */", css, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OldHash_GetsTodaysStyles_ButNotCached()
    {
        await using var factory = new ProfileTestFactory(new FakeRecipeQuery(), _people);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/css/bundle.000000000000.css", UriKind.Relative));

        Assert.True(response.IsSuccessStatusCode);
        Assert.True(response.Headers.CacheControl?.NoCache);
        Assert.StartsWith("/* css/tokens.css */", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "DAOlicious.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found");
    }

    [GeneratedRegex(@"^/\* (\S+) \*/$", RegexOptions.Multiline)]
    private static partial Regex FileMark();

    [GeneratedRegex("<link rel=\"stylesheet\" href=\"(css/bundle\\.[0-9a-f]{12}\\.css)\"")]
    private static partial Regex BundleLink();
}
