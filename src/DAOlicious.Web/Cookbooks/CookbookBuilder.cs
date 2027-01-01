using DAOlicious.Data;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Cookbooks;

/// <summary>
/// Puts the printed cookbook together (docs/features/printed-cookbook.md) from the stored favourites,
/// recipes and flags, with the runtime rule only (ADR 0001).
/// </summary>
public sealed class CookbookBuilder(CookbookStore books, RecipeExtrasStore extras, AudienceResolver audiences, PaperRecipes paper, RecipePhotoFiles files)
{
    /// <summary>Most own photos below the text of a recipe.</summary>
    private const int MorePhotos = 3;

    /// <summary>Builds the book as it is set up now, in the reader's language.</summary>
    public PrintedCookbook Build(IRecipeQuery recipes, ContentLanguage language) => Build(books.Get(), recipes, language);

    /// <summary>Builds <paramref name="book"/> in the reader's language.</summary>
    public PrintedCookbook Build(Cookbook book, IRecipeQuery recipes, ContentLanguage language)
    {
        ArgumentNullException.ThrowIfNull(book);
        ArgumentNullException.ThrowIfNull(recipes);
        // Without a key: the default group, else everyone. Today's choice of people must not change a book.
        var household = audiences.Resolve((string?)null);
        var source = RecipeListSource.Load(recipes, extras, household, showRed: true, language);
        var leftOut = (book.LeftOut ?? []).ToHashSet(StringComparer.Ordinal);
        var favourites = Favourites(book, source);
        var chosen = favourites.Where(f => !leftOut.Contains(f.Item.Id)).ToList();
        var given = chosen.Where(f => MayBeGiven(book, f)).ToList();
        var printed = new List<CookbookRecipe>();
        foreach (var (item, own, chapter) in given.Take(PrintedCookbook.MaxRecipes))
        {
            if (Recipe(printed.Count + 1, item.Id, own, chapter, book.Gift, household, recipes, language) is { } recipe)
            {
                printed.Add(recipe);
            }
        }

        var usualCover = printed.Find(p => IsOwnPhoto(p.Sheet.Image) && files.FillsASheet(p.Sheet.Image))
            ?? printed.Find(p => files.FillsASheet(p.Sheet.Image));
        return new PrintedCookbook(
            [.. favourites.Select(f => new CookbookChoice(f.Item.Id, f.Item.Title, f.Chapter, !leftOut.Contains(f.Item.Id), files.FillsASheet(RecipeImage.For(f.Item.ImagePath, f.Extras))))],
            printed,
            household,
            printed.Find(p => p.Id == book.Cover && files.FillsASheet(p.Sheet.Image)) ?? usualCover,
            usualCover)
        {
            NotGiven = chosen.Count - given.Count,
            Overfull = given.Count > PrintedCookbook.MaxRecipes,
        };
    }

    /// <summary>
    /// The photo on the cover, out of a recipe list that is loaded anyway: building the book reads and rates every favourite.
    /// The favourites that list hides as unsuitable are read one by one, because the book prints them too.
    /// </summary>
    /// <param name="book">The book as it is set up.</param>
    /// <param name="source">The loaded list.</param>
    /// <param name="recipes">Where the hidden favourites are read.</param>
    /// <param name="language">The reader's language, which decides the order.</param>
    public string? CoverPhoto(Cookbook book, RecipeListSource source, IRecipeQuery recipes, ContentLanguage language)
    {
        ArgumentNullException.ThrowIfNull(book);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(recipes);
        var listed = source.Recipes.Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
        var hidden = source.Extras
            .Where(e => e.Value is { Favorite: true, DeletedAt: null } && !listed.Contains(e.Key) && book.LeftOut?.Contains(e.Key, StringComparer.Ordinal) != true)
            .Select(e => recipes.GetById(e.Key, language))
            .OfType<RecipeDetail>()
            .Select(r => new RecipeListItem(r.Id, r.Title, r.SourceUrl, r.Verdict, r.HasUnfixableCore, [], ImagePath: r.ImagePath, Tags: r.Tags));
        var photos = Favourites(book, source with { Recipes = [.. source.Recipes, .. hidden] })
            .Where(f => book.LeftOut?.Contains(f.Item.Id, StringComparer.Ordinal) != true && MayBeGiven(book, f))
            .Take(PrintedCookbook.MaxRecipes)
            .Select(f => (f.Item.Id, Photo: PhotoOf(f.Item.ImagePath, f.Extras, book.Gift && IsForeign(f.Item.SourceUrl, f.Extras))))
            .ToList();
        // In this order, so that only the photos up to the first large one are opened.
        return photos.Where(p => p.Id == book.Cover).Concat(photos.Where(p => IsOwnPhoto(p.Photo))).Concat(photos)
            .Select(p => p.Photo).FirstOrDefault(files.FillsASheet);
    }

