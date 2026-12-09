using System.Net;
using System.Text.Json;
using DAOlicious.Web.Localization;
using DAOlicious.Web.News;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Roadmap;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Roadmap page (ADR 0022): backlog parsing, combining it with the open pull requests,
/// the cache in front of GitHub and the rendered page. GitHub is always faked.
/// </summary>
public sealed class RoadmapTests : IDisposable
{
    private static readonly Uri Repo = new("https://github.com/owner/app");

    private const string Ideas = """
        # Idea backlog

        ## Marvin's wishes (always first, in this order)

        | # | Slug | Wish | Depends on |
        |---|---|---|---|
        | 0a | `live-list` | **Live list** for everyone (in progress, #1) | |
        | 2 | `fructose` | **Fructose and sorbitol** as a load of their own | |
        | 3 | `taken` | **Taken wish** with an open PR | |

        ## In progress (manual threads, do not duplicate)

        - #26 Week plan with party per dish
        - #24 Cooking mode step by step

        ## Ready (sorted by score)

        | Slug | Idea | N | U | A | R | Score | Depends on |
        |---|---|---|---|---|---|---|---|
        | `share-recipe` | Share a recipe as text (Web Share, otherwise copy) | 3 | 1 | 1 | 0 | 4.0 | |
        | `tastes-list` | Tastes on the recipe list: small note per row | 3 | 1 | 1 | 0 | 4.0 | |
        | `long` | A very long idea without any punctuation that goes on and on and on until it is cut | 1 | 0 | 1 | 0 | 1.0 | |

        ## Needs Marvin

        - 2026-12-06 · **Login via Google**: new account and secret.

        ## Done

        - Upload the recipe DB (#3)
        """;

    private static readonly PullRequestInfo[] Pulls =
    [
        Pull(10, "Sign in with passkeys, manage access", false, "claude/x", "auto:review-requested"),
        Pull(28, "Fructose and sorbitol as loads of their own", true, "auto/fructose", "auto:in-progress"),
        Pull(29, "Keep the review queue moving: watchdog", false, "claude/y", "auto:needs-human"),
        Pull(26, "Plan the week: meals per day", false, "claude/z", "auto:changes-requested"),
        Pull(31, "Backlog run", false, "auto/ideas-2026-12-07"),
        Pull(32, "Taken wish", true, "auto/taken"),
    ];

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-roadmap-" + Guid.NewGuid().ToString("N"));

    private static PullRequestInfo Pull(int n, string title, bool draft, string head, params string[] labels) =>
        new(n, title, draft, BacklogParser.PullUrl(Repo, n), head, labels);

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void Parser_ReadsWishesIdeasDecisionsAndRunningWork()
    {
        var backlog = BacklogParser.Parse(Ideas, Repo);

        // The wish marked "in progress" is left out; bold text is the title.
        Assert.Equal(["Fructose and sorbitol", "Taken wish"], backlog.Wishes.Select(w => w.Title));
        Assert.Equal("fructose", backlog.Wishes[0].Slug);
        Assert.Equal(["Share a recipe as text", "Tastes on the recipe list", "A very long idea without any punctuation that goes on and on…"],
            backlog.Ideas.Select(i => i.Title));
        Assert.Equal("Login via Google", Assert.Single(backlog.Decisions).Title);
        Assert.Equal([26, 24], backlog.InProgress.Select(w => w.Number));
        Assert.Equal(new Uri("https://github.com/owner/app/pull/26"), backlog.InProgress[0].Url);
    }

    [Fact]
    public void Parser_ReadsTheCoreTrackBeforeReady()
    {
        const string markdown = """
            ## Core track (about 70 % of the feature work)

            | Slug | Idea | N | U | A | R | Score | Depends on |
            |---|---|---|---|---|---|---|---|
            | `golden` | **Golden recipes for every trait**: more | 3 | 2 | 2 | 0 | 3.5 | |

            ## Ready (breadth track after Marvin's wishes, sorted by score)

            | Slug | Idea | N | U | A | R | Score | Depends on |
            |---|---|---|---|---|---|---|---|
            | `notes` | **Notes in the week plan**: more | 2 | 0 | 1 | 0 | 2.0 | |
            """;

        var backlog = BacklogParser.Parse(markdown, Repo);

        Assert.Equal(["golden", "notes"], backlog.Ideas.Select(i => i.Slug));
    }

    [Theory]
    [InlineData("Plan the week: meals per day", "Plan the week")]
    [InlineData("Sign in with passkeys, manage access", "Sign in with passkeys")]
    [InlineData("`print-recipe` view", "print-recipe view")]
    [InlineData("Short", "Short")]
    public void ShortTitle_KeepsTheFirstPart(string text, string expected) =>
        Assert.Equal(expected, BacklogParser.ShortTitle(text));

