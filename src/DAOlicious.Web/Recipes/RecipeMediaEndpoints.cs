using DAOlicious.Data;
using Microsoft.AspNetCore.Mvc;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// Own photos and video links of a recipe (ADR 0012) as plain form posts. Problems come back
/// as <c>?medien=&lt;code&gt;</c> on the recipe page, which explains them next to the photos.
/// </summary>
public static class RecipeMediaEndpoints
{
    private const long MaxRequestBytes = (RecipePhotoStore.MaxPerRecipe * RecipePhotoStore.MaxFileBytes) + (1024 * 1024);

    /// <summary>Maps photo upload, photo file, photo delete, video add and video delete.</summary>
    public static IEndpointRouteBuilder MapRecipeMediaEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost("/rezept/fotos", (
            [FromForm] string? recipeId,
            [FromForm] IFormFileCollection? files,
            IRecipeQuery recipes,
            RecipeExtrasStore extras,
            RecipePhotoStore photos) =>
        {
            var id = recipeId ?? "";
            if (recipes.GetById(id) is null)
            {
                return Results.LocalRedirect("/");
            }

            var free = RecipePhotoStore.MaxPerRecipe - (extras.Get(id).Photos?.Count ?? 0);
            IReadOnlyList<IFormFile> chosen = files is null ? [] : [.. files];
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
            return Results.LocalRedirect(MediaPath(id, problem));
        }).WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes));

        _ = app.MapGet("/rezept/foto/{name}", (string name, RecipePhotoStore photos, HttpContext ctx) =>
        {
            if (photos.Find(name) is not { } photo)
            {
                return Results.NotFound();
            }

            // Names are random and never reused: the file can be cached for good.
            ctx.Response.Headers.CacheControl = "private, max-age=31536000, immutable";
            ctx.Response.Headers.XContentTypeOptions = "nosniff";
            return Results.File(photo.Path, photo.ContentType);
        });

        _ = app.MapPost("/rezept/foto/loeschen", (IFormCollection form, RecipeExtrasStore extras, RecipePhotoStore photos) =>
        {
            var id = form["recipeId"].ToString();
            var name = form["photo"].ToString();
            if (RecipePhotoStore.IsValidName(name) && extras.RemovePhoto(id, name))
            {
                photos.Delete(name);
            }

            return Results.LocalRedirect(MediaPath(id, null));
        });

        _ = app.MapPost("/rezept/video", (IFormCollection form, IRecipeQuery recipes, RecipeExtrasStore extras) =>
        {
            var id = form["recipeId"].ToString();
            if (recipes.GetById(id) is null)
            {
                return Results.LocalRedirect("/");
            }

            string? problem = "link";
            if (RecipeVideo.From(form["url"]) is { } video)
            {
                problem = extras.AddVideo(id, video) ? null : "videos";
            }

            return Results.LocalRedirect(MediaPath(id, problem));
        });

        _ = app.MapPost("/rezept/video/loeschen", (IFormCollection form, RecipeExtrasStore extras) =>
        {
            var id = form["recipeId"].ToString();
            extras.RemoveVideo(id, form["url"].ToString());
            return Results.LocalRedirect(MediaPath(id, null));
        });

        return app;
    }

    private static string MediaPath(string id, string? problem) =>
        RecipeEndpoints.RecipePath(id) + (problem is null ? "" : $"?medien={problem}") + "#medien";
}
