using System.Text.RegularExpressions;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;

namespace DAOlicious.Web.Tests;

/// <summary>Categories of a recipe: suggestion vs. own choice, cleaning, filter and "newest" order.</summary>
public sealed partial class RecipeTagsTests
{
    private static readonly RecipeListItem[] Recipes =
    [
        new("suppe", "Kürbissuppe", "", Verdict.Green, false, [], Tags: ["suppe"], AddedAt: "2026-12-01T10:00:00"),
        new("kuchen", "Apfelkuchen", "", Verdict.Green, false, [], Tags: ["backen", "dessert"], AddedAt: "2026-12-05T10:00:00"),
        new("alt", "Hähnchen", "", Verdict.Green, false, [], Tags: null, AddedAt: null),
    ];

    private static RecipeListView View(string query) =>
        RecipeListView.From(new QueryCollection(QueryHelpers.ParseQuery(query)));

    private static string[] Ids(RecipeListView view, Dictionary<string, RecipeExtras>? extras = null) =>
        [.. view.Apply(Recipes, extras ?? []).Select(r => r.Id)];

    [Fact]
    public void Category_FiltersBySuggestion() =>
        Assert.Equal(["kuchen"], Ids(View("?category=dessert")));

    [Fact]
    public void Category_OwnChoiceReplacesSuggestion()
    {
        var extras = new Dictionary<string, RecipeExtras> { ["suppe"] = new("suppe", Tags: ["Vorrat"]) };

        Assert.Empty(Ids(View("?category=suppe"), extras));
        Assert.Equal(["suppe"], Ids(View("?category=vorrat"), extras));
    }

    [Fact]
    public void Newest_PutsLatestFirst_UnknownLast() =>
        Assert.Equal(["kuchen", "suppe", "alt"], Ids(View("?sort=neu")));

    [Fact]
    public void Url_RoundTripsCategoryAndNewest()
    {
        var view = new RecipeListView(Sort: RecipeSort.Newest, Category: "Grill Abend");

        Assert.Equal(view, View(view.Url()[RecipeListView.Page.Length..]));
        Assert.Equal(1, view.FilterCount);
        Assert.Null(view.WithoutFilters().Category);
    }

    [Fact]
    public void Clean_TrimsDeduplicatesAndPutsFixedKeysFirst() =>
        Assert.Equal(
            ["suppe", "dessert", "Grill Abend"],
            RecipeTags.Clean(["  Grill   Abend ", "dessert", "", null, "grill abend", "suppe"]));

    [Fact]
    public void Clean_CutsLongWordsAndLimitsCount()
    {
        var many = Enumerable.Range(0, 20).Select(i => $"wort{i}").Prepend(new string('x', 50));

        var cleaned = RecipeTags.Clean(many);

        Assert.Equal(RecipeTags.MaxCount, cleaned.Count);
        Assert.Equal(RecipeTags.MaxLength, cleaned[0].Length);
    }

    [Fact]
    public void InUse_ListsFixedInMenuOrderThenOwn()
    {
        var extras = new Dictionary<string, RecipeExtras> { ["alt"] = new("alt", Tags: ["Vorrat"]) };

        Assert.Equal(["suppe", "dessert", "backen", "Vorrat"], RecipeTags.InUse(Recipes, extras));
    }

    [Fact]
    public void Categories_MatchTheIngestList()
    {
        var python = File.ReadAllText(Path.Combine(RepoRoot(), "ingest", "daolicious_ingest", "categorize.py"));
        var block = CategoriesPattern().Match(python).Groups[1].Value;

        Assert.Equal([.. QuotedPattern().Matches(block).Select(m => m.Groups[1].Value)], RecipeTags.Categories);
    }

    [Fact]
    public void EveryCategory_HasItsOwnText() =>
        Assert.All(RecipeTags.Categories, c => Assert.NotEqual(Localization.TextRef.RawKey, RecipeTags.Label(c).Key));

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "ingest")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("repo root not found");
    }

    [GeneratedRegex(@"CATEGORIES[^=]*=\s*\(([^)]*)\)")]
    private static partial Regex CategoriesPattern();

    [GeneratedRegex("\"([a-z]+)\"")]
    private static partial Regex QuotedPattern();
}
