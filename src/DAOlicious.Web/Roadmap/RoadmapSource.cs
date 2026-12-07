using System.Text.Json;

namespace DAOlicious.Web.Roadmap;

/// <summary>Where the roadmap reads from. Bound from <c>Daolicious:Roadmap</c>.</summary>
public sealed class RoadmapOptions
{
    /// <summary>Public GitHub repository as <c>owner/name</c>.</summary>
    public string Repository { get; set; } = "Marvin-Mueller/DAOlicious";

    /// <summary>Branch whose backlog counts.</summary>
    public string Branch { get; set; } = "master";

    /// <summary>How long one read is reused before GitHub is asked again.</summary>
    public TimeSpan CacheFor { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>Web address of the repository.</summary>
    public Uri RepositoryUrl => new($"https://github.com/{Repository}");

    /// <summary>Web address of the backlog file.</summary>
    public Uri BacklogUrl => new($"https://github.com/{Repository}/blob/{Branch}/docs/automation/ideas.md");
}

/// <summary>
/// Reads the backlog and the open pull requests of the public repository (ADR 0022):
/// two anonymous GitHub requests, reused for <see cref="RoadmapOptions.CacheFor"/>, so a
/// page view costs nothing most of the time and the anonymous limit (60 per hour) is
/// never close. No token in the app. When GitHub cannot be reached the last good board
/// stays; without one the page says so. Recipe ratings never pass through here.
/// </summary>
public sealed partial class RoadmapSource(
    IHttpClientFactory clients,
    RoadmapOptions options,
    TimeProvider time,
    ILogger<RoadmapSource> logger) : IDisposable
{
    /// <summary>Name of the configured HTTP client.</summary>
    public const string ClientName = "roadmap";

    private static readonly TimeSpan RetryAfterError = TimeSpan.FromMinutes(1);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private RoadmapBoard? _board;
    private string? _ideas;
    private IReadOnlyList<PullRequestInfo>? _pulls;
    private DateTimeOffset _nextRead = DateTimeOffset.MinValue;

    /// <summary>The board, or null when GitHub has not answered yet.</summary>
    public async Task<RoadmapBoard?> GetAsync(CancellationToken cancellationToken = default)
    {
        if (time.GetUtcNow() < _nextRead)
        {
            return _board;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (time.GetUtcNow() >= _nextRead)
            {
                await RefreshAsync(cancellationToken).ConfigureAwait(false);
            }

            return _board;
        }
        finally
        {
            _ = _gate.Release();
        }
    }

    private async Task RefreshAsync(CancellationToken cancellationToken)
    {
        string? ideas = null;
        IReadOnlyList<PullRequestInfo>? pulls = null;
        try
        {
            var http = clients.CreateClient(ClientName);
            var ideasTask = http.GetStringAsync(
                new Uri($"https://raw.githubusercontent.com/{options.Repository}/{options.Branch}/docs/automation/ideas.md"),
                cancellationToken);
            var pullsTask = http.GetStringAsync(
                new Uri($"https://api.github.com/repos/{options.Repository}/pulls?state=open&per_page=100"),
                cancellationToken);

            try
            {
                ideas = await ideasTask.ConfigureAwait(false);
            }
            catch (Exception e) when (IsReadError(e, cancellationToken))
            {
                LogUnreadable(logger, e, "backlog");
            }

            try
            {
                pulls = ParsePulls(await pullsTask.ConfigureAwait(false), options.Repository);
            }
            catch (Exception e) when (IsReadError(e, cancellationToken))
            {
                LogUnreadable(logger, e, "open pull requests");
            }

            // Keep what was read last time for the part that failed now.
            var board = ideas is not null || pulls is not null
                ? RoadmapBoard.Build(ideas ?? _ideas, pulls ?? _pulls, options.RepositoryUrl)
                : null;
            _ideas = ideas ?? _ideas;
            _pulls = pulls ?? _pulls;
            _board = board ?? _board;
        }
        catch (Exception e) when (IsReadError(e, cancellationToken))
        {
            // The backlog is untrusted text too: a board that cannot be built keeps the last one.
            LogUnreadable(logger, e, "board");
            ideas = null;
        }
        finally
        {
            _nextRead = time.GetUtcNow() + (ideas is null || pulls is null ? RetryAfterError : options.CacheFor);
        }
    }

    /// <summary>Any failure to read or parse, but not the caller giving up.</summary>
    private static bool IsReadError(Exception e, CancellationToken cancellationToken) =>
        !(e is OperationCanceledException && cancellationToken.IsCancellationRequested);

    /// <inheritdoc />
    public void Dispose() => _gate.Dispose();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Roadmap: {Part} not readable from GitHub")]
    private static partial void LogUnreadable(ILogger logger, Exception exception, string part);

    /// <summary>Authors whose pull requests the automation trusts (docs/automation/README.md).</summary>
    private static readonly HashSet<string> TrustedAuthors = new(["Marvin-Mueller", "dependabot[bot]"], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Reads the fields the board needs from GitHub's "list pull requests" answer. Only pull
    /// requests from a branch of <paramref name="repository"/> by a trusted author count:
    /// titles from forks or strangers never reach the app. Malformed entries are skipped; an
    /// answer that is not a list (an error object, for example) throws <see cref="JsonException"/>.
    /// </summary>
    public static IReadOnlyList<PullRequestInfo> ParsePulls(string json, string repository)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.ValueKind == JsonValueKind.Array
            ? [.. doc.RootElement.EnumerateArray().Select(p => ReadPull(p, repository)).OfType<PullRequestInfo>()]
            : throw new JsonException($"Expected a list of pull requests, got {doc.RootElement.ValueKind}.");
    }

    private static PullRequestInfo? ReadPull(JsonElement p, string repository)
    {
        if (p.ValueKind != JsonValueKind.Object
            || !TrustedAuthors.Contains(Text(p, "user", "login") ?? "")
            || !string.Equals(Text(p, "head", "repo", "full_name"), repository, StringComparison.OrdinalIgnoreCase)
            || !p.TryGetProperty("number", out var number) || number.ValueKind != JsonValueKind.Number || !number.TryGetInt32(out var n)
            || !Uri.TryCreate(Text(p, "html_url"), UriKind.Absolute, out var url))
        {
            return null;
        }

        var labels = p.TryGetProperty("labels", out var l) && l.ValueKind == JsonValueKind.Array
            ? [.. l.EnumerateArray().Select(x => Text(x, "name")).OfType<string>()]
            : Array.Empty<string>();
        return new PullRequestInfo(
            n,
            Text(p, "title") ?? "",
            p.TryGetProperty("draft", out var d) && d.ValueKind == JsonValueKind.True,
            url,
            Text(p, "head", "ref") ?? "",
            labels);
    }

    /// <summary>String at a property path, or null when any step is missing or not as expected.</summary>
    private static string? Text(JsonElement element, params string[] path)
    {
        foreach (var name in path)
        {
            if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out element))
            {
                return null;
            }
        }

        return element.ValueKind == JsonValueKind.String ? element.GetString() : null;
    }
}
