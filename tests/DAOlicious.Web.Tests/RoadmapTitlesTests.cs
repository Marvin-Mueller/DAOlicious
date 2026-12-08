using System.Text.RegularExpressions;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Roadmap;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Roadmap titles in the reader's language (ADR 0022): optional translations per backlog
/// slug, the English original as fallback, never a title in another language.
/// </summary>
public sealed partial class RoadmapTitlesTests
{
    private static readonly Uri Repo = new("https://github.com/owner/app");

    private static readonly RoadmapTitles Titles = RoadmapTitles.Load(code => code switch
    {
        "de" => """{ "today-card": "Heute auf einen Blick", "big-dish": "Große Pfanne", "blank": " " }""",
        "es" => """{ "today-card": "Hoy de un vistazo" }""",
        "gsw-zh" => """{ "big-dish": "Grossi Pfanne" }""",
        _ => null,
    });

    [Theory]
    [InlineData("de", "Heute auf einen Blick")]
    [InlineData("es", "Hoy de un vistazo")]
    [InlineData("en", "Today at a glance")]
    [InlineData("de-CH", "Heute auf einen Blick")]
    [InlineData("gsw-be", "Heute auf einen Blick")]
    public void For_UsesTheTranslation_OrTheEnglishOriginal(string code, string expected) =>
        Assert.Equal(expected, Titles.For(UiLanguage.Find(code)!, "today-card", "Today at a glance"));

    [Theory]
    [InlineData("de", "Große Pfanne")]
    [InlineData("de-CH", "Grosse Pfanne")]
    [InlineData("gsw-zh", "Grossi Pfanne")]
    [InlineData("gsw-be", "Grosse Pfanne")]
    public void SwissVariants_FallBackToGerman_WithSs(string code, string expected) =>
        Assert.Equal(expected, Titles.For(UiLanguage.Find(code)!, "big-dish", "Big dish"));

    [Fact]
    public void Spanish_NeverFallsBackToGerman()
    {
        Assert.Equal("Big dish", Titles.For(UiLanguage.Spanish, "big-dish", "Big dish"));
    }

    [Theory]
    [InlineData("unknown-slug")]
    [InlineData("")]
    [InlineData("blank")]
    public void MissingOrEmpty_KeepsTheOriginal(string slug) =>
        Assert.Equal("Original", Titles.For(UiLanguage.German, slug, "Original"));

    [Fact]
    public void Board_KnowsTheSlugOfEveryAutoPull()
    {
        PullRequestInfo[] pulls =
        [
            new(1, "Today card", true, BacklogParser.PullUrl(Repo, 1), "auto/today-card", ["auto:in-progress"]),
            new(2, "Adopted", false, BacklogParser.PullUrl(Repo, 2), "auto/adopt-30-settings-tidy", []),
            new(3, "Manual", false, BacklogParser.PullUrl(Repo, 3), "claude/project-thread-x", []),
        ];

        var board = RoadmapBoard.Build(null, pulls, Repo);

        Assert.Equal(
            ["today-card", "settings-tidy", ""],
            board.InProgress.OrderBy(w => w.Number).Select(w => w.Slug));
    }

    [Fact]
    public void EmbeddedFiles_HoldOnlySlugsAndTitles()
    {
        foreach (var lang in UiLanguage.All)
        {
            foreach (var (slug, title) in RoadmapTitles.ReadFile(lang))
            {
                Assert.Matches(SlugRegex(), slug);
                Assert.False(string.IsNullOrWhiteSpace(title), $"{lang.Code}: {slug}");
                Assert.DoesNotContain("**", title, StringComparison.Ordinal);
            }
        }

        Assert.Equal("Hülsenfrüchte", RoadmapTitles.Shared.For(UiLanguage.German, "legumes", "Legumes"));
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex SlugRegex();
}
