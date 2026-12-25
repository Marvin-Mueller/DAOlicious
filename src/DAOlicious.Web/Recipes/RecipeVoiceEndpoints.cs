using DAOlicious.Data;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// The person a recipe comes from and the recording of them telling it (docs/features/family-voices.md) as plain form posts.
/// The recipe page comes back with <see cref="Param"/>: <see cref="Saved"/>, or a problem code
/// it explains next to the recordings.
/// </summary>
public static class RecipeVoiceEndpoints
{
    /// <summary>Adds a person, a recording or both.</summary>
    public const string AddPath = "/recipes/voice";

    /// <summary>Changes the name and the photo.</summary>
    public const string ChangePath = "/recipes/voice/change";

    /// <summary>Deletes the recording for good; without one, the person.</summary>
    public const string DeletePath = "/recipes/voice/delete";

    /// <summary>Query key on the recipe page after a post.</summary>
    public const string Param = "voice";

    /// <summary>Value of <see cref="Param"/> once the entry is stored: the device drops its own copy.</summary>
    public const string Saved = "saved";

    /// <summary>The entry is stored, but its photo was not.</summary>
    public const string SavedWithoutPhoto = "foto";

    /// <summary>The new photo of a recording that was there already was not stored.</summary>
    public const string PhotoNotChanged = "foto-wechsel";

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
            var key = form["key"].ToString();
            if (extras.Get(id).Voices?.FirstOrDefault(v => v.Key == key) is not { } voice)
            {
                return Back(id, null);
            }

            var (refused, photo) = SavePhoto(form, voices);
            // Without a recording the name is all there is: an emptied field keeps it.
            extras.ChangeVoice(id, key, v => v with { By = VoiceRecording.CleanName(form["by"]) ?? (v.File is null ? v.By : null), Photo = photo ?? v.Photo });
            if (photo is not null)
            {
                voices.DeletePhoto(voice.Photo);
            }

            return Back(id, refused ? PhotoNotChanged : null);
        }).WithMetadata(new RequestSizeLimitAttribute(RecipePhotoStore.MaxFileBytes + (1024 * 1024)));

        _ = app.MapPost(DeletePath, (IFormCollection form, RecipeExtrasStore extras, RecipeVoiceStore voices) =>
        {
            var id = form["recipeId"].ToString();
            var key = form["key"].ToString();
            if (extras.Get(id).Voices?.FirstOrDefault(v => v.Key == key) is { File: not null, By: not null } voice)
            {
                // The recording goes, the person stays.
                extras.ChangeVoice(id, key, v => v with { File = null, Id = v.Key });
                voices.Delete(voice with { Photo = null });
            }
            else if (extras.RemoveVoice(id, key) is { } removed)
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
        var audio = form.Files.GetFile("audio");
        var isTold = audio is { Length: > 0 };
        var by = VoiceRecording.CleanName(form["by"]);
        if (!isTold && by is null)
        {
            return "leer";
        }

        // Somebody named before without a recording: this one is theirs.
        var all = extras.Get(id).Voices ?? [];
        var known = all.FirstOrDefault(v => v.File is null && string.Equals(v.By, by, StringComparison.OrdinalIgnoreCase));
        if (known is null && all.Count >= RecipeVoiceStore.MaxPerRecipe)
        {
            return "voll";
        }

        string? file = null;
        if (isTold)
        {
            using var content = audio!.OpenReadStream();
            (var result, file) = voices.Save(content, audio.Length);
            if (file is null)
            {
                return StepPhotoEndpoints.Problem(result) ?? "typ";
            }
        }

        // A photo that does not work never costs the recording: it can be added again.
        var (refused, photo) = SavePhoto(form, voices);
        if (known is null)
        {
            extras.AddVoice(id, new VoiceRecording(file, today, by, photo, file is null ? $"{Guid.NewGuid():N}" : null));
        }
        else
        {
            extras.ChangeVoice(id, known.Key, v => v with { File = file, On = today, Photo = photo ?? v.Photo });
            if (photo is not null)
            {
                voices.DeletePhoto(known.Photo);
            }
        }

        return refused ? SavedWithoutPhoto : Saved;
    }

    private static (bool Refused, string? Name) SavePhoto(IFormCollection form, RecipeVoiceStore voices)
    {
        if (form.Files.GetFile("photo") is not { Length: > 0 } file)
        {
            return (false, null);
        }

        try
        {
            using var content = file.OpenReadStream();
            var name = voices.SavePhoto(content, file.Length).Name;
            return (name is null, name);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return (true, null);
        }
    }

    private static IResult Back(string id, string? result) =>
        Results.LocalRedirect($"{RecipeEndpoints.RecipePath(id)}{(result is null ? "" : $"?{Param}={result}")}#{Anchor}");
}
