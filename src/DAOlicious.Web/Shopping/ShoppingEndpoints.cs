using DAOlicious.Data;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Pwa;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// Form posts for the shopping list (static SSR, antiforgery-validated by <c>UseAntiforgery()</c>).
/// Adding a recipe only reads stored flags and compares them with today's people.
/// </summary>
public static class ShoppingEndpoints
{
    /// <summary>Page of the shopping list.</summary>
    public const string PagePath = "/shopping";

    /// <summary>Puts a food the recipes leave out on the list anyway.</summary>
    public const string LeftOutPath = "/shopping/left-out";

    /// <summary>Where js/offline.js sends lines ticked off or typed in without a connection (ADR 0017).</summary>
    public const string SyncPath = "/shopping/sync";

    /// <summary>Removes a line someone typed in, or puts it back (<see cref="RemovedState"/>).</summary>
    public const string RemoveOwnPath = "/shopping/own/remove";

    /// <summary>Chooses (or ends) the market for this trip.</summary>
    public const string TripPath = "/shopping/market";

    /// <summary>Moves a department up or down in the household's walking order of a market.</summary>
    public const string WalkPath = "/shopping/walk";

    /// <summary>Puts a market back to the default walking order.</summary>
    public const string WalkResetPath = "/shopping/walk/reset";

    /// <summary>Moves a line to another department (aisle).</summary>
    public const string MovePath = "/shopping/aisle";

    /// <summary>Forgets the department remembered for an item (from the move sheet).</summary>
    public const string ForgetAislePath = "/shopping/forget-aisle";

    /// <summary>Sets the household's product for an item (from the item sheet).</summary>
    public const string ProductPath = "/shopping/product";

    /// <summary>Most lines one sync may change (a long list, with room to spare).</summary>
    public const int MaxSyncChanges = ShoppingSync.MaxChanges;

    /// <summary>Query parameter that reopens the share sheet after a share action.</summary>
    public const string ShareParam = "share";

    /// <summary>
    /// The recipe of a form's <c>recipeId</c> in the reader's language (or as written when
    /// <paramref name="original"/>); null when missing or unknown.
    /// </summary>
    internal static RecipeDetail? PostedRecipe(IFormCollection form, HttpContext ctx, IRecipeQuery recipes, bool original = false)
    {
        var id = form["recipeId"].ToString();
        return string.IsNullOrWhiteSpace(id)
            ? null
            // The text the page showed: the original when the form says so (?version=original).
            : RecipeVersionText.Load(recipes, id, original ? ContentLanguage.Original : LanguagePreference.Resolve(ctx).Content, form["fassung"].ToString());
    }

    /// <summary>Maps the shopping-list routes.</summary>
    public static IEndpointRouteBuilder MapShoppingEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost("/shopping/recipes", (
            IFormCollection form, HttpContext ctx, IRecipeQuery recipes, AudienceResolver audiences, ShoppingListStore list,
            RecipeExtrasStore extras, TimeProvider time) =>
        {
            var recipe = PostedRecipe(form, ctx, recipes);
            if (recipe is null)
            {
                return Results.LocalRedirect(PagePath);
            }

            var audience = audiences.Resolve(ctx);
            var people = ShoppingCost.Party(audience);
            var by = Accounts.SignedIn.Account(ctx)?.Name;
            var entries = ShoppingList.FromRecipe(
                    recipe, people, StoreText.NewId, audience.PortionsToBuy, extras.Get(recipe.Id).Servings)
                .Select(e => e with { AddedBy = by }).ToList();
            _ = ctx.RequestServices.CurrentHousehold().Record(
                HistorySource.RecipeOnList, time.GetUtcNow(), () => list.SetRecipe(recipe.Id, entries), by, recipe.Title, recipe.Id);
            return Results.LocalRedirect($"/recipe/{Uri.EscapeDataString(recipe.Id)}?shopping={ShoppingList.Bought(entries).Count()}");
        });

        _ = app.MapPost("/shopping/own", (IFormCollection form, HttpContext ctx, ShoppingListStore list, OwnEntryDepartment departments,
            ShoppingAisleMemory memory, TimeProvider time) =>
        {
            var name = form["name"].ToString();
            var chosen = form["department"].ToString();
            if (list.AddOwn(name, Accounts.SignedIn.Account(ctx)?.Name, departments.For(chosen, name)) && OwnEntryDepartment.IsKnown(chosen))
            {
                memory.Remember(name, chosen, time.GetUtcNow());
            }

            return Results.LocalRedirect(PagePath);
        });

        _ = app.MapPost(RemoveOwnPath, (IFormCollection form, HttpContext ctx, ShoppingListStore list) =>
        {
            var key = form["key"].ToString();
            var stored = RemovedState.Apply(form, () => list.RemoveOwn(key), () => list.RestoreOwn(key));
            return InstantResults.Done(ctx.Request, stored, Results.LocalRedirect(PagePath));
        });

