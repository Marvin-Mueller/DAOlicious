using DAOlicious.Web.Recipes;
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

    /// <summary>Query key on the saved recipe: the device may drop its copy of this recording.</summary>
    public const string TakenParam = "told";

    /// <summary>Query key on the saved recipe: it did not get this recording, the device still has it.</summary>
    public const string LeftParam = "told-left";

    /// <summary>
    /// What the saved recipe's address says about the recording the device still keeps: the recipe has it,
    /// or it has not, and then why when the household had no room. Null for a recipe nobody told aloud.
    /// </summary>
    public static string? AfterSave(DraftStore drafts, string draft)
    {
        ArgumentNullException.ThrowIfNull(drafts);
        return drafts.ToldRecording(draft) switch
        {
            not > 0 => null,
            { } recording when drafts.IsVoiceSettled(draft) => $"?{TakenParam}={recording}",
            { } recording when drafts.HasVoice(draft) => $"?{LeftParam}={recording}&{RecipeVoiceEndpoints.Param}={RecipeVoiceEndpoints.NoRoom}",
            { } recording => $"?{LeftParam}={recording}",
        };
    }

    /// <summary>
    /// The same for a device that never came by that address (saving runs in the background): asked for
    /// by the recording's number. A draft that is gone takes no recording any more.
    /// </summary>
    internal static ToldOutcome Outcome(DraftStore drafts, IImportJobScheduler jobs, long recording)
    {
        var told = drafts.FindTold(recording);
        if (told.Count == 0)
        {
            return new("gone");
        }

        var saved = told.Where(d => !jobs.IsSaving(d) && drafts.SavedAs(d) is not null).ToList();
        return saved switch
        {
            _ when saved.Exists(drafts.IsVoiceSettled) => new("taken"),
            [var left, ..] => new("left", drafts.SavedAs(left)),
            _ when told.Any(d => drafts.Read(d) is not null || drafts.IsSaved(d) || jobs.IsSaving(d) || jobs.IsReading(d)) => new("open"),
            _ => new("failed"),
        };
    }

    /// <param name="State">
    /// "open" (being read or checked), "taken" (the recipe has it, or nobody wants it), "left", "gone", or
    /// "failed": no draft could be read from its words, so "Erzählen" has it again.
    /// </param>
    /// <param name="Recipe">The saved recipe that did not get the recording.</param>
    internal sealed record ToldOutcome(string State, string? Recipe = null);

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
        _ = app.MapGet($"{Path}/{{recording:long}}", (long recording, DraftStore drafts, IImportJobScheduler jobs) =>
            Results.Json(Outcome(drafts, jobs, recording)));
        return app;
    }
}
