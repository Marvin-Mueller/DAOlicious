using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Import;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Api;

/// <summary>
/// A scanned product for the native app (wish 18d): the same stored products, lookup job and
/// per-minute limit as the web's scan sheet (<see cref="ProductEndpoints.LookUp"/>, ADR 0032).
/// </summary>
internal static class AppApiProducts
{
    /// <summary>Maps <c>POST /products/{barcode}</c> (check, starts a lookup) and <c>GET</c> with its <c>job</c> (how far it is).</summary>
    public static RouteGroupBuilder MapAppProducts(this RouteGroupBuilder signedIn)
    {
        _ = signedIn.MapPost("/products/{barcode}", (HttpContext ctx, string barcode, IImportJobScheduler jobs, TimeProvider time) =>
        {
            if (Gtin.Normalise(barcode) is not { } code)
            {
                return AppApi.BadRequest();
            }

            var services = ctx.RequestServices;
            var (product, job) = ProductEndpoints.LookUp(code, Products(ctx), jobs,
                services.GetRequiredService<CheckedProductStore>(), time, services.GetRequiredService<ILoggerFactory>());
            return Results.Ok(product is null && job is null
                ? new AppProductResponse(AppProductState.Busy)
                : Answer(product, job));
        });

        _ = signedIn.MapGet("/products/{barcode}", (HttpContext ctx, string barcode, Guid job, IImportJobScheduler jobs) =>
            Gtin.Normalise(barcode) is { } code
                ? Results.Ok(Answer(Products(ctx).Find(code), jobs.Find(job) is { } found && found.Barcode == code ? found : null))
                : AppApi.BadRequest());

        return signedIn;
    }

    /// <summary>Taken after the token check, never as a handler parameter: it holds the household's own label photos.</summary>
    private static IProductQuery Products(HttpContext ctx) => ctx.RequestServices.GetRequiredService<IProductQuery>();

    private static AppProductResponse Answer(ProductReadModel? product, ImportJob? job) => (product, job) switch
    {
        (not null, _) => new(AppProductState.Found, product),
        (null, { IsFinished: false }) => new(AppProductState.Looking, Job: job.Id),
        _ => new(AppProductState.Failed),
    };
}
