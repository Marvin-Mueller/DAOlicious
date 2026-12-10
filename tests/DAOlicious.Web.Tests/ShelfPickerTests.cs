using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>Photo shelves and category tiles on the recipe list (wish 49h).</summary>
public sealed class ShelfPickerTests
{
    private static readonly DateOnly Today = new(2026, 12, 10);
    private static readonly Dictionary<string, RecipeExtras> NoExtras = [];

    private static RecipeListItem Recipe(
        string id, Verdict verdict = Verdict.Green, int? minutes = null, bool photo = true, int? seasonMask = null,
        IReadOnlyList<string>? tags = null, IReadOnlyList<string>? unknown = null) =>
        new(id, id, $"https://example.org/{id}", verdict, verdict == Verdict.Red, [],
            ImagePath: photo ? $"/recipe-images/{id}.jpg" : null, TotalTimeMinutes: minutes, Tags: tags ?? [],
            Season: seasonMask is null ? null : new RecipeSeason(seasonMask, new Dictionary<int, int>()), Unchecked: unknown);

    private static RecipeShelf? Shelf(IReadOnlyList<RecipeShelf> shelves, ShelfKind kind) => shelves.FirstOrDefault(s => s.Kind == kind);

    [Fact]
    public void Shows_only_on_the_plain_list()
    {
        Assert.True(ShelfPicker.Shows(new RecipeListView()));
        Assert.True(ShelfPicker.Shows(new RecipeListView(ShowRed: true)));
        Assert.False(ShelfPicker.Shows(new RecipeListView(Query: "suppe")));
        Assert.False(ShelfPicker.Shows(new RecipeListView(MaxMinutes: 30)));
        Assert.False(ShelfPicker.Shows(new RecipeListView(Sort: RecipeSort.Newest)));
    }

    [Fact]
    public void Fits_takes_only_checked_green_recipes_with_a_photo_in_list_order()
    {
        RecipeListItem[] list =
        [
            Recipe("a"), Recipe("b", photo: false), Recipe("c", Verdict.Yellow), Recipe("d", unknown: ["pfeffer"]),
            Recipe("e"), Recipe("f"),
        ];

        var fits = Shelf(ShelfPicker.Pick(list, new RecipeListView(), 12, [], Today), ShelfKind.Fits);

        Assert.NotNull(fits);
        Assert.Equal(["a", "e", "f"], fits.Recipes.Select(r => r.Id));
        Assert.Equal("#" + ShelfPicker.ListAnchor, fits.More);
    }

    [Fact]
    public void A_shelf_with_too_few_photos_is_left_out_and_red_never_shows()
    {
        RecipeListItem[] list = [Recipe("a", minutes: 20), Recipe("b", minutes: 25, photo: false), Recipe("c", Verdict.Red, minutes: 10), Recipe("d", minutes: 90)];

        var shelves = ShelfPicker.Pick(list, new RecipeListView(ShowRed: true), 12, [], Today);

        Assert.Null(Shelf(shelves, ShelfKind.Quick));
        Assert.DoesNotContain(shelves.SelectMany(s => s.Recipes), r => r.Verdict == Verdict.Red);
    }

    [Fact]
    public void Quick_and_season_link_to_the_same_filter_of_the_full_list()
    {
        var december = SeasonMask.Of([12]);
        RecipeListItem[] list =
        [
            Recipe("a", minutes: 15, seasonMask: december), Recipe("b", Verdict.Yellow, minutes: 30, seasonMask: december),
            Recipe("c", minutes: 30, seasonMask: december), Recipe("d", minutes: 31, seasonMask: SeasonMask.Of([6])),
        ];

        var shelves = ShelfPicker.Pick(list, new RecipeListView(), 12, [], Today);

        var quick = Shelf(shelves, ShelfKind.Quick);
        Assert.NotNull(quick);
        Assert.Equal(["a", "b", "c"], quick.Recipes.Select(r => r.Id));
        Assert.Equal(new RecipeListView(MaxMinutes: ShelfPicker.QuickMinutes).Url(), quick.More);
        var season = Shelf(shelves, ShelfKind.Season);
        Assert.NotNull(season);
        Assert.Equal(["a", "b", "c"], season.Recipes.Select(r => r.Id));
        Assert.Equal(new RecipeListView(OnlyInSeason: true).Url(), season.More);
    }

    [Fact]
    public void Lately_lists_past_planned_dishes_newest_first_once_each()
    {
        RecipeListItem[] list = [Recipe("a"), Recipe("b"), Recipe("c"), Recipe("d"), Recipe("old")];
        PlannedMeal[] plan =
        [
            new("1", Today.AddDays(-3), MealSlot.Dinner, "a", "a", ""),
            new("2", Today.AddDays(-1), MealSlot.Dinner, "b", "b", ""),
            new("3", Today.AddDays(-2), MealSlot.Lunch, "c", "c", ""),
            new("4", Today.AddDays(-1), MealSlot.Lunch, "a", "a", ""),
            new("5", Today, MealSlot.Dinner, "d", "d", ""),
            new("6", Today.AddDays(-ShelfPicker.LatelyDays - 1), MealSlot.Dinner, "old", "old", ""),
            new("7", Today.AddDays(-1), MealSlot.Dinner, "missing", "gone", ""),
        ];

        var lately = Shelf(ShelfPicker.Pick(list, new RecipeListView(), 12, plan, Today), ShelfKind.Lately);

        Assert.NotNull(lately);
        Assert.Equal(["b", "a", "c"], lately.Recipes.Select(r => r.Id));
        Assert.Null(lately.More);
    }

    [Fact]
    public void A_shelf_holds_at_most_the_card_limit()
    {
        var list = Enumerable.Range(0, ShelfPicker.MaxCards + 5).Select(i => Recipe($"r{i}")).ToList();

        var fits = Shelf(ShelfPicker.Pick(list, new RecipeListView(), 12, [], Today), ShelfKind.Fits);

        Assert.Equal(ShelfPicker.MaxCards, fits?.Recipes.Count);
    }

    [Fact]
    public void Tiles_give_each_category_a_different_photo_where_possible()
    {
        RecipeListItem[] list =
        [
            Recipe("soup1", tags: ["suppe", "hauptgericht"]), Recipe("soup2", tags: ["suppe"]),
            Recipe("main", tags: ["hauptgericht"]), Recipe("nophoto", photo: false, tags: ["dessert"]),
        ];

        var tiles = ShelfPicker.Tiles(list, NoExtras);

        Assert.Equal(["suppe", "hauptgericht"], tiles.Select(t => t.Tag));
        Assert.Equal("soup1", tiles[0].Cover.Id);
        Assert.Equal("main", tiles[1].Cover.Id);
        Assert.Equal(2, tiles[0].Count);
    }

    [Fact]
    public void Tiles_follow_the_households_own_categories_and_need_two()
    {
        RecipeListItem[] list = [Recipe("a", tags: ["suppe"]), Recipe("b", tags: ["suppe"])];
        var extras = new Dictionary<string, RecipeExtras> { ["b"] = new("b", Tags: ["Sonntag"]) };

        Assert.Equal(["suppe", "Sonntag"], ShelfPicker.Tiles(list, extras).Select(t => t.Tag));
        Assert.Empty(ShelfPicker.Tiles(list, NoExtras));
    }
}