        _ = app.MapPost("/shopping/tick", (IFormCollection form, ShoppingListStore list) =>
        {
            list.Toggle(form["key"].ToString());
            return Results.LocalRedirect(PagePath);
        });

        // Explicit states (key[i] -> done[i] = "true"/"false"), so a change sent twice after a
        // flaky connection does not flip back, and own lines typed in offline (ownId[i] ->
        // ownName[i], optional ownDepartment[i] as picked in the form) with an id from the device,
        // so they are added once; lines moved to another market (marketKey[i] -> market[i], empty =
        // anywhere, 48b2), markets that are no longer favourites skipped; "Immer im Haus" switched
        // in the item sheet (stapleName[i], stapleDepartment[i], stapleOn[i] = "true"/"false");
        // lines ticked off with how long ago (walkKey[i], walkAgo[i] in milliseconds),
        // which the walking order (ADR 0079) and the day of the purchase are learnt from. Called by script, therefore no redirect.
        _ = app.MapPost(SyncPath, (IFormCollection form, HttpContext ctx, ShoppingListStore list, OwnEntryDepartment departments,
            ShoppingAisleMemory memory, MarketStore favourites, StapleStore staples, MarketWalkOrderStore walks, TimeProvider time) =>
        {
            var keys = form["key"];
            var done = form["done"];
            var ownIds = form["ownId"];
            var ownNames = form["ownName"];
            var ownDepartments = form["ownDepartment"];
            var marketKeys = form["marketKey"];
            var markets = form["market"];
            var stapleNames = form["stapleName"];
            var stapleDepartments = form["stapleDepartment"];
            var stapleOn = form["stapleOn"];
            var walkKeys = form["walkKey"];
            var walkAgo = form["walkAgo"];
            if (keys.Count != done.Count || walkKeys.Count != walkAgo.Count || walkKeys.Count > MaxSyncChanges || ownIds.Count != ownNames.Count
                || (ownDepartments.Count != 0 && ownDepartments.Count != ownIds.Count)
                || marketKeys.Count != markets.Count
                || stapleNames.Count != stapleOn.Count || stapleDepartments.Count != stapleNames.Count
                || keys.Count + ownIds.Count + marketKeys.Count + stapleNames.Count > MaxSyncChanges)
            {
                return Results.BadRequest();
            }

            // Phones from before the department was sent leave it out: then every line is guessed.
            OfflineOwnLine[] own = [.. ownIds.Select((id, i) => new OfflineOwnLine(
                id ?? "", ownNames[i] ?? "", ownDepartments.Count == 0 ? null : ownDepartments[i]))];
            IReadOnlySet<string> allowed = marketKeys.Count == 0 ? new HashSet<string>() : favourites.FavouriteIds();
            (string, string?)[] moves = [.. marketKeys.Zip(markets, (k, m) => (k ?? "", m?.Trim() ?? ""))
                .Where(move => move.Item2.Length == 0 || allowed.Contains(move.Item2))];
            OfflineStaple[] staple = [.. stapleNames.Select((name, i) => new OfflineStaple(
                name ?? "", stapleDepartments[i], string.Equals(stapleOn[i], "true", StringComparison.Ordinal)))];
            (string Key, TimeSpan Ago)[] ticked = [.. walkKeys.Zip(walkAgo, (k, ago) => (k ?? "",
                long.TryParse(ago, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var ms)
                    ? TimeSpan.FromMilliseconds(Math.Min(ms, (long)ShoppingWalks.MaxAge.TotalMilliseconds + 1))
                    : TimeSpan.MinValue))];
            new ShoppingSync(list, departments, memory, staples, time).Apply(
                [.. keys.Zip(done, (k, d) => (k ?? "", string.Equals(d, "true", StringComparison.Ordinal)))],
                own, Accounts.SignedIn.Account(ctx)?.Name, staple, moves,
                ticked.DistinctBy(t => t.Key).ToDictionary(t => t.Key, t => t.Ago, StringComparer.Ordinal));
            ShoppingWalks.Record(list, walks, favourites.FavouriteIds(), ticked,
                keys.Zip(done, (k, d) => (Key: k ?? "", Done: d)).Where(c => c.Done == "false").Select(c => c.Key), time.GetUtcNow());
            return Results.NoContent();
        });

        _ = app.MapPost(MovePath, (IFormCollection form, ShoppingListStore list, ShoppingAisleMemory memory, TimeProvider time) =>
        {
            // The next time this item is added on "automatic", it goes where it was moved to; a
            // stale sheet whose line is gone teaches nothing.
            if (list.Move(form["key"].ToString(), form["department"].ToString()))
            {
                memory.Remember(form["key"].ToString(), form["department"].ToString(), time.GetUtcNow());
            }
            return Results.LocalRedirect(PagePath);
        });

