using System.Collections.Concurrent;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.FileProviders;
using Microsoft.Net.Http.Headers;

namespace DAOlicious.Web.Appearance;

/// <summary>
/// Several files of wwwroot served as one, so a page needs one request instead of one per
/// feature. Authors still add their own file (ADR 0023); only the delivery changes. Built and
/// compressed once at startup.
/// </summary>
public abstract class AssetBundle
{
    /// <summary>
    /// Smallest size takes about a second per app start. One process can host the app many times
    /// (the tests do), always with the same files, so equal content is compressed only once.
    /// </summary>
    private static readonly ConcurrentDictionary<string, Lazy<Compressed>> CompressedByHash = new(StringComparer.Ordinal);

    private readonly string _folder;
    private readonly string _contentType;
    private readonly byte[] _plain;
    private readonly Compressed _compressed;

    /// <summary>Takes the joined text; <paramref name="folder"/> is both the folder it is served from and the file extension.</summary>
    protected AssetBundle(string text, string folder, string mediaType)
    {
        Text = text;
        _folder = folder;
        _contentType = mediaType + "; charset=utf-8";
        _plain = Encoding.UTF8.GetBytes(text);
        Hash = Convert.ToHexStringLower(SHA256.HashData(_plain))[..12];
        _compressed = CompressedByHash.GetOrAdd(Hash, _ => new Lazy<Compressed>(() => new Compressed(
            Compress(_plain, s => new BrotliStream(s, CompressionLevel.SmallestSize)),
            Compress(_plain, s => new GZipStream(s, CompressionLevel.SmallestSize))))).Value;
    }

    /// <summary>The joined files.</summary>
    public string Text { get; }

    /// <summary>Content hash: a new deploy with other content gets a new path, so the old one may be cached forever.</summary>
    public string Hash { get; }

    /// <summary>The path a page links (relative, like the other assets under <c>&lt;base href="/"&gt;</c>).</summary>
    public string Href => $"{_folder}/bundle.{Hash}.{_folder}";

    /// <summary>Serves the bundle, also before sign-in: the sign-in page needs it.</summary>
    public void Map(IEndpointRouteBuilder routes) =>
        _ = routes.MapGet($"/{_folder}/bundle.{{hash}}.{_folder}", (string hash, HttpContext context) => Write(context, hash)).AllowAnonymous();

    /// <summary>The files with their text, in the given order (paths relative to wwwroot).</summary>
    protected static IEnumerable<(string Path, string Text)> Read(IFileProvider webRoot, IReadOnlyList<string> paths)
    {
        ArgumentNullException.ThrowIfNull(webRoot);
        ArgumentNullException.ThrowIfNull(paths);
        return paths.Select(path => (path, Read(webRoot, path)));
    }

    /// <summary>Appends a file without its byte order mark, always ending in a line break.</summary>
    protected static void AppendFile(StringBuilder text, string content)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(content);
        _ = text.Append(content.TrimStart('\uFEFF'));
        if (!content.EndsWith('\n', StringComparison.Ordinal))
        {
            _ = text.Append('\n');
        }
    }

    /// <summary>Answers a bundle request, compressed as the browser accepts it.</summary>
    private IResult Write(HttpContext context, string hash)
    {
        var headers = context.Response.Headers;
        headers.Vary = HeaderNames.AcceptEncoding;
        // A page from before a deploy still asks for the old hash: it gets today's content, but
        // only fresh, so that path never caches content that is not its own.
        headers.CacheControl = hash == Hash ? "public, max-age=31536000, immutable" : "no-cache";
        headers.ETag = $"\"{Hash}\"";

        var accepts = context.Request.Headers.AcceptEncoding.ToString();
        if (accepts.Contains("br", StringComparison.OrdinalIgnoreCase))
        {
            headers.ContentEncoding = "br";
            return Results.Bytes(_compressed.Brotli, _contentType);
        }

        if (accepts.Contains("gzip", StringComparison.OrdinalIgnoreCase))
        {
            headers.ContentEncoding = "gzip";
            return Results.Bytes(_compressed.Gzip, _contentType);
        }

        return Results.Bytes(_plain, _contentType);
    }

    private static string Read(IFileProvider webRoot, string path)
    {
        var file = webRoot.GetFileInfo(path);
        if (!file.Exists)
        {
            throw new FileNotFoundException("Bundled file missing from wwwroot", path);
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

    private sealed record Compressed(byte[] Brotli, byte[] Gzip);
}
