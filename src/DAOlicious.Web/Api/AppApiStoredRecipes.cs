using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Web.Pwa;
using DAOlicious.Web.Recipes;
using Microsoft.Net.Http.Headers;

namespace DAOlicious.Web.Api;

/// <summary>
/// Every stored recipe with its flags in one answer (docs/plans/native-app.md, 18c-2b2): the
/// native app fills its cache with it and rates and shows recipes without a connection. Stored
/// data only, each recipe exactly as <c>/recipes/{id}</c> answers it.
/// </summary>
internal static class AppApiStoredRecipes
{
    /// <summary>Maps <c>/stored-recipes</c>; <c>known</c> is the version of the device's last answer.</summary>
    public static RouteGroupBuilder MapAppStoredRecipes(this RouteGroupBuilder signedIn)
    {
        _ = signedIn.MapGet("/stored-recipes", async (HttpContext ctx, string? known) =>
        {
            // The version has two parts: the data stamp, which is cheap but moves with every
            // household change, and a hash of the recipes, which is exact but needs them read.
            // Taken before reading: a change meanwhile costs one more read instead of being missed.
            var stamp = DataStamp.Of(ctx);
            if (known?.Split('.') is [var knownStamp, _] && knownStamp == stamp)
            {
                await WriteAsync(ctx, new AppStoredRecipesResponse(known, null)).ConfigureAwait(false);
                return;
            }

            var recipes = Read(ctx.RequestServices.GetRequiredService<IRecipeQuery>(), ctx.RequestServices.GetRequiredService<RecipeExtrasStore>());
            var hash = await HashAsync(recipes, ctx.RequestAborted).ConfigureAwait(false);
            var same = known?.EndsWith("." + hash, StringComparison.Ordinal) == true;
            await WriteAsync(ctx, new AppStoredRecipesResponse($"{stamp}.{hash}", same ? null : recipes)).ConfigureAwait(false);
        });

        return signedIn;
    }

    private static List<AppStoredRecipe> Read(IRecipeQuery query, RecipeExtrasStore extras)
    {
        // Recipes in the trash stay in the DB; no list shows them.
        var deleted = extras.DeletedIds();
        List<StoredHomemadeLink> links = [.. query.HomemadeLinks().Where(l => !deleted.Contains(l.RecipeId))];
        return [.. query.Query(RecipeFilter.Default with { HideRed = false }).Where(r => !deleted.Contains(r.Id)).Select(Stored).OfType<AppStoredRecipe>()];

        AppStoredRecipe? Stored(RecipeListItem item)
        {
            if (query.GetById(item.Id) is not { } recipe)
            {
                return null;
            }

            var original = recipe.Own is null ? null : query.GetOriginal(item.Id);
            List<StoredHomemadeLink> homemade = [.. recipe.Ingredients.Concat(original?.Ingredients ?? [])
                .Select(line => StoredHomemadeLink.Of(links, line.CanonicalName))
                .OfType<StoredHomemadeLink>()
                .Where(l => l.RecipeId != item.Id)
                .Distinct()];
            return new(recipe, item.AddedAt, original, ExtrasOf(extras.Get(item.Id)), homemade.Count == 0 ? null : homemade);
        }
    }

    private static AppRecipeExtras? ExtrasOf(RecipeExtras extras) =>
        extras is { Favorite: false, Servings: null, Note: null or "" } ? null : new(extras.Favorite, extras.Servings, extras.Note);

    private static async Task<string> HashAsync(List<AppStoredRecipe> recipes, CancellationToken cancel)
    {
        using var hash = SHA256.Create();
        var hashing = new CryptoStream(Stream.Null, hash, CryptoStreamMode.Write);
        await using (hashing.ConfigureAwait(false))
        {
            await JsonSerializer.SerializeAsync(hashing, recipes, AppApiContract.JsonOptions, cancel).ConfigureAwait(false);
        }

        return Convert.ToHexStringLower(hash.Hash.AsSpan(0, 8));
    }

    /// <summary>Compressed where the client takes it: the same names and substitutes repeat in every recipe.</summary>
    private static async Task WriteAsync(HttpContext ctx, AppStoredRecipesResponse answer)
    {
        ctx.Response.ContentType = "application/json; charset=utf-8";
        ctx.Response.Headers.Vary = HeaderNames.AcceptEncoding;
        if (!ctx.Request.Headers.AcceptEncoding.ToString().Contains("gzip", StringComparison.OrdinalIgnoreCase))
        {
            await JsonSerializer.SerializeAsync(ctx.Response.Body, answer, AppApiContract.JsonOptions, ctx.RequestAborted).ConfigureAwait(false);
            return;
        }

        ctx.Response.Headers.ContentEncoding = "gzip";
        var zip = new GZipStream(ctx.Response.Body, CompressionLevel.Fastest, leaveOpen: true);
        await using (zip.ConfigureAwait(false))
        {
            await JsonSerializer.SerializeAsync(zip, answer, AppApiContract.JsonOptions, ctx.RequestAborted).ConfigureAwait(false);
        }
    }
}
