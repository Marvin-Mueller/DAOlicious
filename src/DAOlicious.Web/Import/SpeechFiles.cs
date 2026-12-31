using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace DAOlicious.Web.Import;

/// <summary>
/// The speech model a device loads to write down a told recipe by itself (docs/features/family-voices.md,
/// ADR 0091): the browser library and the model's files, put into the image by
/// <c>scripts/fetch-speech.sh</c>. This app only hands the files out, it never hears a recording.
/// Without them the page still works: the person types while listening.
/// </summary>
/// <param name="Folder">Folder of the one version served; null when none was fetched.</param>
public sealed record SpeechFiles(string? Folder)
{
    private const string RequestPath = "/speech";

    /// <summary>
    /// Address of the files, without a slash at the end; null when there are none. The folder's name is
    /// the version, so the files under one address never change.
    /// </summary>
    public string? Address => Folder is null ? null : $"{RequestPath}/{Path.GetFileName(Folder)}";

    /// <summary>What a device downloads once, in whole megabytes.</summary>
    public int Megabytes { get; } = Folder is null
        ? 0
        : (int)Math.Ceiling(new DirectoryInfo(Folder).EnumerateFiles("*", SearchOption.AllDirectories).Sum(static f => f.Length) / 1_000_000d);

    /// <summary>The newest version (a counted number) in <paramref name="root"/> (<c>Daolicious:SpeechPath</c>).</summary>
    public static SpeechFiles In(string? root) => new(
        Directory.Exists(root) ? Directory.EnumerateDirectories(Path.GetFullPath(root)).OrderBy(static d => d.Length).ThenBy(static d => d, StringComparer.Ordinal).LastOrDefault() : null);

    /// <summary>Hands out the files, to be kept by the device for good.</summary>
    internal static void Use(IApplicationBuilder app)
    {
        var files = app.ApplicationServices.GetRequiredService<SpeechFiles>();
        if (files.Folder is null)
        {
            return;
        }

        var types = new FileExtensionContentTypeProvider();
        types.Mappings[".onnx"] = "application/octet-stream";
        types.Mappings[".mjs"] = "text/javascript";
        _ = app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(files.Folder),
            RequestPath = files.Address,
            ContentTypeProvider = types,
            OnPrepareResponse = static file => file.Context.Response.Headers.CacheControl = "private, max-age=31536000, immutable",
        });
    }
}
