using Microsoft.AspNetCore.Mvc;

namespace DAOlicious.Web.Import;

/// <summary>
/// "Erzählen" (docs/features/family-voices.md): takes the written-down words of a told recipe and has
/// them sorted into a draft like any pasted text. The recording is not part of the post.
/// </summary>
public static class TellEndpoints
{
    /// <summary>The page with the recorder and the words.</summary>
    public const string Page = "/import/tell";

    private const string Path = "/import/told";

    /// <summary>Address the words are posted to.</summary>
    public static string PostPath => Path;

    /// <summary>Maps the post; called from <see cref="DraftEndpoints.MapDraftEndpoints"/>.</summary>
    internal static IEndpointRouteBuilder MapTellEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(Path, async ([FromForm] string? text, [FromForm] long? recording, DraftStore drafts, DraftReading reading, IImportJobScheduler jobs, CancellationToken ct) =>
        {
            if (DraftEndpoints.Check([], text, null, reading) is { } problem)
            {
                return Results.LocalRedirect($"{Page}?problem={problem}");
            }

            var id = await drafts.CreateAsync([], text, url: null, ct).ConfigureAwait(false);
            drafts.MarkTold(id, recording ?? 0);
            return Results.LocalRedirect(ImportActivity.StatusHref(jobs.RunInBackground(jobs.EnqueueExtractDraft(id))));
        });
        return app;
    }
}
