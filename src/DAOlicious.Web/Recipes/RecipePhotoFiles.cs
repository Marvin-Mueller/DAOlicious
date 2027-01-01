using DAOlicious.Data;
using DAOlicious.Web.Operations;
using Microsoft.Extensions.FileProviders;

namespace DAOlicious.Web.Recipes;

/// <summary>The files behind the web paths of recipe photos: the household's own and the downloaded ones.</summary>
public sealed class RecipePhotoFiles(RecipePhotoStore photos, OpsPaths paths)
{
    /// <summary>Narrower than this a photo prints as mush across a sheet; <c>js/menu-photos.js</c> has the same number.</summary>
    private const int SharpFrom = 800;

    /// <summary>The file of a photo; null when it is gone.</summary>
    /// <param name="image">Its web path.</param>
    public string? Find(string image)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (image.StartsWith(RecipePhotoPaths.Own, StringComparison.Ordinal))
        {
            return photos.Find(image[RecipePhotoPaths.Own.Length..])?.Path;
        }

        if (!image.StartsWith(RecipePhotoPaths.Source, StringComparison.Ordinal) || !Directory.Exists(paths.ImagesPath))
        {
            return null;
        }

        using var downloaded = new PhysicalFileProvider(paths.ImagesPath);
        return downloaded.GetFileInfo(image[RecipePhotoPaths.Source.Length..]) is { Exists: true, PhysicalPath: { } path } ? path : null;
    }

    /// <summary>
    /// Whether a photo is large enough for the first sheet of a menu or a book. Decided here and not by the page's script, so the
    /// sheet, its small picture elsewhere and the bound book agree. One whose size cannot be read counts as large.
    /// </summary>
    /// <param name="image">Its web path; null without a photo.</param>
    public bool FillsASheet(string? image)
    {
        if (image is null)
        {
            return false;
        }

        try
        {
            if (Find(image) is not { } file)
            {
                return true;
            }

            using var picture = File.OpenRead(file);
            return ImageWidth.Read(picture) is not < SharpFrom;
        }
        catch (IOException)
        {
            return true; // deleted or replaced right now
        }
    }
}