    [Theory]
    [InlineData("Show planned, in-progress and live features on a roadmap page", "Show planned, in-progress and live features on a roadmap page")]
    [InlineData("Tidy up settings, move help out, enter dislikes as chips", "Tidy up settings, move help out, enter dislikes as chips")]
    [InlineData("Guide through new features, use wide screens, subtle motion, drop the old button for good", "Guide through new features, use wide screens, subtle motion, drop the old button…")]
    public void Clip_KeepsPullRequestTitlesWhole_UpToTheLimit(string text, string expected) =>
        Assert.Equal(expected, BacklogParser.Clip(text));

    [Fact]
    public void Board_MovesIdeasWithAPullRequestToInProgress_NeedsYouFirst()
    {
        var board = RoadmapBoard.Build(Ideas, Pulls, Repo);

        Assert.Equal(PlanTag.NeedsYou, board.Planned[0].Tag);
        Assert.DoesNotContain(board.Planned, p => p.Slug is "fructose" or "taken");
        Assert.Equal(0, board.MoreIdeas);

        Assert.Equal([29, 26, 10, 32, 28], board.InProgress.Select(w => w.Number)); // idea run left out
        Assert.Equal(
            [WorkStatus.NeedsYou, WorkStatus.Rework, WorkStatus.InReview, WorkStatus.Building, WorkStatus.Building],
            board.InProgress.Select(w => w.Status));
        Assert.Equal("Plan the week: meals per day", board.InProgress[1].Title); // pull request titles stay whole
    }

    [Fact]
    public void Board_WithoutABacklog_SaysPlannedIsUnknown()
    {
        var board = RoadmapBoard.Build(null, Pulls, Repo);

        Assert.False(board.BacklogRead);
        Assert.Empty(board.Planned);
        Assert.True(RoadmapBoard.Build(Ideas, null, Repo).BacklogRead);
    }

    [Fact]
    public void Board_TreatsAnAdoptedBranchAsReserved()
    {
        PullRequestInfo adopted = new(40, "Adopted", false, new Uri("https://github.com/owner/app/pull/40"), "auto/adopt-39-fructose", []);

        var board = RoadmapBoard.Build(Ideas, [adopted], Repo);

        Assert.DoesNotContain(board.Planned, p => p.Slug == "fructose");
    }

    [Fact]
    public async Task Page_ShowsOfflineInPlanned_WhenOnlyTheBacklogFails()
    {
        await using var baseFactory = new ProfileTestFactory(new FakeRecipeQuery(), new ProfileStore(Path.Combine(_dir, "profiles.json")));
        await using var factory = baseFactory.WithWebHostBuilder(b => b.ConfigureServices(s =>
                s.AddHttpClient(RoadmapSource.ClientName).ConfigurePrimaryHttpMessageHandler(() => new FakeGitHub { BacklogDown = true })));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var planned = await client.GetStringAsync(new Uri("/entwicklung?zeige=geplant", UriKind.Relative));

        Assert.Contains("GitHub ist gerade nicht erreichbar", planned, StringComparison.Ordinal);
        Assert.Contains("#29", planned, StringComparison.Ordinal); // in progress still read
    }

    [Fact]
    public void Board_WithoutPullRequests_FallsBackToTheBacklogsList()
    {
        var board = RoadmapBoard.Build(Ideas, null, Repo);

        Assert.Equal([26, 24], board.InProgress.Select(w => w.Number));
        Assert.Contains(board.Planned, p => p.Slug == "fructose");
    }

    [Fact]
    public void Board_ShowsTheBestIdeasAndCountsTheRest()
    {
        var rows = string.Join('\n', Enumerable.Range(1, 12).Select(i => $"| `i{i}` | Idea {i} | 1 | 0 | 1 | 0 | 1.0 | |"));
        var board = RoadmapBoard.Build($"## Ready\n\n| Slug | Idea |\n|---|---|\n{rows}\n", [], Repo);

        Assert.Equal(12, board.Planned.Count); // every idea, the rest folded away
        Assert.Equal("Idea 1", board.Planned[0].Title);
        Assert.Equal(12 - RoadmapBoard.IdeasShown, board.MoreIdeas);
    }

