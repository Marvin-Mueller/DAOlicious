using System.Text.Json;
using System.Text.Json.Serialization;
using DAOlicious.Data;
using DAOlicious.Domain;

// The contract kept the namespace it had in DAOlicious.Web (ADR 0072 point 2), so no caller
// changes; the assembly is the boundary.
#pragma warning disable IDE0130 // Namespace does not match folder structure
namespace DAOlicious.Web.Api;
#pragma warning restore IDE0130

/// <summary>
/// Contract of the app API, version 1 (ADR 0037 point 4). Routes live under
/// <see cref="Prefix"/>; a breaking change gets a new version prefix, the old one keeps
/// working until no released app uses it. The JSON is camelCase with enums as names
/// (<see cref="JsonOptions"/>). The records live in the runtime library so the server and the
/// native app share one shape (ADR 0072 point 1); the namespace stays as before the move.
/// </summary>
public static class AppApiContract
{
    /// <summary>The contract version in the route and in every answer's <c>X-DAO-Api</c> header.</summary>
    public const int Version = 1;

    /// <summary>Route prefix of this contract version.</summary>
    public const string Prefix = "/api/app/v1";

    /// <summary>
    /// The server stores a diary entry made on a device under its device id with this prefix, so
    /// the device knows the entry's stored id before it was sent.
    /// </summary>
    public const string DiaryIdPrefix = "a-";

    /// <summary>
    /// The JSON settings of the contract: web defaults (camelCase, case-insensitive reading)
    /// with enums as names, as the server's HTTP JSON options are set up. The app's client
    /// reads and writes with these.
    /// </summary>
    public static JsonSerializerOptions JsonOptions { get; } = CreateJsonOptions();

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
}

/// <summary>Sign-in of an app: the passkey assertion (as the browser's WebAuthn answer, JSON) and the device name.</summary>
/// <param name="Credential">The WebAuthn assertion, as <c>/account/sign-in</c> takes it.</param>
/// <param name="Device">A short device name to show in the list of signed-in apps (e.g. "iPhone").</param>
public sealed record AppSignInRequest(string? Credential, string? Device);

/// <summary>Answer to a successful sign-in. The token is shown once; send it as <c>Authorization: Bearer</c>.</summary>
public sealed record AppSignInResponse(string Token, AppDeviceInfo Device, AppAccountInfo Account);

/// <summary>A signed-in app, without its token.</summary>
public sealed record AppDeviceInfo(string Id, string Name, DateTimeOffset CreatedAt);

/// <summary>Who the app is signed in as; <paramref name="PersonId"/> is the account's person ("that's me") or null.</summary>
public sealed record AppAccountInfo(string Id, string Name, string? PersonId);

/// <summary>Who the app is signed in as, and as which device.</summary>
public sealed record AppMeResponse(AppAccountInfo Account, AppDeviceInfo Device);

/// <summary>The household as the app needs it to rate on the device: people with their settings and the groups.</summary>
public sealed record AppHouseholdResponse(
    AppAccountInfo Me,
    IReadOnlyList<PersonProfile> People,
    IReadOnlyList<CookingGroup> Groups);

/// <summary>
/// One recipe in the list. <paramref name="Verdict"/> is the stored verdict for the default
/// settings; the app rates for its party itself from <see cref="RecipeDetail.Flags"/>.
/// </summary>
public sealed record AppRecipeSummary(
    string Id,
    string Title,
    Verdict Verdict,
    string? ImagePath,
    int? TotalTimeMinutes,
    IReadOnlyList<string> Tags,
    string? AddedAt);

/// <summary>The recipe list.</summary>
public sealed record AppRecipeListResponse(IReadOnlyList<AppRecipeSummary> Recipes);

/// <summary>A stored recipe for the device's cache: what <c>/recipes/{id}</c> answers, and what the household keeps with it.</summary>
/// <param name="Recipe">The household's text: its own version where it keeps one.</param>
/// <param name="AddedAt">When it was added.</param>
/// <param name="Original">The recipe as it came in, only when <paramref name="Recipe"/> is the household's own version.</param>
/// <param name="Extras">The household's additions; null when there are none.</param>
/// <param name="Homemade">The household's own recipes that stand for lines of either text; null when there are none.</param>
/// <param name="Photo">Web path of the own photo that stands for the recipe; null when its source's picture does, or none.</param>
public sealed record AppStoredRecipe(
    RecipeDetail Recipe, string? AddedAt, RecipeDetail? Original = null, AppRecipeExtras? Extras = null, IReadOnlyList<StoredHomemadeLink>? Homemade = null,
    string? Photo = null);

/// <summary>What the household adds to a recipe.</summary>
/// <param name="Favorite">Marked as a favourite.</param>
/// <param name="Servings">The household's correction of the portions the recipe is written for, or null.</param>
/// <param name="Note">Its note, or null.</param>
public sealed record AppRecipeExtras(bool Favorite, int? Servings, string? Note);

/// <summary>Every stored recipe with its flags in one answer, so the device can rate and show them offline.</summary>
/// <param name="Version">Send it back as <c>known</c>; only compared for equality.</param>
/// <param name="Recipes">The recipes in the list's order, or null when nothing changed since the <c>known</c> version.</param>
public sealed record AppStoredRecipesResponse(string Version, IReadOnlyList<AppStoredRecipe>? Recipes);

/// <summary>Uniform error answer of the app API and the extension's verdict API. <c>detail</c> is optional.</summary>
public sealed record ErrorResponse(
    [property: JsonPropertyName("error")] string Error,
    [property: JsonPropertyName("detail")] string? Detail = null);

/// <summary>How far the server is with a scanned product.</summary>
public enum AppProductState
{
    /// <summary>The product is in the answer.</summary>
    Found = 0,

    /// <summary>It is being looked up; ask again with the answer's job.</summary>
    Looking = 1,

    /// <summary>The lookup did not work, e.g. because the source cannot be reached.</summary>
    Failed = 2,

    /// <summary>The household looked up too many new products within a minute.</summary>
    Busy = 3,
}

/// <summary>Answer to a scanned barcode: the stored product with its flags, not rated for anyone (the device rates it).</summary>
/// <param name="State">How far the server is.</param>
/// <param name="Product">The product when <paramref name="State"/> is <see cref="AppProductState.Found"/>, else null.</param>
/// <param name="Job">The running lookup when <paramref name="State"/> is <see cref="AppProductState.Looking"/>, else null.</param>
public sealed record AppProductResponse(AppProductState State, ProductReadModel? Product = null, Guid? Job = null);
