using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Operations;

/// <summary>
/// In-app feedback: the form on the settings page posts here (antiforgery-validated by
/// <c>UseAntiforgery()</c>); the ops workflow reads pending messages and marks them filed
/// once they are GitHub issues.
/// </summary>
public static class FeedbackEndpoints
{
    /// <summary>Maps the feedback routes.</summary>
    public static IEndpointRouteBuilder MapFeedbackEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost("/feedback", (IFormCollection form, FeedbackStore store, OpsPaths ops, Texts texts) =>
        {
            var stored = store.Add(form["text"].ToString(), ops.Version, texts.Language.Code);
            return Results.LocalRedirect(stored ? "/help?feedback=1#feedback" : "/help?feedback=leer#feedback");
        });

        _ = app.MapGet("/ops/feedback", (FeedbackStore store, OutsideChecks outside) =>
        {
            // Only the hourly watch reads this, so its call tells that the feedback is still fetched.
            // Noted after the read: a fetch that fails here every hour must count as overdue.
            var pending = store.Pending();
            outside.CheckRan();
            return Results.Ok(pending);
        });

        _ = app.MapPost("/ops/feedback/done", (FiledRequest request, FeedbackStore store) =>
            Results.Ok(new { filed = store.MarkFiled(request.Ids ?? []) }));

        return app;
    }
}

/// <summary>Request body of <c>POST /ops/feedback/done</c>.</summary>
/// <param name="Ids">Ids of the messages that are now issues.</param>
public sealed record FiledRequest(IReadOnlyList<string>? Ids);