    /// <summary>The favourites in the order they are printed.</summary>
    private static List<(RecipeListItem Item, RecipeExtras Extras, string? Chapter)> Favourites(Cookbook book, RecipeListSource source) =>
        [.. source.Recipes
            .Where(r => source.Extras.TryGetValue(r.Id, out var e) && e.Favorite)
            .Select(r => (Item: r, Extras: source.Extras[r.Id], Chapter: ChapterOf(RecipeTags.Effective(r.Tags, source.Extras[r.Id]), ownWords: !book.Gift)))
            .OrderBy(r => ChapterOrder(r.Chapter)).ThenBy(r => r.Chapter, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(r => r.Item.Title, StringComparer.CurrentCultureIgnoreCase)];

    /// <summary>Not when another household wrote it and it is nowhere to be found: not ours to give away, and no way to lead there.</summary>
    private static bool MayBeGiven(Cookbook book, (RecipeListItem Item, RecipeExtras Extras, string? Chapter) favourite) =>
        !book.Gift || favourite.Extras is { SharedFrom: null } or { Book: not null } || AddressOf(favourite.Item.SourceUrl) is not null;

    private static bool IsForeign(string source, RecipeExtras own) => AddressOf(source) is not null || own.Book is not null;

    private static bool IsOwnPhoto(string? image) => image?.StartsWith(RecipePhotoPaths.Own, StringComparison.Ordinal) == true;

    /// <summary>The photo a recipe is printed with; one read elsewhere (<paramref name="elsewhere"/>) brings only our own.</summary>
    private static string? PhotoOf(string? image, RecipeExtras own, bool elsewhere) => elsewhere ? OwnPhoto(own) : RecipeImage.For(image, own);

    /// <summary>The chapter a recipe belongs to: its first category, the app's own before the household's words; null without one.</summary>
    /// <param name="tags">Its categories.</param>
    /// <param name="ownWords">Whether the household's words count. Not in a gift: they can name a person or what they do not tolerate.</param>
    public static string? ChapterOf(IReadOnlyList<string> tags, bool ownWords)
    {
        ArgumentNullException.ThrowIfNull(tags);
        return RecipeTags.Categories.FirstOrDefault(c => RecipeTags.Has(tags, c)) ?? (ownWords && tags.Count > 0 ? tags[0] : null);
    }

    private static string? AddressOf(string source) =>
        Uri.TryCreate(source, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" ? source : null;

    private static int ChapterOrder(string? chapter) =>
        chapter is null ? int.MaxValue
        : RecipeTags.Categories.Index().Where(c => c.Item == chapter).Select(c => c.Index).DefaultIfEmpty(RecipeTags.Categories.Count).First();

    private CookbookRecipe? Recipe(
        int number, string id, RecipeExtras own, string? chapter, bool gift, ActiveAudience household, IRecipeQuery recipes, ContentLanguage language)
    {
        if (recipes.GetById(id, language) is not { } shown)
        {
            return null;
        }

        var address = AddressOf(shown.SourceUrl);
        var elsewhere = gift && IsForeign(shown.SourceUrl, own);
        var image = PhotoOf(shown.ImagePath, own, elsewhere);
        var note = gift || string.IsNullOrWhiteSpace(own.Note) ? null : own.Note.Trim();
        List<string> photos = [.. (PhotosAreOurs(own, gift) ? own.Photos ?? [] : []).Select(RecipeImage.PhotoPath).Where(p => p != image).Take(MorePhotos)];
        var sheet = gift
            // The steps are read at the source, so its ingredients have to be the source's too, not our version's.
            ? Given(number, image, household, elsewhere ? (recipes.GetOriginal(id, language) ?? shown) with { Instructions = [] } : shown, own.Servings)
            : paper.Print(number, id, image, household, null, null, recipes, language);
        return sheet is null ? null : new CookbookRecipe(id, chapter, sheet with { More = Below(note, photos.Count) })
        {
            Note = note,
            Photos = photos,
            Address = address,
            Book = own.Book,
            StepsElsewhere = elsewhere,
        };
    }

    /// <summary>A recipe sent by another household brings that household's photos along, among our own.</summary>
    private static bool PhotosAreOurs(RecipeExtras own, bool gift) => !gift || own.SharedFrom is null;

    private static string? OwnPhoto(RecipeExtras own) =>
        PhotosAreOurs(own, gift: true) && own.Photos is { Count: > 0 } photos ? RecipeImage.PhotoPath(own.Cover is { } cover && photos.Contains(cover, StringComparer.Ordinal) ? cover : photos[0]) : null;

    /// <summary>For someone else's kitchen: the recipe as written, without a word on what the household tolerates.</summary>
    private static MenuRecipe Given(int number, string? image, ActiveAudience household, RecipeDetail recipe, int? servings) => new(
        number, image, recipe with { Flags = [], GapFlags = null, HasLegacyFlags = false }, null, null, household,
        new Dictionary<FlaggedIngredientDto, PickedSplit>(), servings ?? recipe.Servings, 1);

    /// <summary>Lines that note and photos take below the text, so a sheet that gets too full runs onto a second page.</summary>
    private static double Below(string? note, int photos) =>
        (note is null ? 0 : 2 + note.Split('\n').Sum(l => Math.Ceiling((l.Length + 1) / 90.0))) + (photos > 0 ? 9 : 0);
}
