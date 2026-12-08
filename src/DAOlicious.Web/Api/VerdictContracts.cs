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

/// <summary>
/// Request body for the batch-lookup endpoint: recipe IDs, recipe page addresses or both
/// (at most 100 entries together). Addresses are mapped to their recipe ID on the server
/// (<c>WebRecipeId.RecipeIdFor</c>), so the extension needs no copy of that rule.
/// </summary>
public sealed record BatchRequest(
    [property: JsonPropertyName("ids")] IReadOnlyList<string>? Ids,
    [property: JsonPropertyName("urls")] IReadOnlyList<string>? Urls = null);

/// <summary>
/// Response from the batch-lookup endpoint.
/// Only IDs that exist in the DB appear in the map. Unknown IDs are omitted. An entry from
/// <c>urls</c> appears under the address exactly as it was sent, and <c>urlIds</c> names
/// its recipe ID (for the link to the recipe page in the app).
/// </summary>
public sealed record BatchResponse(
    [property: JsonPropertyName("verdicts")] IReadOnlyDictionary<string, Verdict> Verdicts,
    [property: JsonPropertyName("urlIds")] IReadOnlyDictionary<string, string>? UrlIds = null);

// ---------------------------------------------------------------------------
// Error response (shared by all error paths)
// ---------------------------------------------------------------------------

/// <summary>Uniform error response. <c>detail</c> is optional.</summary>
public sealed record ErrorResponse(
    [property: JsonPropertyName("error")] string Error,
    [property: JsonPropertyName("detail")] string? Detail = null);
