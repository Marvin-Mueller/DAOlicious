using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Web.Api;

namespace DAOlicious.App.Core;

/// <summary>
/// Typed client of the app API, contract version <see cref="AppApiContract.Version"/>. Reads
/// and writes the contract's records with its JSON settings, sends the device token, gives
/// every call a timeout and refuses answers of another contract version
/// (<see cref="AppApiFailure.WrongVersion"/>). Every failure is an <see cref="AppApiException"/>,
/// so the app can tell "offline, keep the cache" from "signed out".
/// </summary>
/// <param name="http">Client whose <see cref="HttpClient.BaseAddress"/> is the server's root (e.g. https://daolicious.fly.dev/).</param>
public sealed class AppApiClient(HttpClient http)
{
    /// <summary>How long a call may take by default before it counts as offline.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(15);

    /// <summary>How long loading all recipes may take: a large answer also has to arrive over a slow connection.</summary>
    private static readonly TimeSpan RecipesTimeout = TimeSpan.FromMinutes(2);

    /// <summary>How long one call may take before it counts as <see cref="AppApiFailure.Offline"/>.</summary>
    public TimeSpan Timeout { get; init; } = DefaultTimeout;

    /// <summary>The device token from the sign-in, sent as <c>Authorization: Bearer</c>; null before signing in.</summary>
    public string? Token { get; set; }

    /// <summary>
    /// The passkey request options for the system dialog (JSON). The server ties them to a cookie, so
    /// the <see cref="HttpClient"/> must keep cookies until <see cref="SignInAsync"/>.
    /// </summary>
    public async Task<string> SignInOptionsAsync(CancellationToken cancel = default)
    {
        using var request = Request(HttpMethod.Post, "/sign-in/options");
        return await CallAsync(request, static (response, stop) => response.Content.ReadAsStringAsync(stop), cancel).ConfigureAwait(false);
    }

    /// <summary>
    /// Exchanges the passkey assertion for a device token. <see cref="AppApiFailure.SignedOut"/>
    /// means the server does not accept the passkey. <see cref="Token"/> stays as it is.
    /// </summary>
    public Task<AppSignInResponse> SignInAsync(AppSignInRequest assertion, CancellationToken cancel = default) =>
        PostAsync<AppSignInRequest, AppSignInResponse>("/sign-in", assertion, cancel);

    /// <summary>
    /// A client for several calls that belong to one account: it keeps today's token when a
    /// sign-in changes <see cref="Token"/> between two of them.
    /// </summary>
    internal AppApiClient WithFixedToken() => new(http) { Timeout = Timeout, Token = Token };

    /// <summary>Who the app is signed in as, and as which device.</summary>
    public Task<AppMeResponse> MeAsync(CancellationToken cancel = default) =>
        GetAsync<AppMeResponse>("/me", cancel);

    /// <summary>People with their settings and the groups: what the device needs to rate.</summary>
    public Task<AppHouseholdResponse> HouseholdAsync(CancellationToken cancel = default) =>
        GetAsync<AppHouseholdResponse>("/household", cancel);

    /// <summary>The recipe list with the stored verdict for the default settings.</summary>
    public Task<AppRecipeListResponse> RecipesAsync(CancellationToken cancel = default) =>
        GetAsync<AppRecipeListResponse>("/recipes", cancel);

    /// <summary>
    /// Every stored recipe with its flags in one call, for the device's cache; without recipes
    /// when nothing changed since <paramref name="known"/>, the version of the last answer. The
    /// answer is large: give the client's handler automatic decompression.
    /// </summary>
    public Task<AppStoredRecipesResponse> StoredRecipesAsync(string? known, CancellationToken cancel = default) =>
        GetAsync<AppStoredRecipesResponse>(
            "/stored-recipes" + (string.IsNullOrEmpty(known) ? "" : "?known=" + Uri.EscapeDataString(known)), cancel, RecipesTimeout);

    /// <summary>A stored recipe with its flags, not rated for anyone (the device rates it, <see cref="DeviceHousehold"/>); null when it does not exist.</summary>
    public async Task<RecipeDetail?> RecipeAsync(string id, CancellationToken cancel = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        try
        {
            return await GetAsync<RecipeDetail>("/recipes/" + Uri.EscapeDataString(id), cancel).ConfigureAwait(false);
        }
        catch (AppApiException e) when (e.Failure == AppApiFailure.NotFound)
        {
            return null;
        }
    }

