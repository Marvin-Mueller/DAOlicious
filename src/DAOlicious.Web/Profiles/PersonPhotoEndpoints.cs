using DAOlicious.Data;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Mvc;

namespace DAOlicious.Web.Profiles;

/// <summary>
/// A person's profile photo as plain form posts from the sheet on the person page. A problem comes
/// back as <c>?photo=&lt;code&gt;</c> on that page (<see cref="PhotoProblem"/>).
/// </summary>
public static class PersonPhotoEndpoints
{
    /// <summary>Takes the chosen photo.</summary>
    public const string SetPath = "/profile/photo";

    /// <summary>Goes back to the initial.</summary>
    public const string RemovePath = "/profile/photo/delete";

    /// <summary>Query key of a problem on the person page.</summary>
    public const string ProblemKey = "photo";

    /// <summary>Maps setting, removing and reading a profile photo.</summary>
    public static IEndpointRouteBuilder MapPersonPhotoEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(SetPath, (IFormCollection form, ProfileStore people, PersonPhotoStore photos) =>
        {
            var id = form["id"].ToString();
            var problem = "leer";
            if (form.Files.GetFile("file") is { Length: > 0 } file)
            {
                using var content = file.OpenReadStream();
                problem = photos.Set(people, id, content, file.Length) is { } result ? StepPhotoEndpoints.Problem(result) : null;
            }

            return Results.LocalRedirect(RecipeEndpoints.PersonPath(id) + (problem is null ? "" : $"?{ProblemKey}={problem}"));
        }).WithMetadata(new RequestSizeLimitAttribute(RecipePhotoStore.MaxFileBytes + (1024 * 1024)));

        _ = app.MapPost(RemovePath, (IFormCollection form, ProfileStore people, PersonPhotoStore photos) =>
        {
            var id = form["id"].ToString();
            photos.Remove(people, id);
            return Results.LocalRedirect(RecipeEndpoints.PersonPath(id));
        });

        _ = app.MapGet(RecipePhotoPaths.Person + "{name}", (string name, PersonPhotoStore photos, HttpContext ctx) =>
        {
            if (photos.Find(name) is not { } photo)
            {
                return Results.NotFound();
            }

            // Names are random and never reused: the file can be cached for good.
            ctx.Response.Headers.CacheControl = "private, max-age=31536000, immutable";
            return Results.File(photo.Path, photo.ContentType);
        });

        return app;
    }
}
