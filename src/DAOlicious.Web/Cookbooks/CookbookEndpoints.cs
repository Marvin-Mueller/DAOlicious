using DAOlicious.Web.Components.Pages;
using DAOlicious.Web.Planning;

namespace DAOlicious.Web.Cookbooks;

/// <summary>Saves the options and the chosen recipes of <c>/cookbook</c>. Plain form posts, antiforgery checked by the form binding.</summary>
public static class CookbookEndpoints
{
    /// <summary>Route that saves name, dedication, look and purpose.</summary>
    public const string SavePath = CookbookPage.PagePath + "/save";

    /// <summary>Route that saves which favourites are in the book.</summary>
    public const string RecipesPath = CookbookPage.PagePath + "/recipes";

    /// <summary>Form field: a favourite the list showed.</summary>
    public const string ListedField = "listed";

    /// <summary>Form field: a favourite that stays in the book.</summary>
    public const string RecipeField = "recipe";

    /// <summary>Form field: the chosen cover, when its photo is not in this book (a gift prints fewer photos).</summary>
    public const string KeptCoverField = "kept-cover";

    /// <summary>Value of the purpose field for a book to give away.</summary>
    public const string Gift = "gift";

    /// <summary>Registers what the cookbook needs.</summary>
    public static IServiceCollection AddCookbook(this IServiceCollection services) => services.AddTransient<CookbookBuilder>();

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
                Cover = form.ContainsKey("cover") ? Cookbook.Clean(form["cover"], int.MaxValue) ?? Cookbook.Clean(form[KeptCoverField], int.MaxValue) : b.Cover,
            });
            return Results.LocalRedirect(CookbookPage.PagePath);
        });

        _ = app.MapPost(RecipesPath, (IFormCollection form, CookbookStore books) =>
        {
            // Only what the list showed: a favourite added meanwhile on another phone stays in.
            var kept = form[RecipeField].OfType<string>().ToHashSet(StringComparer.Ordinal);
            books.Change(b => b with { LeftOut = [.. form[ListedField].OfType<string>().Where(id => !kept.Contains(id)).Distinct(StringComparer.Ordinal)] });
            return Results.LocalRedirect(CookbookPage.PagePath);
        });

        return app;
    }
}
