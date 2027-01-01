using System.Text.Json;
using System.Text.Json.Serialization;
using DAOlicious.Web.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace DAOlicious.Web.Import;

/// <summary>The recipe behind a link, as <c>daolicious_ingest.peek</c> prints it.</summary>
/// <param name="Title">The recipe's title.</param>
/// <param name="Image">A small inline picture (<c>data:</c>), if the page has one.</param>
/// <param name="Ingredients">Number of ingredients.</param>
/// <param name="Minutes">Total time, if the page names it.</param>
public sealed record LinkPeek(string Title, string? Image, int Ingredients, int? Minutes);

/// <summary>What looking at a link gave: the recipe, or why adding it cannot work; neither = not known.</summary>
public sealed record LinkPreviewResult(LinkPeek? Recipe, TextRef? Refusal)
{
    /// <summary>Nothing was found out (slow page, busy machine): the link can still be added.</summary>
    public static LinkPreviewResult Unknown { get; } = new(null, null);
}

/// <summary>Looks at a recipe page before it is added.</summary>
public interface ILinkPreview
{
    /// <summary>Reads the page once; stores and rates nothing.</summary>
    Task<LinkPreviewResult> LookAsync(string url, CancellationToken ct);
}

/// <summary>
/// Runs <c>daolicious_ingest.peek</c>. Not a queued job: a person looks at the answer, and closing the
/// preview or adding the recipe ends the request and with it the process. It takes a turn like every
/// other ingest process, so it never runs beside an import.
/// </summary>
public sealed class PythonLinkPreview(IOptions<RecipeImportOptions> options, ImportJobScheduler jobs, WarmReader reader) : ILinkPreview
{
    /// <summary>A preview that takes longer is of no use; includes waiting for a running import.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    private const string Prefix = "Peek: ";

    /// <inheritdoc />
    public async Task<LinkPreviewResult> LookAsync(string url, CancellationToken ct)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(Patience);
        try
        {
            using var turn = await jobs.TakeTurnAsync(limit.Token).ConfigureAwait(false);
            await reader.MakeRoomAsync().ConfigureAwait(false);
            var (python, workingDir, _) = PythonRecipeImporter.ResolvePaths(options.Value);
            return Parse(await PythonRecipeImporter.RunPipelineAsync(
                python,
                workingDir,
                ["-m", "daolicious_ingest.peek", url],
                timeoutSeconds: (int)Patience.TotalSeconds,
                successFallback: TextRef.Raw(string.Empty),
                progress: null,
                limit.Token).ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
            return LinkPreviewResult.Unknown;
        }
    }

    /// <summary>
    /// The printed recipe, or a reason that stays true on a second try. An unreachable page or a
    /// timeout may pass, so it does not stand in the way of adding the link.
    /// </summary>
    internal static LinkPreviewResult Parse(ImportOutcome outcome)
    {
        if (!outcome.IsSuccess)
        {
            return outcome.Message.Key is "Import.Error.Robots" or "Import.Error.NoRecipe" or "Import.Error.BadLink"
                ? new LinkPreviewResult(null, outcome.Message)
                : LinkPreviewResult.Unknown;
        }

        var line = outcome.Message.Args is [string text] && text.StartsWith(Prefix, StringComparison.Ordinal) ? text[Prefix.Length..] : null;
        try
        {
            return line is null
                ? LinkPreviewResult.Unknown
                : new LinkPreviewResult(JsonSerializer.Deserialize<LinkPeek>(line, JsonSerializerOptions.Web), null);
        }
        catch (JsonException)
        {
            return LinkPreviewResult.Unknown;
        }
    }
}

/// <summary>What <c>js/pages/scan-any.js</c> shows for a pasted link.</summary>
/// <param name="Title">The recipe's title.</param>
/// <param name="Image">A small inline picture.</param>
/// <param name="Facts">Ingredients and time in the reader's language.</param>
/// <param name="Refusal">Why this link cannot be added.</param>
public sealed record LinkPreviewAnswer(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Title,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Image,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Facts,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Refusal);

/// <summary>The look at a link before it is added (ADR 0095).</summary>
public static class LinkPreviewEndpoints
{
    /// <summary>Where the script asks.</summary>
    public const string Path = "/import/preview";

    /// <summary>Maps the route (antiforgery checked by the form binding).</summary>
    public static IEndpointRouteBuilder MapLinkPreview(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(Path, async ([FromForm] string? url, ILinkPreview preview, IImportJobScheduler jobs, Texts t, CancellationToken ct) =>
        {
            // Posts have no page to read: their recipe is in the caption.
            if (DraftEndpoints.IsSocial(url))
            {
                return new LinkPreviewAnswer(null, null, null, null);
            }

            var found = RecipeImportHelper.ValidateRecipeAddress(url) is { } invalid
                ? new LinkPreviewResult(null, invalid)
                : await preview.LookAsync(url!.Trim(), ct).ConfigureAwait(false);
            if (found.Recipe is { } recipe)
            {
                jobs.Foresee(url!, new ImportSketch(recipe.Title, recipe.Image));
            }

            return Answer(found, t);
        });
        return app;
    }

    /// <summary>The result in the reader's language.</summary>
    internal static LinkPreviewAnswer Answer(LinkPreviewResult found, Texts t)
    {
        var facts = found.Recipe is { } recipe
            ? string.Join(" · ", new[]
            {
                t.Plural("Import.Preview.Ingredients", recipe.Ingredients),
                recipe.Minutes is { } minutes ? t["Time.Minutes", minutes] : null,
            }.OfType<string>())
            : null;
        return new LinkPreviewAnswer(found.Recipe?.Title, found.Recipe?.Image, facts, found.Refusal is { } reason ? t.Text(reason) : null);
    }
}