        // Only the memory changes: the line stays where it is, the next automatic add guesses again.
        _ = app.MapPost(ForgetAislePath, (IFormCollection form, ShoppingAisleMemory memory) =>
        {
            _ = memory.Forget(form["key"].ToString());
            return Results.LocalRedirect(PagePath);
        });

        // Household memory only: the line itself does not change. Only one of the household's
        // markets (or none = any market) can be named, so a tampered form adds no free text.
        _ = app.MapPost(ProductPath, (IFormCollection form, MarketStore markets, ShoppingProductStore products, TimeProvider time) =>
        {
            var market = form["market"].ToString();
            var known = markets.Favourites().FirstOrDefault(m => m.Id == market)?.Name;
            if (market.Length == 0 || known is not null)
            {
                _ = products.Set(form["name"].ToString(), form["product"].ToString(), known, time.GetUtcNow());
            }
            return Results.LocalRedirect(PagePath);
        });

        _ = app.MapPost("/shopping/remove-recipe", (IFormCollection form, ShoppingListStore list) =>
        {
            list.RemoveRecipe(form["recipeId"].ToString());
            return Results.LocalRedirect(PagePath);
        });

        _ = app.MapPost(LeftOutPath, (IFormCollection form, ShoppingListStore list) =>
        {
            list.BuyLeftOut(form["key"].ToString());
            return Results.LocalRedirect(PagePath);
        });

        // The unused form parameter makes the endpoint antiforgery-validated like the others.
        _ = app.MapPost("/shopping/remove-done", (IFormCollection _, ShoppingListStore list) =>
        {
            list.RemoveDone();
            return Results.LocalRedirect(PagePath);
        });

        // Only the household's markets can be chosen; the same id again ends the choice.
        _ = app.MapPost(TripPath, (IFormCollection form, ShoppingListStore list, MarketStore markets) =>
        {
            var id = form["id"].ToString();
            // A market suggested from the chain choice becomes one of the household's markets
            // when a trip starts there (walking order and notes need a favourite).
            if (!markets.FavouriteIds().Contains(id) && markets.Snapshot()?.Markets.Any(m => m.Id == id) == true)
            {
                markets.ToggleFavourite(id);
            }

            if (id.Length == 0)
            {
                list.ChooseTrip(null);
            }
            else if (markets.FavouriteIds().Contains(id))
            {
                // A tile means "go there": tapped on a page that does not know yet that it is chosen, it stays.
                if (form["step"] == "now")
                {
                    list.ArriveAt(id);
                }
                else
                {
                    list.ChooseTrip(id);
                }
            }

            return Results.LocalRedirect(PagePath);
        });

        // Walking order: only for the household's markets, like choosing the trip.
        _ = app.MapPost(WalkPath, (IFormCollection form, MarketStore markets, MarketWalkOrderStore walks) =>
        {
            var id = form["id"].ToString();
            if (markets.FavouriteIds().Contains(id))
            {
                var department = form["department"].ToString();
                if (int.TryParse(form["to"], System.Globalization.CultureInfo.InvariantCulture, out var place))
                {
                    walks.MoveTo(id, department, place);
                }
                else
                {
                    walks.Move(id, department, up: form["direction"] == "up");
                }
            }

            return Results.LocalRedirect(PagePath);
        });

        _ = app.MapPost(WalkResetPath, (IFormCollection form, MarketStore markets, MarketWalkOrderStore walks) =>
        {
            var id = form["id"].ToString();
            if (markets.FavouriteIds().Contains(id))
            {
                walks.Reset(id);
            }

            return Results.LocalRedirect(PagePath);
        });

        _ = app.MapPost("/shopping/clear", (IFormCollection _, ShoppingListStore list) =>
        {
            list.Clear();
            return Results.LocalRedirect(PagePath);
        });

        // Shopping together (docs/features/shopping-together.md): the split of the trip lives on the trip card.
        // Several markets on one trip, a market per line (48b, docs/features/multi-market-trip.md).
        _ = app.MapShoppingMarketEndpoints();
        // The walk learnt from ticks, aisles written down (ADR 0079).
        _ = app.MapShoppingWalkEndpoints();
        _ = Abroad.BorderEndpoints.MapBorderEndpoints(app);
        _ = Abroad.SlipEndpoints.MapSlipEndpoints(app);
        _ = Abroad.StockUpEndpoints.MapStockUpEndpoints(app);
        _ = app.MapShoppingArrivalEndpoints();
        return app.MapShoppingTogetherEndpoints();
    }
}
