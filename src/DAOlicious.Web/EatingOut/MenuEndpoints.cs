using DAOlicious.Web.Import;
using Microsoft.AspNetCore.Mvc;

namespace DAOlicious.Web.EatingOut;

/// <summary>
/// Form posts of the "Speisekarte" half of <c>/auswaerts</c> (wish 14c, ADR 0033): a menu photo
/// becomes a draft read by the ingest, the checked draft is rated by the ingest, menus can be
/// removed and put back. They only store inputs and queue jobs; nothing is read or rated here.
/// </summary>
public static class MenuEndpoints
{
    /// <summary>The page of the menu half.</summary>
    public const string PagePath = "/auswaerts/speisekarte";

    /// <summary>At most this many photos per menu (pages of one menu).</summary>
    public const int MaxFiles = 4;

    private const long MaxRequestBytes = (MaxFiles * DraftEndpoints.MaxFileBytes) + (1024 * 1024);

    /// <summary>Maps the menu endpoints (antiforgery checked by the form binding).</summary>
    public static IEndpointRouteBuilder MapMenuEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(PagePath + "/lesen", async (
            [FromForm] IFormFileCollection? files,
            DraftStore drafts,
            DraftReading reading,
            IImportJobScheduler jobs,
            CancellationToken ct) =>
        {
            var chosen = (files?.ToList() ?? []).Where(static f => f.Length > 0).ToList();
            var problem = Check(chosen, reading);
            if (problem is not null)
            {
                return Results.Redirect($"{PagePath}?problem={problem}");
            }

            var uploads = chosen.ConvertAll(static f => new DraftFile(f.FileName, f.ContentType, f.OpenReadStream()));
            try
            {
                var id = await drafts.CreateAsync(uploads, text: null, url: null, ct).ConfigureAwait(false);
                return Results.Redirect($"/import/status/{jobs.EnqueueReadMenu(id).Id}");
            }
            finally
            {
                foreach (var upload in uploads)
                {
                    await upload.Content.DisposeAsync().ConfigureAwait(false);
                }
            }
        }).WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes));

        _ = app.MapPost(PagePath + "/entwurf/{id}", (string id, [FromForm] string? language, HttpRequest request, DraftStore drafts, IImportJobScheduler jobs) =>
        {
            if (!DraftStore.IsValidId(id) || drafts.ReadMenu(id) is not { } menu)
            {
                return Results.Redirect(PagePath);
            }

            // A kept (or kept and deleted) menu is not rated again: show it, if it is still there.
            if (drafts.IsSaved(id))
            {
                return Results.Redirect($"{PagePath}?karte={Uri.EscapeDataString(id)}");
            }

            // The [FromForm] parameter makes the form binding check the antiforgery token.
            _ = language;
            var corrected = MenuReview.Apply(menu, request.Form);
            if (corrected.Dishes.Count == 0)
            {
                return Results.Redirect($"{PagePath}/entwurf/{id}?problem=empty");
            }

            drafts.WriteMenu(id, corrected);
            return Results.Redirect($"/import/status/{jobs.EnqueueRateMenu(id).Id}");
        });

        _ = app.MapPost(PagePath + "/loeschen", ([FromForm] string? id, MenuStore menus) =>
            Results.Redirect(menus.Remove(id) ? $"{PagePath}?geloescht={Uri.EscapeDataString(id!)}" : PagePath));

        _ = app.MapPost(PagePath + "/zurueck", ([FromForm] string? id, MenuStore menus) =>
            Results.Redirect(menus.Restore(id) ? $"{PagePath}?karte={Uri.EscapeDataString(id!)}" : PagePath));

        // A kept menu picked for one of the household's restaurants (wish 46b); an unknown one unlinks.
        _ = app.MapPost(PagePath + "/restaurant", (IFormCollection form, MenuStore menus, RestaurantStore restaurants) =>
        {
            var id = form["id"].ToString();
            var restaurant = restaurants.Find(form["restaurant"].ToString());
            return Results.LocalRedirect(menus.Link(id, restaurant?.Id) ? $"{PagePath}?karte={Uri.EscapeDataString(id)}" : PagePath);
        });

        // The third half of "Auswärts essen" (wish 46b) maps with the menu half.
        return app.MapRestaurantEndpoints();
    }

    /// <summary>Problem code for the page, or null when the photos can be read.</summary>
    internal static string? Check(List<IFormFile> files, DraftReading reading) => true switch
    {
        _ when !reading.Enabled => "off",
        _ when files.Count == 0 => "empty",
        _ when files.Count > MaxFiles || files.Exists(static f => f.Length > DraftEndpoints.MaxFileBytes) => "large",
        _ when !files.TrueForAll(static f => DraftStore.IsSupported(new DraftFile(f.FileName, f.ContentType, Stream.Null))) => "type",
        _ => null,
    };
}
