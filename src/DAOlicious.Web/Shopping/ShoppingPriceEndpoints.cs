using System.Globalization;
using DAOlicious.Data;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// "Note prices" under the ticked-off lines of the shopping list: a plain form post with one
/// amount per line (antiforgery via <c>UseAntiforgery()</c>, form parameter). Back to the list
/// with <c>?prices=&lt;count&gt;</c>, which shows a short confirmation. The receipt check
/// (<c>/shopping/receipt</c>, ADR 0030) posts the same form with the receipt's market and date.
/// </summary>
public static class ShoppingPriceEndpoints
{
    /// <summary>Where the form posts.</summary>
    public const string Path = "/shopping/prices";

    /// <summary>Query key of the confirmation on the list.</summary>
    public const string NotedParam = "prices";

    /// <summary>Query key of the export slip the receipt earned.</summary>
    public const string SlipParam = "slip";

    /// <summary>Query key: that slip was saved from its scanned form, not from a receipt.</summary>
    public const string FormParam = "form";

    /// <summary>Query key: the form came back because it gives no slip as it was sent.</summary>
    public const string NoSlipParam = "noslip";

    /// <summary>Maps <see cref="Path"/>.</summary>
    public static IEndpointRouteBuilder MapShoppingPriceEndpoints(this IEndpointRouteBuilder app)
    {
        _ = Receipts.ReceiptUploadEndpoints.MapReceiptUploadEndpoints(app);

        _ = app.MapPost(Path, (IFormCollection form, HttpContext ctx, ShoppingListStore list, MarketStore markets, ShoppingPriceStore prices,
            Receipts.ReceiptAliasStore aliases, ShoppingProductStore products, BoughtProductStore boughtProducts, Import.DraftStore drafts, AudienceResolver audiences, Localization.Texts texts, TimeProvider time) =>
        {
            var names = form["name"];
            var amounts = form["price"];
            var typed = Enumerable.Range(0, Math.Min(Math.Min(names.Count, amounts.Count), ShoppingEndpoints.MaxSyncChanges))
                .Select(i => (names[i], amounts[i], (PackSize?)null));
            var now = time.GetUtcNow();
            // From the receipt check (/shopping/receipt): the market and date the person confirmed there.
            var fromReceipt = form.ContainsKey(Receipts.ReceiptCheck.Marker);
            var file = form[Receipts.ReceiptCheck.Marker].ToString();
            // A customs form without items is only about its slip: it goes once that is saved.
            var onlySlip = fromReceipt && names.Count == 0 && drafts.PaperSlipOf(file) is not null;
            var shop = fromReceipt
                ? markets.Favourites().FirstOrDefault(m => m.Id == form["market"].ToString())
                : MarketTrip.Chosen(markets.Favourites(), list.TripMarketId());
            var home = Abroad.MarketCountry.Home(texts.Language, markets.Favourites());
            // A customs form that gives no slip as it stands (no shop, no day) goes back before anything is saved,
            // unless the person said its shop is none of theirs: then it is a receipt like any other.
            var paper = fromReceipt && form.ContainsKey(Abroad.SlipEndpoints.PaperField) && form["market"] != Abroad.SlipEndpoints.NoSlipShop;
            if (paper && !Abroad.SlipEndpoints.Gives(form, shop, Receipts.ReceiptCheck.Day(form["date"], audiences.Today()), home))
            {
                return Results.LocalRedirect(NoSlip(file, form));
            }

            IReadOnlyList<(string Item, string Product)> kept = [];
            IReadOnlyList<(string Item, string Product)> printed = [];
            IReadOnlyList<(string? Text, string? Item)> learned = [];
            if (fromReceipt)
            {
                // A read photo or PDF is not kept once its prices are saved (ADR 0030, privacy).
                if (!onlySlip)
                {
                    drafts.DeleteReceipt(file);
                }

                // Lines picked by hand for an item: their price fills an empty field, and they are remembered.
                var sources = form["source"];
                var lines = form["line"];
                var packs = form["pack"];
                // Lines the person ticked "keep as our product" for; saved with the market below.
                IReadOnlyList<(string?, string?, string?)> rows =
                    [.. typed.Select((row, i) => (row.Item1, i < lines.Count ? lines[i] : null, i < sources.Count ? sources[i] : null))];
                kept = Receipts.ReceiptCheck.Kept(rows, form["keep"]);
                var (picked, taught) = Receipts.ReceiptCheck.Picked(
                    [.. typed.Select((row, i) => (row.Item1, row.Item2, i < sources.Count ? sources[i] : null, i < packs.Count ? packs[i] : null))]);
                typed = picked;
                learned = taught;
                // A row whose price was cleared is no purchase of that item.
                printed = Receipts.ReceiptCheck.Kept(rows, picked
                    .Select((row, i) => PaidPrice.TryParse(row.Amount, out _) ? i.ToString(CultureInfo.InvariantCulture) : null));
            }

            var market = shop?.Name;
            // The market says what is paid there; a receipt near the border may print both currencies.
            var currency = (shop is null ? null : Abroad.MarketCountry.Currency(shop)) ?? Currencies.Currency.Known(form["currency"]);
            var at = fromReceipt ? Receipts.ReceiptCheck.At(form["date"], now) : now;
            var noted = 0;
            var household = ctx.RequestServices.CurrentHousehold();
            IReadOnlyList<BoughtItem> bought = [];
            Abroad.ExportSlip? slip = null;
            void Save()
            {
                noted = prices.Note(typed, market, at, currency);
                // Without a date that can be right, the receipt says nothing about when it was bought.
                if (fromReceipt && Receipts.ReceiptCheck.Day(form["date"], audiences.Today()) is { } day)
                {
                    var paid = typed.Where(t => PaidPrice.TryParse(t.Item2, out _)).Select(t => t.Item1).ToList();
                    bought = list.NoteBought(paid, day);
                    foreach (var (item, product) in printed)
                    {
                        _ = boughtProducts.Note(item, product, market, day, at);
                    }

                    if (now - at < TripPutAway.ReceiptDays)
                    {
                        TripPutAway.TickForgotten(household, paid, now);
                    }

                    slip = Abroad.SlipEndpoints.Settle(form, household.ExportSlips, shop, day, home,
                        time.GetUtcNow()); // not "now": what the receipt itself just ticked is covered by it
                }

                _ = aliases.Remember(learned, now);
                foreach (var (item, product) in kept)
                {
                    _ = products.Learn(item, product, market, at);
                }
            }

            if (fromReceipt)
            {
                _ = household.Record(HistorySource.Receipt, now, Save, Accounts.SignedIn.Account(ctx)?.Name, market, bought: () => bought);
            }
            else
            {
                Save(); // typed by hand
            }

            if (onlySlip && slip is null)
            {
                return Results.LocalRedirect(NoSlip(file, form));
            }

            if (onlySlip)
            {
                drafts.DeleteReceipt(file);
            }

            return Results.LocalRedirect(fromReceipt
                ? $"{Receipts.ReceiptCheck.PagePath}?{NotedParam}={noted}{(slip is null ? "" : $"&{SlipParam}={slip.Id}")}{(paper && slip is not null ? $"&{FormParam}=1" : "")}"
                : $"{ShoppingEndpoints.PagePath}?{NotedParam}={noted}");
        });

        return app;
    }

    /// <summary>Back to the check with the reason and with what the person chose there, so nothing has to be chosen twice.</summary>
    private static string NoSlip(string file, IFormCollection form) =>
        $"{Back(file)}&{NoSlipParam}={(form.ContainsKey(Abroad.SlipEndpoints.StampedField) ? 1 : 0)}"
        + $"&market={Uri.EscapeDataString(form["market"].ToString())}&date={Uri.EscapeDataString(form["date"].ToString())}";

    /// <summary>The check of a receipt that is still kept.</summary>
    private static string Back(string file) =>
        $"{Receipts.ReceiptCheck.PagePath}?{Receipts.ReceiptUploadEndpoints.ReceiptParam}={Uri.EscapeDataString(file)}";
}
