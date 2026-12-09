using System.Text.Json;

namespace DAOlicious.Data;

/// <summary>
/// The picture and video link of one step, stored at ingest from the recipe page
/// (<c>step_media_json</c>, docs/features/step-media.md, wish 41b). The runtime only shows them; the picture is
/// a file next to the recipe image, the video stays a link to the source.
/// </summary>
/// <param name="Image">Web path of the stored picture (<c>/recipe-images/…</c>); null = none.</param>
/// <param name="Video">Absolute http(s) link to the step's video at the source; null = none.</param>
public sealed record StepMedia(string? Image, string? Video)
{
    private const string ImagePrefix = "/recipe-images/";

    private sealed record Json(string? Image, string? Video);

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Reads a <c>step_media_json</c> value: one entry per stored step. Empty for NULL (none, or
    /// an older row), an unreadable value or a list that does not match <paramref name="steps"/>
    /// (a picture on the wrong step is worse than none). Paths and links that are not what the
    /// ingest writes are dropped one by one.
    /// </summary>
    public static IReadOnlyList<StepMedia> Parse(string? json, int steps)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            var raw = JsonSerializer.Deserialize<Json?[]>(json, Options) ?? [];
            return raw.Length != steps
                ? []
                : [.. raw.Select(m => new StepMedia(SafeImage(m?.Image), SafeVideo(m?.Video)))];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>
    /// The media of step <paramref name="index"/> (0-based) when it has a picture or a video,
    /// and only while the shown steps still align with the stored ones (<paramref name="steps"/>).
    /// </summary>
    public static StepMedia? At(IReadOnlyList<StepMedia>? media, int index, int steps) =>
        media is not null && media.Count == steps && index >= 0 && index < steps
            && media[index] is { } m && (m.Image ?? m.Video) is not null
            ? m
            : null;

    private static string? SafeImage(string? path) =>
        path is { Length: > 0 and <= 300 } && path.StartsWith(ImagePrefix, StringComparison.Ordinal)
            && !path.Contains("..", StringComparison.Ordinal) && !path.Contains('\\', StringComparison.Ordinal)
            ? path
            : null;

    private static string? SafeVideo(string? link) =>
        link is { Length: <= 2000 } && Uri.TryCreate(link, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            ? uri.AbsoluteUri
            : null;
}
