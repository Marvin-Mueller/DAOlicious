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
        var http = clients.CreateClient(ClientName);
        var ideasTask = http.GetStringAsync(
            new Uri($"https://raw.githubusercontent.com/{options.Repository}/{options.Branch}/docs/automation/ideas.md"),
            cancellationToken);
        var pullsTask = http.GetStringAsync(
            new Uri($"https://api.github.com/repos/{options.Repository}/pulls?state=open&per_page=100"),
            cancellationToken);

        string? ideas = null;
        IReadOnlyList<PullRequestInfo>? pulls = null;
        try
        {
            ideas = await ideasTask.ConfigureAwait(false);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            LogUnreadable(logger, e, "backlog");
        }

        try
        {
            pulls = ParsePulls(await pullsTask.ConfigureAwait(false));
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            LogUnreadable(logger, e, "open pull requests");
        }

        // Keep what was read last time for the part that failed now.
        _ideas = ideas ?? _ideas;
        _pulls = pulls ?? _pulls;
        if (ideas is not null || pulls is not null)
        {
            _board = RoadmapBoard.Build(_ideas, _pulls, options.RepositoryUrl);
        }

        _nextRead = time.GetUtcNow() + (ideas is null || pulls is null ? RetryAfterError : options.CacheFor);
    }

    /// <inheritdoc />
    public void Dispose() => _gate.Dispose();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Roadmap: {Part} not readable from GitHub")]
    private static partial void LogUnreadable(ILogger logger, Exception exception, string part);

    /// <summary>Reads the fields the board needs from GitHub's "list pull requests" answer.</summary>
    public static IReadOnlyList<PullRequestInfo> ParsePulls(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return [.. doc.RootElement.EnumerateArray().Select(p => new PullRequestInfo(
            p.GetProperty("number").GetInt32(),
            p.GetProperty("title").GetString() ?? "",
            p.TryGetProperty("draft", out var d) && d.ValueKind == JsonValueKind.True,
            new Uri(p.GetProperty("html_url").GetString() ?? ""),
            p.GetProperty("head").GetProperty("ref").GetString() ?? "",
            [.. p.GetProperty("labels").EnumerateArray().Select(l => l.GetProperty("name").GetString() ?? "")]))];
    }
}