    /// <summary>A recipe picture by the web path the recipe names (<see cref="RecipePhotoPaths"/>); null when the server has none.</summary>
    public async Task<byte[]?> PhotoAsync(string path, CancellationToken cancel = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        using var request = Request(HttpMethod.Get, path);
        try
        {
            return await CallAsync(request, static (response, stop) => response.Content.ReadAsByteArrayAsync(stop), cancel).ConfigureAwait(false);
        }
        catch (AppApiException e) when (e.Failure == AppApiFailure.NotFound)
        {
            return null;
        }
    }

    /// <summary>Asks for the product of a normalised barcode; the server starts looking up one it does not know.</summary>
    public Task<AppProductResponse> CheckProductAsync(string barcode, CancellationToken cancel = default) =>
        PostAsync<AppProductResponse>("/products/" + Uri.EscapeDataString(barcode), cancel);

    /// <summary>How far the lookup <paramref name="job"/> of <see cref="CheckProductAsync"/> is.</summary>
    public Task<AppProductResponse> ProductAsync(string barcode, Guid job, CancellationToken cancel = default) =>
        GetAsync<AppProductResponse>($"/products/{Uri.EscapeDataString(barcode)}?job={job}", cancel);

    /// <summary>The shopping list with merged lines.</summary>
    public Task<AppShoppingListResponse> ShoppingListAsync(CancellationToken cancel = default) =>
        GetAsync<AppShoppingListResponse>("/shopping-list", cancel);

    /// <summary>Sends the device's shopping-list changes and returns the list after them.</summary>
    public Task<AppShoppingListResponse> SyncShoppingListAsync(AppShoppingSyncRequest changes, CancellationToken cancel = default) =>
        PostAsync<AppShoppingSyncRequest, AppShoppingListResponse>("/shopping-list/sync", changes, cancel);

    /// <summary>The week plan with its planning window.</summary>
    public Task<AppWeekPlanResponse> WeekPlanAsync(CancellationToken cancel = default) =>
        GetAsync<AppWeekPlanResponse>("/week-plan", cancel);

    /// <summary>Sends the device's plan changes, oldest first; the answer names the ones the server could not apply.</summary>
    public Task<AppPlanSyncResponse> SyncWeekPlanAsync(AppPlanSyncRequest changes, CancellationToken cancel = default) =>
        PostAsync<AppPlanSyncRequest, AppPlanSyncResponse>("/week-plan/sync", changes, cancel);

    /// <summary>The diaries this account may see.</summary>
    public Task<AppDiaryResponse> DiaryAsync(CancellationToken cancel = default) =>
        GetAsync<AppDiaryResponse>("/diary", cancel);

    /// <summary>Sends the device's diary changes and returns the diaries after them.</summary>
    public Task<AppDiaryResponse> SyncDiaryAsync(AppDiarySyncRequest changes, CancellationToken cancel = default) =>
        PostAsync<AppDiarySyncRequest, AppDiaryResponse>("/diary/sync", changes, cancel);

    /// <summary>Sends the device's changes to recipes, oldest first; the answer has the changed recipes and names the changes the server could not apply.</summary>
    public Task<AppRecipeSyncResponse> SyncRecipesAsync(AppRecipeSyncRequest changes, CancellationToken cancel = default) =>
        PostAsync<AppRecipeSyncRequest, AppRecipeSyncResponse>("/recipes/sync", changes, cancel);

    /// <summary>Ends this device's token on the server and forgets it here.</summary>
    public async Task SignOutAsync(CancellationToken cancel = default)
    {
        using var request = Request(HttpMethod.Post, "/sign-out");
        _ = await CallAsync(request, static (_, _) => Task.FromResult(true), cancel).ConfigureAwait(false);
        Token = null;
    }

    private async Task<T> GetAsync<T>(string route, CancellationToken cancel, TimeSpan? timeout = null)
    {
        using var request = Request(HttpMethod.Get, route);
        return await CallAsync(request, ReadAsync<T>, cancel, timeout).ConfigureAwait(false);
    }

    private async Task<T> PostAsync<T>(string route, CancellationToken cancel)
    {
        using var request = Request(HttpMethod.Post, route);
        return await CallAsync(request, ReadAsync<T>, cancel).ConfigureAwait(false);
    }

    private async Task<TAnswer> PostAsync<TBody, TAnswer>(string route, TBody body, CancellationToken cancel)
    {
        ArgumentNullException.ThrowIfNull(body);
        using var request = Request(HttpMethod.Post, route);
        request.Content = JsonContent.Create(body, options: AppApiContract.JsonOptions);
        return await CallAsync(request, ReadAsync<TAnswer>, cancel).ConfigureAwait(false);
    }

