using DAOlicious.Web.Import;
using Microsoft.AspNetCore.Mvc;

namespace DAOlicious.Web.Shopping.Receipts;

/// <summary>
/// Receipt photo or PDF (wish 11a stage 2, ADR 0030 point 4): the upload becomes a receipt
/// folder of the draft store and is read by the ingest as a background job; the receipt page
/// then waits for it and checks what was read like pasted text. Antiforgery is checked by the
/// form binding, as on the import page.
/// </summary>
public static class ReceiptUploadEndpoints
{
    /// <summary>Upload route of the receipt page.</summary>
    public const string Path = "/shopping/receipt/file";

    /// <summary>Query parameter with the receipt folder's id.</summary>
    public const string ReceiptParam = "datei";

    /// <summary>Query parameter with the reading job's id.</summary>
    public const string JobParam = "auftrag";

    /// <summary>Query parameter with a problem code of the upload (empty, type, large).</summary>
    public const string ProblemParam = "problem";

    /// <summary>Maps the upload route.</summary>
    public static IEndpointRouteBuilder MapReceiptUploadEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(Path, async (IFormCollection form, DraftStore drafts, IImportJobScheduler jobs, CancellationToken ct) =>
        {
            var file = form.Files.GetFile("file");
            if (Problem(file) is { } problem)
            {
                return Results.LocalRedirect($"{ReceiptCheck.PagePath}?{ProblemParam}={problem}");
            }

            var upload = new DraftFile(file!.FileName, file.ContentType, file.OpenReadStream());
            await using (upload.Content.ConfigureAwait(false))
            {
                var id = await drafts.CreateReceiptAsync(upload, ct).ConfigureAwait(false);
                var job = jobs.EnqueueExtractReceipt(id);
                return Results.LocalRedirect($"{ReceiptCheck.PagePath}?{ReceiptParam}={id}&{JobParam}={job.Id}");
            }
        }).WithMetadata(new RequestSizeLimitAttribute(DraftEndpoints.MaxFileBytes + (1024 * 1024)));

        return app;
    }

    /// <summary>Problem code of an upload, or null when it can be read.</summary>
    internal static string? Problem(IFormFile? file) => file switch
    {
        null or { Length: 0 } => "empty",
        { Length: > DraftEndpoints.MaxFileBytes } => "large",
        _ when !DraftStore.IsSupported(new DraftFile(file.FileName, file.ContentType, Stream.Null)) => "type",
        _ => null,
    };
}
