using System.Globalization;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Shopping.Receipts;

namespace DAOlicious.Web.Shopping.Abroad;

/// <summary>
/// One tap per step of an export slip (stamped, redeemed, none given) and per thing to take along
/// (docs/features/shopping-abroad.md, stage 3). Plain form posts that patch the page in place.
/// </summary>
public static class SlipEndpoints
{
    /// <summary>One step of one slip: <c>id</c> and one of <c>stamped</c>, <c>digital</c>, <c>redeemed</c> (1 or 0) or <c>remove</c>.</summary>
    public const string StepPath = "/shopping/slips/step";

    /// <summary>Something to take along: its key as <c>pack</c> or <c>unpack</c>.</summary>
    public const string PackPath = "/shopping/slips/pack";

    /// <summary>Field of the receipt check: what the receipt came to.</summary>
    public const string TotalField = "total";

    /// <summary>Field of the receipt check: slips of this shop were redeemed with it.</summary>
    public const string RedeemedField = "slips-redeemed";

    /// <summary>Field of the receipt check: the receipt's printed time of day.</summary>
    public const string TimeField = "time";

    /// <summary>Field of the receipt check: ids of the slips meant.</summary>
    public const string SlipField = "slip";

    /// <summary>Field of the receipt check: the scanned form has its customs stamp.</summary>
    public const string StampedField = "slip-stamped";

    /// <summary>Field of the receipt check: the customs form itself was scanned.</summary>
    public const string PaperField = "slip-paper";

    /// <summary>Value of the shop on a scanned form with price rows: none of the listed shops, so only the prices are saved.</summary>
    public const string NoSlipShop = "none";

    /// <summary>Field of a thing to take along: tapped on the start page, so the tap comes back there.</summary>
    public const string TodayField = "today";

    /// <summary>Maps the posts.</summary>
    public static IEndpointRouteBuilder MapSlipEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(StepPath, (IFormCollection form, ExportSlipStore slips, TimeProvider time) =>
        {
            var id = form["id"].ToString();
            if (form.ContainsKey("remove"))
            {
                slips.Remove(id);
            }
            else if (form.ContainsKey("redeemed"))
            {
                slips.Redeem(id, form["redeemed"] == "1", time.GetUtcNow());
            }
            else if (form.ContainsKey("digital"))
            {
                slips.GoDigital(id, form["digital"] == "1");
            }
            else if (form.ContainsKey("stamped"))
            {
                slips.Stamp(id, form["stamped"] == "1", time.GetUtcNow());
            }

            // From the page after a receipt: back there, with the same confirmation.
            return Results.LocalRedirect(int.TryParse(form[ShoppingPriceEndpoints.NotedParam], NumberStyles.None, CultureInfo.InvariantCulture, out var noted)
                ? $"{ReceiptCheck.PagePath}?{ShoppingPriceEndpoints.NotedParam}={noted}&{ShoppingPriceEndpoints.SlipParam}={Uri.EscapeDataString(id)}{(form.ContainsKey(ShoppingPriceEndpoints.FormParam) ? $"&{ShoppingPriceEndpoints.FormParam}=1" : "")}"
                : ShoppingEndpoints.PagePath);
        });

        _ = app.MapPost(PackPath, (IFormCollection form, BorderTripStore trips, AudienceResolver audiences, TimeProvider time) =>
        {
            var packed = form.ContainsKey("pack");
            trips.Pack(form[packed ? "pack" : "unpack"], packed, TakeAlong.Since(audiences), time.GetUtcNow());
            return Results.LocalRedirect(form.ContainsKey(TodayField) ? "/" : ShoppingEndpoints.PagePath);
        });

        return app;
    }

    /// <summary>
    /// What a saved receipt means for the slips: those the person said were redeemed with it are done,
    /// and a receipt above the limit earns a new one. Every receipt from abroad counts towards its day.
    /// </summary>
    /// <returns>The slip of this receipt, or null.</returns>
    internal static ExportSlip? Settle(IFormCollection form, ExportSlipStore slips, Market? shop, DateOnly day, string? home, DateTimeOffset now)
    {
        if (shop is null)
        {
            return null;
        }

        if (form[RedeemedField] == "1")
        {
            slips.Redeem(shop.Id, [.. form[SlipField].OfType<string>()], day, now);
        }

        var earned = Earned(form, slips, shop, day, home, now);
        if (earned is not null && form[StampedField] == "1")
        {
            slips.Stamp(earned.Id, stamped: true, now);
        }

        return earned;
    }

    /// <summary>Whether the posted receipt earns a slip at all.</summary>
    internal static bool Gives(IFormCollection form, Market? shop, DateOnly? day, string? home) =>
        shop is not null && day is { } bought && PaidPrice.TryParse(form[TotalField], out var total) && ExportSlip.Of(shop, bought, total, home) is { Earns: true };

    private static ExportSlip? Earned(IFormCollection form, ExportSlipStore slips, Market shop, DateOnly day, string? home, DateTimeOffset now) =>
        PaidPrice.TryParse(form[TotalField], out var total) && ExportSlip.Of(shop, day, total, home) is { } slip
            && slips.Add(slip with { Time = form[TimeField].ToString() is { Length: > 0 and <= 20 } at ? at : null, SavedAt = now }, paper: form[PaperField] == "1") is { Earns: true } earned ? earned : null;
}
