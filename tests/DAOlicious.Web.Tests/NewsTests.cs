using System.Net;
using DAOlicious.Web.Localization;
using DAOlicious.Web.News;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>
/// "News" and tours: changelog parsing, the CI gate that keeps the English (CHANGELOG.md)
/// and Spanish changelogs and the tour markers in step with the German one
/// (Locales/changelog/de.md, the source of keys), "seen" logic and the rendered hint.
/// </summary>
public sealed class NewsTests : IDisposable
{
    private const string Sample = """
        # Was ist neu

        Intro text.
        - not an entry

        ## 2026.12.08

        ### Neu
        - **Rundgang**: Erster Satz
          mit Fortsetzung. <!-- tour:start -->
        - Ohne Titel mit `Code`.

        ### Technik
        - Wird nie gezeigt.

        ## 2026.12.07.2

        ### Behoben
        - Straße repariert.

        ## Unreleased

        ### Neu
        - Gehört zu keiner Version.
        """;

    /// <summary>The first-visit setup comes first; these tests are about what follows.</summary>
    private const string Confirmed = $"{FirstSetup.Cookie}=spaeter";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-news-" + Guid.NewGuid().ToString("N"));
    private readonly ProfileTestFactory _factory;
    private readonly HttpClient _client;

    public NewsTests()
    {
        _factory = new ProfileTestFactory(new FakeRecipeQuery(), new ProfileStore(Path.Combine(_dir, "profiles.json")));
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void Parser_ReadsVersionsGroupsTitlesAndTours()
    {
        var versions = ChangelogParser.Parse(Sample);

        Assert.Equal(["2026.12.08", "2026.12.07.2"], versions.Select(v => v.Version));
        Assert.Equal(new DateOnly(2026, 12, 7), versions[1].Date);
        var first = versions[0].Entries;
        Assert.Equal(2, first.Count); // "Technik" left out
        Assert.Equal("Rundgang", first[0].Title);
        Assert.Equal("Erster Satz mit Fortsetzung.", first[0].Text);
        Assert.Equal("start", first[0].Tour);
        Assert.Null(first[1].Title);
        Assert.Equal("Ohne Titel mit Code.", first[1].Text);
        Assert.Equal(ChangeKind.Fixed, versions[1].Entries.Single().Kind);
    }

    [Fact]
    public void Parser_LeavesOutTechnical_InTheEnglishChangelog()
    {
        const string english = """
            ## 2026.12.08

            ### New
            - **Tour**: Shown.

            ### Technical
            - Never shown.
            """;

        var entry = Assert.Single(Assert.Single(ChangelogParser.Parse(english)).Entries);
        Assert.Equal(ChangeKind.New, entry.Kind);
        Assert.Equal("Tour", entry.Title);
    }

    [Fact]
    public void Keys_ComeFromGerman_InEveryLanguage()
    {
        var german = NewsCatalog.Shared.Versions(UiLanguage.German).SelectMany(v => v.Entries).Select(e => e.Key);

        Assert.All(NewsCatalog.TranslatedCodes, code =>
        {
            var language = UiLanguage.All.Single(l => l.Code == code);
            Assert.Equal(german, NewsCatalog.Shared.Versions(language).SelectMany(v => v.Entries).Select(e => e.Key));
        });
    }

    [Theory]
    [InlineData("2026.12.07", "2026.12.07.2", -1)]
    [InlineData("2026.12.08", "2026.12.07.5", 1)]
    [InlineData("2026.12.07", "2026.12.07", 0)]
    public void Versions_AreOrdered(string a, string b, int sign) =>
        Assert.Equal(sign, Math.Sign(ChangelogParser.Compare(a, b)));

    [Fact]
    public void Unseen_IsNewerVersions_PlusEntriesAddedToTheSeenVersion()
    {
        var catalog = NewsCatalog.Load(code => code == "de" ? Sample : null);
        var de = catalog.Versions(UiLanguage.German);
        var oneKnown = new SeenMarker("2026.12.08", new HashSet<string> { de[0].Entries[0].Key });

        Assert.Equal(3, catalog.Unseen(UiLanguage.German, new SeenMarker("2026.12.07", new HashSet<string>())).Count);
        Assert.Equal(de[0].Entries[1].Key, Assert.Single(catalog.Unseen(UiLanguage.German, oneKnown)).Key);
        Assert.Empty(catalog.Unseen(UiLanguage.German, new SeenMarker(catalog.Latest!, catalog.LatestKeys.ToHashSet())));
        Assert.Empty(catalog.Unseen(UiLanguage.German, new SeenMarker("2027.01.01", new HashSet<string>())));
    }

    [Fact]
    public void SwissVariants_WriteSs()
    {
        var catalog = NewsCatalog.Load(code => code == "de" ? Sample : null);

        Assert.Equal("Strasse repariert.", catalog.Versions(UiLanguage.Zurich)[1].Entries[0].Text);
        Assert.Equal("Straße repariert.", catalog.Versions(UiLanguage.German)[1].Entries[0].Text);
    }

    [Theory]
    [InlineData("2026.12.07~a1b2c3.d4e5f6", "2026.12.07", 2)]
    [InlineData("2026.12.07", "2026.12.07", 0)]
    [InlineData("2026.12.07~<script>.a1b2c3", "2026.12.07", 1)]
    public void SeenMarker_RoundTrips(string cookie, string version, int keys)
    {
        var marker = SeenMarker.Parse(cookie)!;

        Assert.Equal(version, marker.Version);
        Assert.Equal(keys, marker.Keys.Count);
        Assert.Equal(marker, SeenMarker.Parse(marker.Serialize()), new MarkerComparer());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("garbage")]
    public void SeenMarker_Unknown_IsFirstVisit(string? cookie) => Assert.Null(SeenMarker.Parse(cookie));

    // ---- changelog.d fragments (ADR 0023) ------------------------------------------

    private const string Fragment = """
        ---
        kind: new
        tour: start
        ---

        ## en
        **Fresh**: First line
        and second line.

        ## de
        **Frisch**: Erste Zeile
        und zweite.

        ## es
        **Fresco**: Primera línea.
        """;

    [Fact]
    public void Fragment_Parses_KindTourAndJoinedText()
    {
        var f = ChangelogFragment.Parse("fresh", Fragment);

        Assert.Equal("new", f.Kind);
        Assert.Equal("start", f.Tour);
        Assert.Equal("**Frisch**: Erste Zeile und zweite.", f.Text["de"]);
    }

    [Fact]
    public void Fragment_WithSpot_BecomesASpotEntry()
    {
        var f = ChangelogFragment.Parse("spot", Fragment.Replace("tour: start", "spot: /week plan-fill", StringComparison.Ordinal));
        var de = ChangelogParser.Parse(ChangelogFragment.Merge("# DE\n", "de", [f], new DateOnly(2026, 12, 8)));

        var entry = Assert.Single(de.Single().Entries);
        Assert.Null(entry.Tour);
        Assert.Equal(new ChangeSpot("/week", "plan-fill"), entry.Spot);
    }

    [Theory]
    [InlineData("---\nkind: shiny\n---\n## en\nx")]
    [InlineData("---\nkind: new\n---\n## en\n**A**: x\n## de\n**B**: y")]
    public void Fragment_Malformed_NamesTheFile(string text)
    {
        var ex = Assert.Throws<FormatException>(() => ChangelogFragment.Parse("broken", text));
        Assert.Contains("changelog.d/broken.md", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Fragment_Technical_NeedsOnlyEnglish_AndStaysOutOfTheApp()
    {
        var f = ChangelogFragment.Parse("tech", "---\nkind: technical\n---\n## en\nRefactoring.");
        var de = ChangelogFragment.Merge(Sample, "de", [f], new DateOnly(2026, 12, 8));

        Assert.Equal(Sample.Replace("\r", "", StringComparison.Ordinal), de);
        Assert.Contains("### Technical\n- Refactoring.", ChangelogFragment.Merge("## 2026.12.08\n", "en", [f], new DateOnly(2026, 12, 8)), StringComparison.Ordinal);
    }

    [Fact]
    public void Fragments_MergeOnTopOfTheirDay_NewestFirst_AndCreateMissingVersions()
    {
        var older = ChangelogFragment.Parse("older", Fragment.Replace("Frisch", "Alt", StringComparison.Ordinal), new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero));
        var newer = ChangelogFragment.Parse("newer", Fragment, new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero));
        var fixedLater = ChangelogFragment.Parse("fix", "---\nkind: fixed\n---\n## en\nx\n## de\nRepariert.\n## es\ny");

        var versions = ChangelogParser.Parse(ChangelogFragment.Merge(Sample, "de", [newer, fixedLater, older], new DateOnly(2026, 12, 9)));

        Assert.Equal(["2026.12.09", "2026.12.08", "2026.12.07.2"], versions.Select(v => v.Version));
        Assert.Equal("Repariert.", Assert.Single(versions[0].Of(ChangeKind.Fixed)).Text);
        Assert.Equal(["Frisch", "Alt", "Rundgang", null], versions[1].Of(ChangeKind.New).Select(e => e.Title));
        Assert.Equal("start", versions[1].Entries[0].Tour);
    }

    [Fact]
    public void Fragments_AddAMissingGroup_InGroupOrder()
    {
        var improved = ChangelogFragment.Parse("better", "---\nkind: improved\n---\n## en\nx\n## de\nBesser.\n## es\ny");

        var merged = ChangelogFragment.Merge(Sample, "de", [improved], new DateOnly(2026, 12, 7));
        var day = ChangelogParser.Parse(merged).Single(v => v.Version == "2026.12.07");

        Assert.Equal([ChangeKind.Improved], day.Entries.Select(e => e.Kind));
        Assert.Contains("## 2026.12.07\n\n### Verbessert\n- Besser.", merged, StringComparison.Ordinal);
    }

    [Fact]
    public void Fragments_InTheRepo_AreWellFormed() => Assert.NotEmpty(NewsCatalog.EmbeddedFragments);

    // ---- CI gate on the real files -------------------------------------------------

    [Fact]
    public void Changelog_HasUserFacingVersions_AndEveryNewEntryHasATitle()
    {
        var de = NewsCatalog.Shared.Versions(UiLanguage.German);

        Assert.NotEmpty(de);
        Assert.Empty(de.SelectMany(v => v.Of(ChangeKind.New).Where(e => e.Title is null).Select(e => $"{v.Version}: {e.Text}")));
    }

    [Fact]
    public void Changelog_KeysAreUnique()
    {
        var keys = NewsCatalog.Shared.Versions(UiLanguage.German).SelectMany(v => v.Entries).Select(e => e.Key).ToList();

        Assert.Equal(keys.Count, keys.Distinct(StringComparer.Ordinal).Count());
    }

    [Theory]
    [InlineData("en")]
    [InlineData("es")]
    public void Translation_MatchesGerman_VersionByVersion(string code)
    {
        var de = ChangelogParser.Parse(NewsCatalog.ReadEmbedded("de"));
        var tr = ChangelogParser.Parse(NewsCatalog.ReadEmbedded(code)).ToDictionary(v => v.Version);
        var problems = new List<string>();

        foreach (var v in de)
        {
            if (!tr.TryGetValue(v.Version, out var t))
            {
                problems.Add($"{code}: version {v.Version} missing");
                continue;
            }

            foreach (var kind in Enum.GetValues<ChangeKind>())
            {
                var (a, b) = (v.Of(kind).ToList(), t.Of(kind).ToList());
                if (a.Count != b.Count)
                {
                    problems.Add($"{code} {v.Version} {kind}: {b.Count} entries, German has {a.Count}");
                }
                else if (a.Zip(b).Any(p => (p.First.Title is null) != (p.Second.Title is null)))
                {
                    problems.Add($"{code} {v.Version} {kind}: titles do not line up");
                }
            }
        }

        problems.AddRange(tr.Keys.Except(de.Select(v => v.Version)).Select(v => $"{code}: version {v} not in Locales/changelog/de.md"));
        Assert.Empty(problems);
    }

    [Fact]
    public void TourMarkers_PointAtExistingTours()
    {
        var unknown = NewsCatalog.Shared.Versions(UiLanguage.German)
            .SelectMany(v => v.Entries)
            .Where(e => e.Tour is not null && Tours.Find(e.Tour) is null)
            .Select(e => e.Tour);

        Assert.Empty(unknown);
    }

    [Fact]
    public void TourTargets_ExistInTheMarkup()
    {
        var markup = string.Join('\n', ((string[])["DAOlicious.Web", "DAOlicious.UI"])
            .SelectMany(project => Directory.EnumerateFiles(Path.Combine(FindRoot(), "src", project, "Components"), "*.razor", SearchOption.AllDirectories))
            .Select(File.ReadAllText));
        // data-tour="name" directly, or the name passed to a component that writes data-tour.
        var missing = Tours.All.SelectMany(t => t.Steps).Select(s => s.Target).Distinct()
            .Where(t => !markup.Contains($"\"{t}\"", StringComparison.Ordinal))
            .ToList();
        Assert.Empty(missing);
    }

    [Fact]
    public void ToursJson_IsLocalized_AndSafeInsideScript()
    {
        var json = Tours.Json(Texts.For(UiLanguage.English));

        Assert.Contains("\"next\":\"Next\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("<", json, StringComparison.Ordinal);
        Assert.Contains("\"einkauf\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void NewsHref_ChainsToursAndSpots_NewFirst_GroupedByPage()
    {
        ChangeEntry[] entries =
        [
            new("aaa111", ChangeKind.Improved, null, "Besser.", null, new ChangeSpot("/shopping", null)),
            new("bbb222", ChangeKind.New, "Liste", "Neu.", "einkauf"),
            new("ccc333", ChangeKind.New, "Ohne", "Nichts.", null),
            new("ddd444", ChangeKind.New, "Rezept", "Drucken.", null, new ChangeSpot("/recipe/*", null)),
            new("eee555", ChangeKind.New, "Gast", "Gäste.", "heute-fuer"),
            new("fff666", ChangeKind.New, "Zweimal", "Doppelt.", "einkauf"),
        ];

        Assert.Equal("/shopping?tour=einkauf,n-aaa111,n-ddd444,heute-fuer&new=1", Tours.NewsHref(entries));
        Assert.Equal("/?tour=n-ddd444&new=1", Tours.NewsHref([entries[3]]));
        Assert.Null(Tours.NewsHref([entries[2]]));
    }

    [Fact]
    public void NewsHref_TakesAtMostMaxNewsItems()
    {
        var entries = Enumerable.Range(0, 10).Select(i => new ChangeEntry($"k{i:00000}", ChangeKind.New, $"T{i}", "x", null, new ChangeSpot("/", null)));

        var href = Tours.NewsHref(entries)!;

        Assert.Equal(Tours.MaxNewsItems, href[(href.IndexOf('=', StringComparison.Ordinal) + 1)..href.IndexOf('&', StringComparison.Ordinal)].Split(',').Length);
    }

    [Fact]
    public void Parser_ReadsSpots()
    {
        var entry = ChangelogParser.Parse("## 2026.12.08\n\n### Neu\n- **Drucken**: Auf der Rezeptseite.\n  Weiter. <!-- spot:/recipe/* -->\n- **Teilen**: Oben. <!-- spot:/shopping shop-share -->\n")[0].Entries;

        Assert.Equal(new ChangeSpot("/recipe/*", null), entry[0].Spot);
        Assert.Equal("Auf der Rezeptseite. Weiter.", entry[0].Text);
        Assert.Equal(new ChangeSpot("/shopping", "shop-share"), entry[1].Spot);
    }

    /// <summary>
    /// Every new feature can be shown: "What's new" starts a tour, never only the changelog.
    /// Older versions are exempt.
    /// </summary>
    [Fact]
    public void EveryNewFeature_HasATourOrASpot()
    {
        var bare = NewsCatalog.Shared.Versions(UiLanguage.German)
            .Where(v => ChangelogParser.Compare(v.Version, "2026.12.07") >= 0)
            .SelectMany(v => v.Of(ChangeKind.New))
            .Where(e => e.Tour is null && e.Spot is null)
            .Select(e => e.Title);

        Assert.Empty(bare);
    }

    /// <summary>
    /// From changelog fragments on, improvements need a tour or a spot as well: an update
    /// with only improvements would otherwise leave the hint without a tour to start.
    /// </summary>
    [Fact]
    public void EveryNewOrImprovedFragment_HasATourOrASpot()
    {
        var bare = NewsCatalog.EmbeddedFragments
            .Where(f => f.Kind is "new" or "improved" && f.Tour is null && f.Spot is null)
            .Select(f => f.Name);

        Assert.Empty(bare);
    }

    /// <summary>
    /// Each spot's page exists and its target is on that page: in the page file or in a
    /// component the page uses directly (one level, enough for RecipeFinder and the like).
    /// </summary>
    [Fact]
    public void Spots_PointAtExistingPagesAndTargets()
    {
        // Shared components (ADR 0084) carry targets too.
        string[] projects = ["DAOlicious.Web", "DAOlicious.UI"];
        var files = projects.SelectMany(p => Directory.EnumerateFiles(Path.Combine(FindRoot(), "src", p, "Components"), "*.razor", SearchOption.AllDirectories))
            .ToDictionary(f => Path.GetFileNameWithoutExtension(f), File.ReadAllText, StringComparer.Ordinal);
        var spots = NewsCatalog.Shared.Versions(UiLanguage.German).SelectMany(v => v.Entries).Select(e => e.Spot).OfType<ChangeSpot>().Distinct();

        var problems = new List<string>();
        foreach (var spot in spots)
        {
            // "/recipe/*" needs a route with one parameter below it; any other path its own @page.
            var route = spot.Path.EndsWith("/*", StringComparison.Ordinal)
                ? new System.Text.RegularExpressions.Regex($"@page \"{System.Text.RegularExpressions.Regex.Escape(spot.Path[..^1])}\\{{[^}}/]+\\}}\"")
                : new System.Text.RegularExpressions.Regex($"@page \"{System.Text.RegularExpressions.Regex.Escape(spot.Path)}\"");
            var page = files.Values.FirstOrDefault(route.IsMatch);
            if (page is null)
            {
                problems.Add($"no page for {spot.Path}");
                continue;
            }

            // The page and the components it renders, also nested ones (help: page > settings > articles).
            var markup = page;
            for (var depth = 0; depth < 3; depth++)
            {
                var current = markup;
                markup = page + string.Concat(files.Where(f => current.Contains($"<{f.Key}", StringComparison.Ordinal)).Select(f => f.Value));
            }

            // A tour target attribute or parameter, also inside an expression like Tour="@(first ? "x" : null)";
            // not any quoted word (an icon named "filter" is no target).
            if (spot.Target is { } target
                && !System.Text.RegularExpressions.Regex.IsMatch(markup, $"(data-tour|Tour)=\"(@\\([^\n]*?\")?{System.Text.RegularExpressions.Regex.Escape(target)}\""))
            {
                problems.Add($"{target} not on {spot.Path}");
            }
        }

        Assert.Empty(problems);
    }

    [Fact]
    public void ToursJson_HasSpotStepsOnlyWhenAsked()
    {
        var spotted = NewsCatalog.Shared.Versions(UiLanguage.German).SelectMany(v => v.Entries).First(e => e is { Spot: not null, Tour: null });
        var id = Tours.SpotId(spotted);
        var t = Texts.For(UiLanguage.German);

        Assert.DoesNotContain($"\"{id}\"", Tours.Json(t), StringComparison.Ordinal);
        Assert.Contains($"\"{id}\"", Tours.Json(t, $"einkauf,{id}"), StringComparison.Ordinal);
    }

    [Fact]
    public void ToursJson_HasTheAllNewsLabel()
    {
        Assert.Contains("\"news\":\"All news\"", Tours.Json(Texts.For(UiLanguage.English)), StringComparison.Ordinal);
    }

    // ---- Endpoints and rendering ---------------------------------------------------

    [Fact]
    public async Task Seen_SetsMarkerOfLatestVersion_AndRedirects()
    {
        var resp = await _client.GetAsync(new Uri("/news/seen?returnUrl=%2Fnews", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("/news", resp.Headers.Location?.OriginalString);
        var cookie = Assert.Single(resp.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith($"{NewsPreference.SeenCookie}={NewsCatalog.Shared.Latest}~", cookie, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/news/hint?returnUrl=%2Fprofile", "dao-news-hint=aus")]
    [InlineData("/news/hint?on=1&returnUrl=%2Fprofile", "expires=Thu, 01 Jan 1970")]
    public async Task HintSwitch_SetsOrClearsCookie(string url, string expected)
    {
        var resp = await _client.GetAsync(new Uri(url, UriKind.Relative));

        Assert.Contains(expected, Assert.Single(resp.Headers.GetValues("Set-Cookie")), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Seen_RejectsForeignReturnUrl()
    {
        var resp = await _client.GetAsync(new Uri("/news/seen?returnUrl=https%3A%2F%2Fevil.example", UriKind.Relative));

        Assert.Equal("/", resp.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task FirstVisit_ShowsNoCard()
    {
        var html = await Get("/", Confirmed);

        Assert.DoesNotContain("news-hint", html, StringComparison.Ordinal);
        Assert.DoesNotContain("tour%3Dstart", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AfterAnUpdate_ShowsWhatIsNew()
    {
        var html = await Get("/", $"{Confirmed}; {NewsPreference.SeenCookie}=2026.01.01");

        Assert.Contains("news-hint__badge", html, StringComparison.Ordinal);
        // The hint lists the newest unseen "New" titles; the latest version may have none.
        var newest = NewsCatalog.Shared.Versions(UiLanguage.German).SelectMany(v => v.Of(ChangeKind.New)).First(e => e.Title is not null);
        Assert.Contains(newest.Title!, html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AfterAnUpdate_ShowMeStartsTheToursOfTheNewFeatures_AndLinksAllNews()
    {
        var html = await Get("/", $"{Confirmed}; {NewsPreference.SeenCookie}=2026.01.01");
        var href = Tours.NewsHref(NewsCatalog.Shared.Unseen(UiLanguage.German, SeenMarker.Parse("2026.01.01")!));

        Assert.NotNull(href);
        Assert.Contains(Uri.EscapeDataString(href), html, StringComparison.Ordinal);
        Assert.Contains("news-hint__all", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task NoHint_WhenAllSeen_OrSwitchedOff(bool seenAll, bool off)
    {
        var news = NewsCatalog.Shared;
        var seen = seenAll
            ? new SeenMarker(news.Latest!, news.LatestKeys.ToHashSet()).Serialize()
            : "2026.01.01";
        var cookie = $"{Confirmed}; {NewsPreference.SeenCookie}={seen}" + (off ? $"; {NewsPreference.HintCookie}=aus" : "");

        Assert.DoesNotContain("class=\"news-hint\"", await Get("/", cookie), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("de", "Neuigkeiten")]
    [InlineData("en", "News")]
    [InlineData("es", "Novedades")]
    public async Task NewsPage_ListsEntries_InTheReadersLanguage(string lang, string title)
    {
        var html = await Get("/news", $"dao-lang={lang}");

        Assert.Contains($"<h1 class=\"page-title\">{title}</h1>", html, StringComparison.Ordinal);
        Assert.Contains("?tour=einkauf", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Dependabot", html, StringComparison.Ordinal); // "Technical" stays out
    }

    [Fact]
    public async Task HelpPage_OffersEveryTour_AndTheSwitch()
    {
        var html = await Get("/help", $"{NewsPreference.ToursCookie}=start");

        Assert.All(Tours.All, t => Assert.Contains($"href=\"{t.StartPath}?tour={t.Id}\"", html, StringComparison.Ordinal));
        Assert.Contains("id=\"news-hint-toggle\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"dao-tours\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HelpPage_ShowsTheRunningVersion_AndLinksToNews()
    {
        var html = await Get("/help", "dao-lang=en");

        Assert.Contains($">Version {NewsCatalog.Shared.Latest} · dev</span>", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"/news\" class=\"row", html, StringComparison.Ordinal);
    }

    private async Task<string> Get(string url, string? cookie)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        if (cookie is not null)
        {
            req.Headers.Add("Cookie", cookie);
        }

        return await (await _client.SendAsync(req)).Content.ReadAsStringAsync();
    }

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "DAOlicious.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    private sealed class MarkerComparer : IEqualityComparer<SeenMarker?>
    {
        public bool Equals(SeenMarker? x, SeenMarker? y) =>
            x is null || y is null ? x is null && y is null : x.Version == y.Version && x.Keys.SetEquals(y.Keys);

        public int GetHashCode(SeenMarker? obj) => obj?.Version.GetHashCode(StringComparison.Ordinal) ?? 0;
    }
}
