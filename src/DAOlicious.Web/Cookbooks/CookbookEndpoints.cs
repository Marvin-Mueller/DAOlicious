using DAOlicious.Data;
using DAOlicious.Web.Components.Pages;
using DAOlicious.Web.Import;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Planning;

namespace DAOlicious.Web.Cookbooks;

/// <summary>Saves the options and the chosen recipes of <c>/cookbook</c>. Plain form posts, antiforgery checked by the form binding.</summary>
public static class CookbookEndpoints
{
    /// <summary>Route that saves name, dedication, look and purpose.</summary>
    public const string SavePath = CookbookPage.PagePath + "/save";

    /// <summary>Route that saves which favourites are in the book.</summary>
    public const string RecipesPath = CookbookPage.PagePath + "/recipes";

    /// <summary>Route that lets a sentence fill in the whole book.</summary>
    public const string DescribePath = CookbookPage.PagePath + "/describe";

    /// <summary>Route that takes back what the last sentence did.</summary>
    public const string UndoPath = CookbookPage.PagePath + "/undo";

    /// <summary>Route that makes the PDF for a book printer; the same address serves it.</summary>
    public const string PdfPath = CookbookPage.PagePath + "/pdf";

    /// <summary>Form field: a favourite the list showed.</summary>
    public const string ListedField = "listed";

    /// <summary>Form field: a favourite that stays in the book.</summary>
    public const string RecipeField = "recipe";

    /// <summary>Value of the purpose field for a book to give away.</summary>
    public const string Gift = "gift";

    /// <summary>Registers what the cookbook needs.</summary>
    public static IServiceCollection AddCookbook(this IServiceCollection services) => services.AddTransient<CookbookBuilder>().AddTransient<CookbookSheets>();

    /// <summary>Maps the routes.</summary>
    public static IEndpointRouteBuilder MapCookbookEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(SavePath, (IFormCollection form, CookbookStore books) =>
        {
            books.Change(b => b with
            {
                Title = Cookbook.Clean(form["title"], Cookbook.MaxTitle),
                Dedication = Cookbook.Clean(form["dedication"], Cookbook.MaxDedication),
                Design = MenuDesign.IsKey(form["design"]) ? form["design"].ToString() : null,
                Gift = form["purpose"] == Gift,
                // The choice of a cover photo only shows where the look has room for one.
                Cover = form.ContainsKey("cover") ? Cookbook.Clean(form["cover"], int.MaxValue) : b.Cover,
                Before = null,
            });
            return Results.LocalRedirect(CookbookPage.Href(form[MenuDesignEndpoints.JobParam]));
        });

        _ = app.MapPost(RecipesPath, (IFormCollection form, CookbookStore books) =>
        {
            // Only what the list showed: a favourite added meanwhile on another phone stays in.
            var kept = form[RecipeField].OfType<string>().ToHashSet(StringComparer.Ordinal);
            books.Change(b => b with { LeftOut = [.. form[ListedField].OfType<string>().Where(id => !kept.Contains(id)).Distinct(StringComparer.Ordinal)], Before = null });
            return Results.LocalRedirect(CookbookPage.PagePath);
        });

        _ = app.MapPost(DescribePath, (
            IFormCollection form, DraftReading reading, CookbookBuilder builder, CookbookStore books, MenuDesignStore designs, IRecipeQuery recipes, DraftStore drafts, IImportJobScheduler jobs, Texts t) =>
        {
            var text = MenuDesignEndpoints.Sentence(form);
            if (!reading.Enabled || string.IsNullOrWhiteSpace(text))
            {
                return Results.LocalRedirect(CookbookPage.PagePath);
            }

            var print = builder.Build(recipes, t.Language.Content);
            var offered = print.Choices.Select(c => new OfferedRecipe(c.Id, c.Title, c.HasPhoto, c.Included));
            var book = books.Get();
            return Results.LocalRedirect(drafts.CreateDesign(text, book.DesignFrom(designs.GetAll(), print.Cover?.Sheet.Image is not null) with { Title = book.Title }, book.Dedication, [.. offered]) is { } id
                ? CookbookPage.Href(jobs.EnqueueDesignMenu(id).Id.ToString())
                : $"{CookbookPage.PagePath}?{SavedMenuEndpoints.ProblemParam}={MenuDesignEndpoints.ProblemLimit}");
        });

        _ = app.MapPost(UndoPath, (IFormCollection _, CookbookStore books) =>
        {
            books.Change(b => b.Before ?? b);
            return Results.LocalRedirect(CookbookPage.PagePath);
        });

        _ = app.MapPost(PdfPath, (IFormCollection _, CookbookSheets sheets, CookbookStore books, DraftStore drafts, IImportJobScheduler jobs, Texts t) =>
            OrderAsync(sheets, books, drafts, jobs, t));

        _ = app.MapGet(PdfPath, (DraftStore drafts, CookbookStore books, Texts t, HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return drafts.Cookbook() is { Pages: not null } file
                ? Results.File(file.Path, "application/pdf", $"{books.Get().Title ?? t["Cookbook.Name.Default"]}.pdf", enableRangeProcessing: true)
                : Results.LocalRedirect(CookbookOrderPage.PagePath);
        });

        return app;
    }

    private static async Task<IResult> OrderAsync(CookbookSheets sheets, CookbookStore books, DraftStore drafts, IImportJobScheduler jobs, Texts t)
    {
        var book = books.Get();
        if (await sheets.WriteAsync(book, t).ConfigureAwait(false) is not { } printed)
        {
            return Results.LocalRedirect(CookbookPage.PagePath);
        }

        lock (drafts.CookbookGate)
        {
            // The same book is kept, finished or in the making. A changed one must replace it: whoever
            // switched to the gift must not get the pages with the household's notes.
            var (last, working) = Last(drafts, jobs);
            if (last is null || !(working || last.Pages is not null) || last.Gift != book.Gift || !drafts.IsCookbookOf(last.Id, printed))
            {
                _ = jobs.EnqueueCookbookPdf(drafts.CreateCookbook(printed, book.Gift));
            }
        }

        return Results.LocalRedirect(CookbookOrderPage.PagePath);
    }

    /// <summary>The household's last book, and whether it is waiting for its layout or getting it right now.</summary>
    public static (CookbookPdfFile? File, bool Working) Last(DraftStore drafts, IImportJobScheduler jobs)
    {
        ArgumentNullException.ThrowIfNull(drafts);
        ArgumentNullException.ThrowIfNull(jobs);
        lock (drafts.CookbookGate)
        {
            // The job before the file: one that finishes in between then counts as still running, not as failed.
            var working = drafts.Cookbook() is { Pages: null } file && jobs.Recent(int.MaxValue).Any(j => j.DraftId == file.Id && !j.IsFinished);
            return (drafts.Cookbook(), working);
        }
    }
}
