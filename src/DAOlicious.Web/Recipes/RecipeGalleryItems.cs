namespace DAOlicious.Web.Recipes;

/// <summary>One own photo in the recipe page's photo viewer (docs/features/own-photos.md).</summary>
/// <param name="Photo">File name in <see cref="RecipePhotoStore"/>.</param>
/// <param name="Step">Step number (1-based) for a step's own picture; null for a recipe photo.</param>
/// <param name="Shown">true for the own photo that stands for the recipe (the hero).</param>
public sealed record GalleryPhoto(string Photo, int? Step, bool Shown);

/// <summary>
/// The household's own photos of a recipe in viewer order: the photo shown as the recipe's
/// picture first, then the other recipe photos in upload order, then the steps' pictures by
/// step. The viewer, the strip, the hero and the steps' camera marks share these indexes.
/// </summary>
public static class RecipeGalleryItems
{
    /// <summary>All own photos of the recipe, in viewer order.</summary>
    public static IReadOnlyList<GalleryPhoto> For(string? sourceImage, RecipeExtras extras)
    {
        ArgumentNullException.ThrowIfNull(extras);
        var shown = RecipeImage.OwnShown(sourceImage, extras);
        var photos = extras.Photos ?? [];
        return
        [
            .. photos.Where(p => p == shown).Select(p => new GalleryPhoto(p, null, true)),
            .. photos.Where(p => p != shown).Select(p => new GalleryPhoto(p, null, false)),
            .. (extras.StepPhotos ?? []).OrderBy(s => s.Step).Select(s => new GalleryPhoto(s.Photo, s.Step, false)),
        ];
    }

    /// <summary>Index of a step's own picture in <paramref name="items"/>; null when the step has none.</summary>
    public static int? IndexOfStep(IReadOnlyList<GalleryPhoto> items, int step) =>
        items.Index().FirstOrDefault(x => x.Item.Step == step) is { Item: not null } hit ? hit.Index : null;
}
