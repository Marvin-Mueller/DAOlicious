using DAOlicious.Data;
using Microsoft.AspNetCore.Mvc;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// The household's own picture of a step, added and removed in the cooking mode
/// (docs/features/step-media.md point 4). Files go to <see cref="RecipePhotoStore"/> with its limits; the
/// post comes back to the same screen with <see cref="Param"/> (<c>&lt;screen&gt;</c> or
/// <c>&lt;screen&gt;:&lt;problem&gt;</c>), which the step shows and js/cook-here.js follows.
/// </summary>
public static class StepPhotoEndpoints
{
    /// <summary>Upload path.</summary>
    public const string AddPath = "/recipes/step-photo";

    /// <summary>Remove path.</summary>
    public const string RemovePath = "/recipes/step-photo/delete";

    /// <summary>Query key on the cooking page after a post: the screen, and a problem code if any.</summary>
    public const string Param = "step-photo";

    /// <summary>Maps upload and remove; called from <see cref="RecipeMediaEndpoints.MapRecipeMediaEndpoints"/>.</summary>
    internal static IEndpointRouteBuilder MapStepPhotoEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(AddPath, (
            [FromForm] string? recipeId,
            [FromForm] int? schritt,
            [FromForm] int? bildschirm,
            [FromForm] string? original,
            [FromForm] string? fassung,
            [FromForm(Name = CookTogetherEndpoints.EndedParam)] string? ended,
            [FromForm] IFormFile? file,
            IRecipeQuery recipes,
            RecipeExtrasStore extras,
            RecipePhotoStore photos) =>
        {
            var id = recipeId ?? "";
            if (recipes.GetById(id) is not { } recipe || schritt is not { } step || step < 1 || step > recipe.Instructions.Count)
            {
                return Results.LocalRedirect(RecipeListView.Page);
            }

            var problem = Save(extras.Get(id), step, file, photos, out var name);
            if (name is not null && extras.SetStepPhoto(id, step, name) is { } replaced)
            {
                photos.Delete(replaced);
            }

            return Results.LocalRedirect(Back(id, original, fassung, bildschirm, problem, ended));
        }).WithMetadata(new RequestSizeLimitAttribute(RecipePhotoStore.MaxFileBytes + (1024 * 1024)));

        _ = app.MapPost(RemovePath, (IFormCollection form, RecipeExtrasStore extras, RecipePhotoStore photos) =>
        {
            var id = form["recipeId"].ToString();
            if (int.TryParse(form["schritt"].ToString(), out var step) && extras.RemoveStepPhoto(id, step) is { } removed)
            {
                photos.Delete(removed);
            }

            _ = int.TryParse(form["bildschirm"].ToString(), out var screen);
            return Results.LocalRedirect(Back(id, form["original"].ToString(), form["fassung"].ToString(), screen, null, form[CookTogetherEndpoints.EndedParam].ToString()));
        });

        return app;
    }

    /// <summary>
    /// Stores the file when the recipe has room; a replaced step picture frees its own place.
    /// Returns the problem code (same codes as the recipe's photos) or null.
    /// </summary>
    internal static string? Save(RecipeExtras extras, int step, IFormFile? file, RecipePhotoStore photos, out string? name)
    {
        name = null;
        if (file is null || file.Length == 0)
        {
            return "leer";
        }

        var taken = extras.PhotoCount - (extras.StepPhotoOf(step) is null ? 0 : 1);
        if (taken >= RecipePhotoStore.MaxPerRecipe)
        {
            return "voll";
        }

        using var content = file.OpenReadStream();
        (var result, name) = photos.Save(content, file.Length);
        return Problem(result);
    }

    /// <summary>The problem code of a photo that was not stored; null when it was.</summary>
    internal static string? Problem(RecipePhotoStore.SaveResult result) => result switch
    {
        RecipePhotoStore.SaveResult.Saved => null,
        RecipePhotoStore.SaveResult.TooLarge => "gross",
        RecipePhotoStore.SaveResult.StoreFull => "speicher",
        RecipePhotoStore.SaveResult.WrongType or _ => "typ",
    };

    private static string Back(string id, string? original, string? version, int? screen, string? problem, string? ended)
    {
        var at = Math.Max(screen ?? 1, 1);
        var value = problem is null ? $"{at}" : $"{at}:{problem}";
        return CookingAddress.For(id, original, version, at, (Param, value), (CookTogetherEndpoints.EndedParam, ended));
    }

    /// <summary>Reads <see cref="Param"/>: the screen it came back to and the problem code, if any.</summary>
    public static (int Screen, string? Problem)? Read(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        var parts = value.Split(':', 2);
        return int.TryParse(parts[0], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var screen)
            ? (screen, parts.Length == 2 ? parts[1] : null)
            : null;
    }
}
