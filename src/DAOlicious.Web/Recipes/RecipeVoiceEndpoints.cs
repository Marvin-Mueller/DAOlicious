using DAOlicious.Data;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// Recordings of someone telling a recipe (docs/features/family-voices.md) as plain form posts.
/// The recipe page comes back with <see cref="Param"/>: <see cref="Saved"/>, or a problem code
/// it explains next to the recordings.
/// </summary>
public static class RecipeVoiceEndpoints
{
    /// <summary>Adds a recording.</summary>
    public const string AddPath = "/recipes/voice";

    /// <summary>Changes who tells it and their photo.</summary>
    public const string ChangePath = "/recipes/voice/change";

    /// <summary>Deletes a recording for good.</summary>
    public const string DeletePath = "/recipes/voice/delete";

    /// <summary>Query key on the recipe page after a post.</summary>
    public const string Param = "voice";

    /// <summary>Value of <see cref="Param"/> once a recording is stored: the device drops its own copy.</summary>
    public const string Saved = "saved";

    /// <summary>Anchor of the recordings on the recipe page.</summary>
    public const string Anchor = "voices";

    private const long MaxRequestBytes = RecipeVoiceStore.MaxFileBytes + RecipePhotoStore.MaxFileBytes + (1024 * 1024);

    /// <summary>Address of a recording or of the photo of the person who tells it.</summary>
    public static string FilePath(string name) => $"{AddPath}/{name}";

    /// <summary>Maps adding, changing, deleting and playing; called from <see cref="RecipeMediaEndpoints.MapRecipeMediaEndpoints"/>.</summary>
    internal static IEndpointRouteBuilder MapRecipeVoiceEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(AddPath, (IFormCollection form, IRecipeQuery recipes, RecipeExtrasStore extras, RecipeVoiceStore voices, AudienceResolver audiences) =>
        {
            var id = form["recipeId"].ToString();
            return recipes.GetById(id) is null
                ? Results.LocalRedirect("/")
                : Back(id, Add(id, form, extras, voices, audiences.Today()));
        }).WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes));

        _ = app.MapPost(ChangePath, (IFormCollection form, RecipeExtrasStore extras, RecipeVoiceStore voices) =>
        {
            var id = form["recipeId"].ToString();
            var file = form["file"].ToString();
            if (extras.Get(id).Voices?.FirstOrDefault(v => v.File == file) is not { } voice)
            {
                return Back(id, null);
            }

            var (problem, photo) = SavePhoto(form, voices);
            extras.ChangeVoice(id, file, v => v with { By = VoiceRecording.CleanName(form["by"]), Photo = photo ?? v.Photo });
            if (photo is not null)
            {
                voices.DeletePhoto(voice.Photo);
            }

            return Back(id, problem);
        }).WithMetadata(new RequestSizeLimitAttribute(RecipePhotoStore.MaxFileBytes + (1024 * 1024)));

        _ = app.MapPost(DeletePath, (IFormCollection form, RecipeExtrasStore extras, RecipeVoiceStore voices) =>
        {
            var id = form["recipeId"].ToString();
            if (extras.RemoveVoice(id, form["file"].ToString()) is { } removed)
            {
                voices.Delete(removed);
            }

            return Back(id, null);
        });

        // Ranges: Safari plays audio only from a server that answers them.
        _ = app.MapGet(AddPath + "/{name}", (string name, RecipeVoiceStore voices, HttpContext ctx) =>
        {
            if (voices.Find(name) is not { } found)
            {
                return Results.NotFound();
            }

            ctx.Response.Headers.CacheControl = "private, max-age=31536000, immutable";
            return Results.File(found.Path, found.ContentType, enableRangeProcessing: true);
        });

        return app;
    }

    private static string Add(string id, IFormCollection form, RecipeExtrasStore extras, RecipeVoiceStore voices, DateOnly today)
    {
        if (form.Files.GetFile("audio") is not { Length: > 0 } audio)
        {
            return "leer";
        }

        if ((extras.Get(id).Voices?.Count ?? 0) >= RecipeVoiceStore.MaxPerRecipe)
        {
            return "voll";
        }

        using var content = audio.OpenReadStream();
        var (result, name) = voices.Save(content, audio.Length);
        if (name is null)
        {
            return StepPhotoEndpoints.Problem(result) ?? "typ";
        }

        // A photo that does not work never costs the recording: it can be added again.
        var (problem, photo) = SavePhoto(form, voices);
        _ = int.TryParse(form["seconds"], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var seconds);
        extras.AddVoice(id, new VoiceRecording(name, today, seconds, VoiceRecording.CleanName(form["by"]), photo));
        return problem ?? Saved;
    }

    private static (string? Problem, string? Name) SavePhoto(IFormCollection form, RecipeVoiceStore voices)
    {
        if (form.Files.GetFile("photo") is not { Length: > 0 } file)
        {
            return (null, null);
        }

        using var content = file.OpenReadStream();
        var (result, name) = voices.SavePhoto(content, file.Length);
        return (StepPhotoEndpoints.Problem(result) is null ? null : "foto", name);
    }

    private static IResult Back(string id, string? result) =>
        Results.LocalRedirect($"{RecipeEndpoints.RecipePath(id)}{(result is null ? "" : $"?{Param}={result}")}#{Anchor}");
}