    private HttpRequestMessage Request(HttpMethod method, string route)
    {
        var request = new HttpRequestMessage(method, new Uri(AppApiContract.Prefix + route, UriKind.Relative));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (Token is { Length: > 0 } token)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return request;
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, CancellationToken cancel)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<T>(AppApiContract.JsonOptions, cancel).ConfigureAwait(false)
                ?? throw new AppApiException(AppApiFailure.ServerError, "empty_answer");
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or NotSupportedException)
        {
            // The last two: a type of the contract the serializer cannot build.
            throw new AppApiException(AppApiFailure.ServerError, "unreadable_answer", inner: e);
        }
    }

    /// <summary>
    /// Sends the request within <see cref="Timeout"/>, accepts only a successful answer of this
    /// contract version and reads it; no answer in time or no network is <see cref="AppApiFailure.Offline"/>.
    /// </summary>
    private async Task<T> CallAsync<T>(
        HttpRequestMessage request,
        Func<HttpResponseMessage, CancellationToken, Task<T>> read,
        CancellationToken cancel,
        TimeSpan? allowed = null)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(allowed ?? Timeout);
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            var contract = ContractOf(response);
            if (!response.IsSuccessStatusCode)
            {
                throw await FailureAsync(response, contract, timeout.Token).ConfigureAwait(false);
            }

            // Only an answer of this contract counts; anything else would be read as data of the
            // wrong shape. A missing header is the end of a redirect to a portal login page, so
            // the person is not online yet; another version is a server the app is too old for.
            return contract switch
            {
                Contract.This => await read(response, timeout.Token).ConfigureAwait(false),
                Contract.Missing => throw new AppApiException(AppApiFailure.Offline, "no_api_answer"),
                Contract.Other => throw new AppApiException(AppApiFailure.WrongVersion),
                _ => throw new AppApiException(AppApiFailure.WrongVersion),
            };
        }
        catch (OperationCanceledException e) when (!cancel.IsCancellationRequested)
        {
            throw new AppApiException(AppApiFailure.Offline, "timeout", inner: e);
        }
        catch (HttpRequestException e)
        {
            throw new AppApiException(AppApiFailure.Offline, inner: e);
        }
        catch (IOException e)
        {
            // The connection broke while the body was read, after the headers had arrived.
            throw new AppApiException(AppApiFailure.Offline, inner: e);
        }
    }

    private enum Contract
    {
        Missing = 0,
        This = 1,
        Other = 2,
    }

    private static Contract ContractOf(HttpResponseMessage response) =>
        response.Headers.TryGetValues("X-DAO-Api", out var versions) switch
        {
            false => Contract.Missing,
            true when versions.FirstOrDefault() == AppApiContract.Version.ToString(CultureInfo.InvariantCulture) => Contract.This,
            true => Contract.Other,
        };

    /// <summary>
    /// Maps an error answer. The rate limiter and a crash answer do not reach the
    /// route that sets the header, so those go by status alone. Everything else counts only from this contract:
    /// a 401 or 404 from a captive portal, a proxy or an older server without the route must not
    /// drop the device token or a cached recipe.
    /// </summary>
    private static async Task<AppApiException> FailureAsync(HttpResponseMessage response, Contract contract, CancellationToken cancel)
    {
#pragma warning disable IDE0072 // Every other status is a rejection or a server error by range.
        var failure = response.StatusCode switch
        {
            HttpStatusCode.TooManyRequests => AppApiFailure.TooManyAttempts,
            >= HttpStatusCode.InternalServerError => AppApiFailure.ServerError,
            _ when contract == Contract.Missing => AppApiFailure.Offline,
            _ when contract == Contract.Other => AppApiFailure.WrongVersion,
            HttpStatusCode.Unauthorized => AppApiFailure.SignedOut,
            HttpStatusCode.NotFound => AppApiFailure.NotFound,
            _ => AppApiFailure.Rejected,
        };
#pragma warning restore IDE0072
        var retryAfter = response.Headers.RetryAfter?.Delta;
        return new AppApiException(failure, await ErrorCodeAsync(response, cancel).ConfigureAwait(false), retryAfter);
    }

    private static async Task<string?> ErrorCodeAsync(HttpResponseMessage response, CancellationToken cancel)
    {
        try
        {
            return (await response.Content.ReadFromJsonAsync<ErrorResponse>(AppApiContract.JsonOptions, cancel).ConfigureAwait(false))?.Error;
        }
        catch (Exception e) when (e is JsonException or NotSupportedException or HttpRequestException or IOException or OperationCanceledException)
        {
            return null;
        }
    }
}
