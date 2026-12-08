using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Web.Api;

/// <summary>
/// Contract of the app API, version 1 (wish 18b, ADR 0037 point 4). Routes live under
/// <see cref="AppApi.Prefix"/>; a breaking change gets a new version prefix, the old one keeps
/// working until no released app uses it. The JSON is camelCase with enums as names.
/// </summary>
public static class AppApiContract
{
    /// <summary>The contract version in the route and in every answer's <c>X-DAO-Api</c> header.</summary>
    public const int Version = 1;
}

/// <summary>Sign-in of an app: the passkey assertion (as the browser's WebAuthn answer, JSON) and the device name.</summary>
/// <param name="Credential">The WebAuthn assertion, as <c>/konto/anmelden</c> takes it.</param>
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
