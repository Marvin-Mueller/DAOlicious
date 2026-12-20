using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.FileProviders;
using Microsoft.Net.Http.Headers;

namespace DAOlicious.Web.Appearance;

/// <summary>
/// All stylesheets of <see cref="PageAssets.Styles"/> as one file, so a page needs one CSS
/// request instead of one per feature. Authors still add their own <c>css/x.css</c> (ADR 0023);
/// only the delivery changes. The files are joined in load order without wrapping, so the
/// cascade stays exactly as with separate links. Built and compressed once at startup.
/// </summary>
public sealed class StyleBundle
{
    /// <summary>The bundle is served from css/ so the relative <c>url('../fonts/…')</c> in tokens.css still resolves.</summary>
    public const string Route = "/css/bundle.{hash}.css";

    private const string ContentType = "text/css; charset=utf-8";

    private readonly byte[] _plain;
    private readonly byte[] _brotli;
    private readonly byte[] _gzip;

    /// <summary>Joins the given stylesheets (paths relative to wwwroot, in load order).</summary>
    public StyleBundle(IFileProvider webRoot, IReadOnlyList<string> styles)
    {
        ArgumentNullException.ThrowIfNull(webRoot);
        ArgumentNullException.ThrowIfNull(styles);
        Text = Join(styles.Select(path => (path, Read(webRoot, path))));
        _plain = Encoding.UTF8.GetBytes(Text);
        Hash = Convert.ToHexStringLower(SHA256.HashData(_plain))[..12];
        _brotli = Compress(_plain, s => new BrotliStream(s, CompressionLevel.SmallestSize));
        _gzip = Compress(_plain, s => new GZipStream(s, CompressionLevel.SmallestSize));
    }

    /// <summary>The joined CSS.</summary>
    public string Text { get; }

    /// <summary>Content hash: a new deploy with other CSS gets a new path, so the old one may be cached forever.</summary>
    public string Hash { get; }

    /// <summary>The path a page links (relative, like the other assets under <c>&lt;base href="/"&gt;</c>).</summary>
    public string Href => $"css/bundle.{Hash}.css";

    /// <summary>Joins named stylesheets with a marker line each, so devtools still show where a rule comes from (pure, for tests).</summary>
    public static string Join(IEnumerable<(string Path, string Css)> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        var text = new StringBuilder();
        foreach (var (path, css) in files)
        {
            _ = text.Append("/* ").Append(path).Append(" */\n").Append(css.TrimStart('\uFEFF'));
            if (!css.EndsWith('\n', StringComparison.Ordinal))
            {
                _ = text.Append('\n');
            }
        }

        return text.ToString();
    }

    /// <summary>Answers a bundle request, compressed as the browser accepts it.</summary>
    public IResult Write(HttpContext context, string hash)
    {
        ArgumentNullException.ThrowIfNull(context);
        var headers = context.Response.Headers;
        headers.Vary = HeaderNames.AcceptEncoding;
        // A page from before a deploy still asks for the old hash: it gets today's CSS, but
        // only fresh, so that path never caches content that is not its own.
        headers.CacheControl = hash == Hash ? "public, max-age=31536000, immutable" : "no-cache";
        headers.ETag = $"\"{Hash}\"";

        var accepts = context.Request.Headers.AcceptEncoding.ToString();
        if (accepts.Contains("br", StringComparison.OrdinalIgnoreCase))
        {
            headers.ContentEncoding = "br";
            return Results.Bytes(_brotli, ContentType);
        }

        if (accepts.Contains("gzip", StringComparison.OrdinalIgnoreCase))
        {
            headers.ContentEncoding = "gzip";
            return Results.Bytes(_gzip, ContentType);
        }

        return Results.Bytes(_plain, ContentType);
    }

    private static string Read(IFileProvider webRoot, string path)
    {
        var file = webRoot.GetFileInfo(path);
        if (!file.Exists)
        {
            throw new FileNotFoundException("Stylesheet missing from wwwroot", path);
        }

        using var reader = new StreamReader(file.CreateReadStream(), Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static byte[] Compress(byte[] data, Func<Stream, Stream> wrap)
    {
        using var output = new MemoryStream();
        using (var zip = wrap(output))
        {
            zip.Write(data);
        }

        return output.ToArray();
    }
}
