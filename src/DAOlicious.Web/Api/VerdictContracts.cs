using System.Text.Json.Serialization;
using DAOlicious.Domain;

namespace DAOlicious.Web.Api;

// ---------------------------------------------------------------------------
// POST /api/recipe-verdict
// ---------------------------------------------------------------------------

/// <summary>Request body for the single-recipe verdict endpoint.</summary>
public sealed record VerdictRequest(
    [property: JsonPropertyName("url")] string? Url);

/// <summary>Successful response from the single-recipe verdict endpoint.</summary>
public sealed record VerdictResponse(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("verdict")] Verdict Verdict,
    [property: JsonPropertyName("known")] bool Known,
    [property: JsonPropertyName("imported")] bool Imported,
    [property: JsonPropertyName("flagSummary")] IReadOnlyList<string> FlagSummary);

// ---------------------------------------------------------------------------
// POST /api/verdicts/batch
// ---------------------------------------------------------------------------

/// <summary>Request body for the batch-lookup endpoint.</summary>
public sealed record BatchRequest(
    [property: JsonPropertyName("ids")] IReadOnlyList<string>? Ids);

/// <summary>
/// Response from the batch-lookup endpoint.
/// Only IDs that exist in the DB appear in the map. Unknown IDs are omitted.
/// </summary>
public sealed record BatchResponse(
    [property: JsonPropertyName("verdicts")] IReadOnlyDictionary<string, Verdict> Verdicts);

// ---------------------------------------------------------------------------
// Error response (shared by all error paths)
// ---------------------------------------------------------------------------

/// <summary>Uniform error response. <c>detail</c> is optional.</summary>
public sealed record ErrorResponse(
    [property: JsonPropertyName("error")] string Error,
    [property: JsonPropertyName("detail")] string? Detail = null);
