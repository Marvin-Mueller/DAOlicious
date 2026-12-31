using DAOlicious.Data;
using DAOlicious.Web.Components.Pages;
using DAOlicious.Web.Import;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Recipes;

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

    /// <summary>In front of a field's name: what the page showed in it, so only what a person changed is saved over a sentence's answer.</summary>
    public const string ShownPrefix = "was-";

    /// <summary>Form field: the design of the last sentence the page knew of.</summary>
    public const string MadeField = "made";

    /// <summary>Value of the purpose field for a book to give away.</summary>
    public const string Gift = "gift";

    /// <summary>Registers what the cookbook needs.</summary>
    public static IServiceCollection AddCookbook(this IServiceCollection services) => services.AddTransient<CookbookBuilder>().AddTransient<CookbookSheets>();

    /// <summary>Maps the routes.</summary>
    public static IEndpointRouteBuilder MapCookbookEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(SavePath, (IFormCollection form, CookbookStore books) =>
        {
            books.Change(b =>
            {
                // Only after a sentence that was answered meanwhile it matters which fields a person changed. Otherwise the
                // form's last word counts, also when it is what the page showed: a choice taken back at once.
                var answered = Answered(form, b);
                bool Changed(string field)
                {
                    return !answered || !form.TryGetValue(ShownPrefix + field, out var shown) || shown.ToString() != form[field].ToString();
                }

                return b with
                {
                    Title = Changed("title") ? Cookbook.Clean(form["title"], Cookbook.MaxTitle) : b.Title,
                    Dedication = Changed("dedication") ? Cookbook.Clean(form["dedication"], Cookbook.MaxDedication) : b.Dedication,
                    Design = Changed("design") ? Look(form) : b.Design,
                    Gift = Changed("purpose") ? form["purpose"] == Gift : b.Gift,
                    // The choice of a cover photo only shows where the look has room for one.
                    Cover = form.ContainsKey("cover") && Changed("cover") ? Cookbook.Clean(form["cover"], int.MaxValue) : b.Cover,
                    Before = StillBefore(form, b),
                };
            });
            return Results.LocalRedirect(CookbookPage.Href(form[MenuDesignEndpoints.JobParam]));
        });

        _ = app.MapPost(RecipesPath, (IFormCollection form, CookbookStore books) =>
        {
            // Only what the list showed: a favourite added meanwhile on another phone stays in.
            var listed = form[ListedField].OfType<string>().Distinct(StringComparer.Ordinal).ToList();
            var kept = form[RecipeField].OfType<string>().ToHashSet(StringComparer.Ordinal);
            var shown = form[ShownPrefix + RecipeField].OfType<string>().ToHashSet(StringComparer.Ordinal);
            books.Change(b =>
            {
                // After a sentence that chose meanwhile, only the ticks that were changed count.
                var answered = Answered(form, b);
                return b with
                {
                    LeftOut = [.. listed.Where(id => answered && kept.Contains(id) == shown.Contains(id) ? b.LeftOut?.Contains(id) == true : !kept.Contains(id))],
                    Before = StillBefore(form, b),
                };
            });
            return Results.LocalRedirect(CookbookPage.Href(form[MenuDesignEndpoints.JobParam]));
        });

        _ = app.MapPost(DescribePath, (
            IFormCollection form, DraftReading reading, CookbookBuilder builder, CookbookStore books, MenuDesignStore designs, IRecipeQuery recipes, DraftStore drafts, IImportJobScheduler jobs, ILoggerFactory logs, Texts t) =>
        {
            var text = MenuDesignEndpoints.Sentence(form);
            if (!reading.Enabled || string.IsNullOrWhiteSpace(text))
            {
                return Results.LocalRedirect(CookbookPage.PagePath);
            }

            var safe = new FailSafeRecipeQuery(recipes, logs.CreateLogger<CookbookPage>());
            var print = builder.Build(safe, t.Language.Content);
            if (safe.Failed)
            {
                // The page says that the recipes cannot be read; the sentence is not used up.
                return Results.LocalRedirect(CookbookPage.PagePath);
            }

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

        _ = app.MapGet(PdfPath, (DraftStore drafts, HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return drafts.Cookbook() is { Pages: not null } file
                ? Results.File(file.Path, "application/pdf", $"{file.Title}.pdf", enableRangeProcessing: true)
                : Results.LocalRedirect(CookbookOrderPage.PagePath);
        });

        return app;
    }

    private static string? Look(IFormCollection form) => MenuDesign.IsKey(form["design"]) ? form["design"].ToString() : null;

    /// <summary>Whether a sentence was answered after the page with this form was built.</summary>
    private static bool Answered(IFormCollection form, Cookbook book) =>
        form.TryGetValue(MadeField, out var made) && made.ToString() != (book.Made?.Key ?? "");

    /// <summary>A change by hand ends the way back, but not the one of a sentence the person has not seen the answer of.</summary>
    private static Cookbook? StillBefore(IFormCollection form, Cookbook book) => Answered(form, book) ? book.Before : null;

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
                _ = jobs.EnqueueCookbookPdf(drafts.CreateCookbook(printed, book.Title ?? t["Cookbook.Name.Default"], book.Gift));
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
