using DAOlicious.Data;
using Microsoft.AspNetCore.Mvc;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// Own photos and video links of a recipe (ADR 0012) as plain form posts. Problems come back
/// as <c>?media=&lt;code&gt;</c> on the recipe page, which explains them next to the photos.
/// </summary>
public static class RecipeMediaEndpoints
{
    private const long MaxRequestBytes = (RecipePhotoStore.MaxPerRecipe * RecipePhotoStore.MaxFileBytes) + (1024 * 1024);

    /// <summary>Maps photo upload (to the recipe or a step), photo file, recipe picture, photo delete, video add and video delete.</summary>
    public static IEndpointRouteBuilder MapRecipeMediaEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost("/recipes/photos", (
            [FromForm] string? recipeId,
            [FromForm] string? schritt,
            [FromForm] string? titelbild,
            [FromForm] IFormFileCollection? files,
            IRecipeQuery recipes,
            RecipeExtrasStore extras,
            RecipePhotoStore photos) =>
        {
            var id = recipeId ?? "";
            if (recipes.GetById(id) is not { } recipe)
            {
                return Results.LocalRedirect(RecipeListView.Page);
            }

            IReadOnlyList<IFormFile> chosen = files is null ? [] : [.. files];

            // "Gehört zu: Schritt 3" in the add sheet: the first file becomes that step's picture.
            // Bound as text: "Ganzes Rezept" sends an empty value.
            if (int.TryParse(schritt, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var step)
                && step >= 1 && step <= recipe.Instructions.Count)
            {
                var stepProblem = StepPhotoEndpoints.Save(extras.Get(id), step, chosen.Count > 0 ? chosen[0] : null, photos, out var stepName);
                if (stepName is not null && extras.SetStepPhoto(id, step, stepName) is { } replaced)
                {
                    photos.Delete(replaced);
                }

                return Results.LocalRedirect(MediaPath(id, stepProblem ?? SavedPhoto));
            }

            var free = RecipePhotoStore.MaxPerRecipe - extras.Get(id).PhotoCount;
            var saved = new List<string>();
            string? problem = null;
            if (chosen.Count == 0)
            {
                problem = "leer";
            }
            else if (chosen.Count > free)
            {
                problem = "voll";
            }

            foreach (var file in chosen.Take(Math.Max(free, 0)))
            {
                using var content = file.OpenReadStream();
                var (result, name) = photos.Save(content, file.Length);
                if (name is not null)
                {
                    saved.Add(name);
                }
                else
                {
                    problem ??= result switch
                    {
                        RecipePhotoStore.SaveResult.TooLarge => "gross",
                        RecipePhotoStore.SaveResult.StoreFull => "speicher",
                        RecipePhotoStore.SaveResult.WrongType or RecipePhotoStore.SaveResult.Saved or _ => "typ",
                    };
                }
            }

            extras.AddPhotos(id, saved);

            // "Foto vom fertigen Gericht?" at the end of the cooking mode: the photo becomes the recipe's picture.
            if (titelbild == "1" && saved.Count > 0)
            {
                extras.SetCover(id, saved[0]);
                return Results.LocalRedirect(RecipeEndpoints.RecipePath(id));
            }

            return Results.LocalRedirect(MediaPath(id, problem ?? SavedPhoto));
        }).WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes));

        _ = app.MapPost("/recipes/photo/cover", (IFormCollection form, RecipeExtrasStore extras) =>
        {
            var id = form["recipeId"].ToString();
            var name = form["photo"].ToString();
            extras.SetCover(id, RecipePhotoStore.IsValidName(name) ? name : null);
            return Results.LocalRedirect(RecipeEndpoints.RecipePath(id));
        });

        _ = app.MapGet("/recipes/photo/{name}", (string name, RecipePhotoStore photos, HttpContext ctx) =>
            PhotoFile(photos.Find(name), ctx));

        _ = app.MapPost("/recipes/photo/delete", (IFormCollection form, RecipeExtrasStore extras, RecipePhotoStore photos) =>
        {
            var id = form["recipeId"].ToString();
            var name = form["photo"].ToString();
            if (int.TryParse(form["schritt"].ToString(), out var step))
            {
                // A step's own picture, removed from the photo viewer on the recipe page.
                if (extras.RemoveStepPhoto(id, step) is { } removed)
                {
                    photos.Delete(removed);
                }
            }
            else if (RecipePhotoStore.IsValidName(name) && extras.RemovePhoto(id, name))
            {
                photos.Delete(name);
            }

            return Results.LocalRedirect(MediaPath(id, null));
        });

        _ = app.MapPost("/recipes/video", (IFormCollection form, IRecipeQuery recipes, RecipeExtrasStore extras) =>
        {
            var id = form["recipeId"].ToString();
            if (recipes.GetById(id) is null)
            {
                return Results.LocalRedirect(RecipeListView.Page);
            }

            string? problem = "link";
            if (RecipeVideo.From(form["url"]) is { } video)
            {
                problem = extras.AddVideo(id, video) ? SavedVideo : "videos";
            }

            return Results.LocalRedirect(MediaPath(id, problem));
        });

        _ = app.MapPost("/recipes/video/delete", (IFormCollection form, RecipeExtrasStore extras) =>
        {
            var id = form["recipeId"].ToString();
            extras.RemoveVideo(id, form["url"].ToString());
            return Results.LocalRedirect(MediaPath(id, null));
        });

        return app.MapStepPhotoEndpoints().MapRecipeVoiceEndpoints();
    }

    /// <summary>Code for a stored video: the page opens its photos and videos and goes there.</summary>
    public const string SavedVideo = "video";

    /// <summary>The same for a photo.</summary>
    public const string SavedPhoto = "photo";

    /// <summary>Anchor of the photo strip on the recipe page (<c>RecipeGallery</c>).</summary>
    public const string PhotosAnchor = "fotos";

    private static string MediaPath(string id, string? problem) =>
        RecipeEndpoints.RecipePath(id) + (problem is null ? "" : $"?media={problem}") + (problem is "link" or "videos" ? "#medien" : $"#{PhotosAnchor}");

    /// <summary>Answers with a stored photo, or 404. Names are random and never reused: the file can be cached for good.</summary>
    internal static IResult PhotoFile((string Path, string ContentType)? photo, HttpContext ctx)
    {
        if (photo is not { } found)
        {
            return Results.NotFound();
        }

        ctx.Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        return Results.File(found.Path, found.ContentType);
    }
}