    [Fact]
    public void TheRealBacklog_Parses()
    {
        var path = Path.Combine(Root(), "docs", "automation", "ideas.md");
        var backlog = BacklogParser.Parse(File.ReadAllText(path), Repo);

        Assert.NotEmpty(backlog.Ideas);
        Assert.All(backlog.Ideas.Concat(backlog.Wishes), i =>
        {
            Assert.False(string.IsNullOrWhiteSpace(i.Title));
            Assert.True(i.Title.Length <= 61, i.Title);
            Assert.DoesNotContain("`", i.Title, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void ParsePulls_ReadsGitHubsAnswer()
    {
        const string json = """
            [{"number": 7, "title": "Do it", "draft": true, "html_url": "https://github.com/owner/app/pull/7",
              "user": {"login": "Marvin-Mueller"},
              "head": {"ref": "auto/do-it", "repo": {"full_name": "owner/app"}},
              "labels": [{"name": "auto"}, {"name": "auto:in-progress"}], "extra": 1}]
            """;

        var pull = Assert.Single(RoadmapSource.ParsePulls(json, "owner/app"));

        Assert.Equal((7, "Do it", true, "auto/do-it"), (pull.Number, pull.Title, pull.Draft, pull.HeadRef));
        Assert.Equal(["auto", "auto:in-progress"], pull.Labels);
    }

    [Fact]
    public void ParsePulls_KeepsOnlyTrustedPullRequests_AndSkipsBrokenOnes()
    {
        const string json = """
            [{"number": 1, "title": "Ours", "html_url": "https://github.com/owner/app/pull/1",
              "user": {"login": "Marvin-Mueller"}, "head": {"ref": "auto/a", "repo": {"full_name": "owner/app"}}, "labels": []},
             {"number": 2, "title": "Bump", "html_url": "https://github.com/owner/app/pull/2",
              "user": {"login": "dependabot[bot]"}, "head": {"ref": "dependabot/x", "repo": {"full_name": "owner/app"}}, "labels": []},
             {"number": 3, "title": "From a fork", "html_url": "https://github.com/owner/app/pull/3",
              "user": {"login": "Marvin-Mueller"}, "head": {"ref": "main", "repo": {"full_name": "stranger/app"}}, "labels": []},
             {"number": 4, "title": "Stranger", "html_url": "https://github.com/owner/app/pull/4",
              "user": {"login": "stranger"}, "head": {"ref": "x", "repo": {"full_name": "owner/app"}}, "labels": []},
             {"number": 5, "title": "Deleted fork", "html_url": "https://github.com/owner/app/pull/5",
              "user": {"login": "Marvin-Mueller"}, "head": {"ref": "x", "repo": null}, "labels": []},
             {"number": 6, "title": "No link", "html_url": null,
              "user": {"login": "Marvin-Mueller"}, "head": {"ref": "x", "repo": {"full_name": "owner/app"}}},
             "not an object"]
            """;

        Assert.Equal([1, 2], RoadmapSource.ParsePulls(json, "owner/app").Select(p => p.Number));
    }

    [Fact]
    public void ParsePulls_ErrorObject_Throws() =>
        Assert.Throws<JsonException>(() => RoadmapSource.ParsePulls("""{"message": "API rate limit exceeded"}""", "owner/app"));

    [Fact]
    public async Task Source_KeepsTheLastBoard_WhenGitHubAnswersWithAnError()
    {
        using var github = new FakeGitHub();
        var clock = new ManualClock();
        using var source = new RoadmapSource(new Clients(github), new RoadmapOptions(), clock, NullLogger<RoadmapSource>.Instance);
        var first = await source.GetAsync();

        github.PullsAnswer = """{"message": "API rate limit exceeded"}""";
        clock.Now += TimeSpan.FromMinutes(11);
        var second = await source.GetAsync();
        _ = await source.GetAsync();

        Assert.NotNull(second);
        Assert.Equal(first!.InProgress.Select(w => w.Number), second.InProgress.Select(w => w.Number));
        Assert.Equal(4, github.Calls); // the failed read waits a minute instead of asking again right away
    }

    [Fact]
    public async Task Source_AsksGitHubOncePerWindow_AndKeepsTheLastBoardWhenOffline()
    {
        using var github = new FakeGitHub();
        var clock = new ManualClock();
        using var source = new RoadmapSource(new Clients(github), new RoadmapOptions(), clock, NullLogger<RoadmapSource>.Instance);

        var first = await source.GetAsync();
        _ = await source.GetAsync();
        Assert.NotNull(first);
        Assert.Equal(2, github.Calls); // backlog + pull requests, then from the cache

        github.Down = true;
        clock.Now += TimeSpan.FromMinutes(11);
        Assert.Same(first, await source.GetAsync());
        Assert.Equal(4, github.Calls);
    }

    [Fact]
    public async Task Source_WithoutAnyAnswer_IsNull()
    {
        using var github = new FakeGitHub { Down = true };
        using var source = new RoadmapSource(new Clients(github), new RoadmapOptions(), new ManualClock(), NullLogger<RoadmapSource>.Instance);

        Assert.Null(await source.GetAsync());
    }

    [Fact]
    public async Task Page_ShowsTheColumns_InProgressFirstOnPhones()
    {
        await using var baseFactory = new ProfileTestFactory(new FakeRecipeQuery(), new ProfileStore(Path.Combine(_dir, "profiles.json")));
        await using var factory = baseFactory.WithWebHostBuilder(b => b.ConfigureServices(s =>
                s.AddHttpClient(RoadmapSource.ClientName).ConfigurePrimaryHttpMessageHandler(() => new FakeGitHub())));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var html = await client.GetStringAsync(new Uri("/entwicklung", UriKind.Relative));

        Assert.Contains("roadmap__col roadmap__col--active\" aria-labelledby=\"col-working\"", html, StringComparison.Ordinal);
        Assert.Contains("Fructose and sorbitol", html, StringComparison.Ordinal);
        Assert.Contains("Wartet auf Entscheidung", html, StringComparison.Ordinal);
        Assert.Contains("#29", html, StringComparison.Ordinal);

        var planned = await client.GetStringAsync(new Uri("/entwicklung?zeige=geplant", UriKind.Relative));
        Assert.Contains("roadmap__col roadmap__col--active\" aria-labelledby=\"col-planned\"", planned, StringComparison.Ordinal);
    }

    [Fact]
    public void Live_GroupsEveryTitledNewEntryByDay_NewestFirst()
    {
        static ChangeEntry Entry(ChangeKind kind, string? title)
        {
            return new("k", kind, title, "text", null);
        }

        var versions = new List<ChangeVersion>
        {
            new("2026.06.29", new DateOnly(2026, 6, 29), [Entry(ChangeKind.New, "Old feature")]),
            new("2026.12.07", new DateOnly(2026, 12, 7), [.. Enumerable.Range(1, 20).Select(i => Entry(ChangeKind.New, $"Feature {i}")), Entry(ChangeKind.Improved, "Better"), Entry(ChangeKind.New, null)]),
            new("2026.12.06", new DateOnly(2026, 12, 6), [Entry(ChangeKind.Fixed, "Only a fix")]),
        };

        var days = LiveList.ByDay(versions);

        Assert.Equal([new DateOnly(2026, 12, 7), new DateOnly(2026, 6, 29)], days.Select(d => d.Date));
        Assert.Equal(20, days[0].Titles.Count);
        Assert.Equal("Feature 1", days[0].Titles[0]);
        Assert.Equal(["Old feature"], days[1].Titles);
    }

    [Fact]
    public async Task Page_ShowsEveryLiveFeature_ByDay_NewestDayOpen()
    {
        await using var baseFactory = new ProfileTestFactory(new FakeRecipeQuery(), new ProfileStore(Path.Combine(_dir, "profiles.json")));
        await using var factory = baseFactory.WithWebHostBuilder(b => b.ConfigureServices(s =>
                s.AddHttpClient(RoadmapSource.ClientName).ConfigurePrimaryHttpMessageHandler(() => new FakeGitHub())));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var days = LiveList.ByDay(NewsCatalog.Shared.Versions(UiLanguage.German));
        var total = days.Sum(d => d.Titles.Count);
        Assert.True(days.Count > 1, "The shipped changelog has features on more than one day.");

        var html = await client.GetStringAsync(new Uri("/entwicklung?zeige=live", UriKind.Relative));

        var live = html[html.IndexOf("id=\"col-live\"", StringComparison.Ordinal)..];
        Assert.Contains($"Live<span class=\"roadmap__count\">{total}</span>", live, StringComparison.Ordinal);
        Assert.Equal(days.Count, live.Split("<details class=\"roadmap__all\"").Length - 1);
        Assert.Equal(1, live.Split("<details class=\"roadmap__all\" open").Length - 1);
        Assert.Contains(WebUtility.HtmlEncode(days[^1].Titles[^1]), live, StringComparison.Ordinal);
    }

    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "DAOlicious.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    private sealed class ManualClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Clients(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    /// <summary>Answers like raw.githubusercontent.com and the pulls API, or fails when down.</summary>
    private sealed class FakeGitHub : HttpMessageHandler
    {
        public bool Down { get; set; }

        public bool BacklogDown { get; set; }

        public int Calls { get; private set; }

        public string PullsAnswer { get; set; } = """
            [{"number": 29, "title": "Keep the review queue moving", "draft": false,
              "html_url": "https://github.com/owner/app/pull/29", "user": {"login": "Marvin-Mueller"},
              "head": {"ref": "claude/y", "repo": {"full_name": "Marvin-Mueller/DAOlicious"}},
              "labels": [{"name": "auto:needs-human"}]}]
            """;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            if (Down)
            {
                throw new HttpRequestException("offline");
            }

            if (BacklogDown && request.RequestUri!.Host == "raw.githubusercontent.com")
            {
                throw new HttpRequestException("backlog offline");
            }

            var body = request.RequestUri!.Host == "raw.githubusercontent.com"
                ? Ideas
                : PullsAnswer;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
        }
    }
}
