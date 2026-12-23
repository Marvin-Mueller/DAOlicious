using DAOlicious.Data;
using DAOlicious.Web.Operations;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace DAOlicious.Web.Api;

/// <summary>
/// The recipe pictures and profile photos for the native app (docs/plans/native-app.md, 18c-4g): the same files the web
/// shows under the same paths, but behind the device token, because the app has no sign-in cookie.
/// </summary>
internal static class AppApiPhotos
{
    private static readonly FileExtensionContentTypeProvider ContentTypes = new();

    /// <summary>Maps <c>/recipe-images/{name}</c>, <c>/recipes/photo/{name}</c> and <c>/profile/photo/{name}</c>.</summary>
    public static RouteGroupBuilder MapAppPhotos(this RouteGroupBuilder signedIn)
    {
        _ = signedIn.MapGet(RecipePhotoPaths.Source + "{name}", (string name, OpsPaths paths) =>
        {
            if (RecipePhotoPaths.Parse(RecipePhotoPaths.Source + name) is not { } photo)
            {
                return NotFound();
            }

            // As for the web's static files: the provider never leaves its folder, whatever the name says.
            using var images = new PhysicalFileProvider(paths.ImagesPath);
            return images.GetFileInfo(photo.Name) is { Exists: true, PhysicalPath: { } file }
                ? Results.File(file, ContentTypes.TryGetContentType(file, out var type) ? type : "application/octet-stream")
                : NotFound();
        });

        // The store is the household's: taken from the request only after the token check.
        _ = signedIn.MapGet(RecipePhotoPaths.Own + "{name}", (string name, HttpContext ctx) =>
            ctx.RequestServices.GetRequiredService<RecipePhotoStore>().Find(name) is { } photo
                ? Results.File(photo.Path, photo.ContentType)
                : NotFound());

        _ = signedIn.MapGet(RecipePhotoPaths.Person + "{name}", (string name, HttpContext ctx) =>
            ctx.RequestServices.GetRequiredService<Profiles.PersonPhotoStore>().Find(name) is { } photo
                ? Results.File(photo.Path, photo.ContentType)
                : NotFound());

        return signedIn;
    }

    private static IResult NotFound() =>
        Results.Json(new ErrorResponse("not_found"), statusCode: StatusCodes.Status404NotFound);
}
