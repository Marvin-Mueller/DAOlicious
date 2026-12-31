using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Import;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Operations;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.FileProviders;

namespace DAOlicious.Web.Cookbooks;

/// <summary>
/// Hands the cookbook to the ingest, which lays it out for a book printer (ADR 0100): the sheets of
/// <c>/cookbook</c> as markup, and the files they show. The ingest reads no other file.
/// </summary>
public sealed class CookbookSheets(
    CookbookBuilder builder, MenuDesignStore designs, IRecipeQuery recipes, RecipePhotoStore photos,
    OpsPaths paths, IWebHostEnvironment web, IServiceProvider services, ILoggerFactory logs)
{
    /// <summary>Version of the contract with <c>daolicious_ingest.book_pdf</c>.</summary>
    private const int Version = 1;

    private const string DownloadedImages = "/recipe-images/";

    private static readonly string[] Fonts = ["fonts/fraunces-soft-latin.woff2", "fonts/fraunces-soft-italic-latin.woff2", "fonts/hankengrotesk-latin.woff2"];

    /// <summary>What the ingest needs, as JSON; null when the book is empty or the recipes cannot be read.</summary>
    /// <param name="book">The book as set up when it was ordered: another phone may change it meanwhile.</param>
    /// <param name="t">The language it is printed in.</param>
    public async Task<string?> WriteAsync(Cookbook book, Texts t)
    {
        ArgumentNullException.ThrowIfNull(book);
        ArgumentNullException.ThrowIfNull(t);
        var safe = new FailSafeRecipeQuery(recipes, logs.CreateLogger<CookbookSheets>());
        var print = builder.Build(book, safe, t.Language.Content);
        if (safe.Failed || print.Recipes.Count == 0)
        {
            return null;
        }

        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        string? Shown(string? image)
        {
            if (image is null || FileOf(image) is not { } file)
            {
                return null;
            }

            files[image] = file;
            return image;
        }

        var design = book.DesignFrom(designs.GetAll(), print.Cover?.Sheet.Image is not null);
        var title = book.Title ?? t["Cookbook.Name.Default"];
        foreach (var asset in design.Art is { } art ? [.. Fonts, art] : Fonts)
        {
            files[asset] = web.WebRootFileProvider.GetFileInfo(asset).PhysicalPath ?? throw new InvalidOperationException($"{asset} is not on disk.");
        }

        var renderer = new HtmlRenderer(services, logs);
        await using var rendering = renderer.ConfigureAwait(false);
        var sheets = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var html = new List<string>
            {
                await RenderAsync<CookbookCover>(renderer, new()
                {
                    [nameof(CookbookCover.Title)] = title,
                    [nameof(CookbookCover.Dedication)] = book.Dedication,
                    [nameof(CookbookCover.Photo)] = Shown(print.Cover?.Sheet.Image),
                    [nameof(CookbookCover.Art)] = design.Art,
                }).ConfigureAwait(true),
                await RenderAsync<CookbookContents>(renderer, new()
                {
                    [nameof(CookbookContents.Recipes)] = print.Recipes,
                    [nameof(CookbookContents.Pages)] = true,
                    [nameof(CookbookContents.Disclaimer)] = book.Gift ? null : t["About.Disclaimer"],
                }).ConfigureAwait(true),
            };
            foreach (var recipe in print.Recipes)
            {
                html.Add(await RenderAsync<CookbookRecipeSheet>(renderer, new()
                {
                    [nameof(CookbookRecipeSheet.Recipe)] = recipe with
                    {
                        Sheet = recipe.Sheet with { Image = Shown(recipe.Sheet.Image) },
                        Photos = [.. recipe.Photos.Select(Shown).OfType<string>()],
                    },
                    [nameof(CookbookRecipeSheet.BookTitle)] = title,
                    [nameof(CookbookRecipeSheet.Gift)] = book.Gift,
                    [nameof(CookbookRecipeSheet.Art)] = design.Art,
                }).ConfigureAwait(true));
            }

            return html;
        }).ConfigureAwait(false);

        return JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["v"] = Version,
            ["lang"] = t.Language.Culture.TwoLetterISOLanguageName,
            ["title"] = title,
            ["look"] = design.Css,
            ["notes"] = t["Cookbook.Notes"],
            ["sheets"] = sheets,
            ["files"] = files,
        });
    }

    private static async Task<string> RenderAsync<T>(HtmlRenderer renderer, Dictionary<string, object?> parameters)
        where T : IComponent =>
        (await renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters)).ConfigureAwait(true)).ToHtmlString();

    /// <summary>The file behind the web path of a photo; null when it is gone.</summary>
    private string? FileOf(string image)
    {
        if (image.StartsWith(RecipePhotoPaths.Own, StringComparison.Ordinal))
        {
            return photos.Find(image[RecipePhotoPaths.Own.Length..])?.Path;
        }

        if (!image.StartsWith(DownloadedImages, StringComparison.Ordinal) || !Directory.Exists(paths.ImagesPath))
        {
            return null;
        }

        using var downloaded = new PhysicalFileProvider(paths.ImagesPath);
        return downloaded.GetFileInfo(image[DownloadedImages.Length..]) is { Exists: true, PhysicalPath: { } path } ? path : null;
    }
}
