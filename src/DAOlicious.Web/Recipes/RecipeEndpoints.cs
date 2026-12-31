using System.Globalization;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Pwa;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// The household's own additions to a recipe (ADR 0012) as plain form posts,
/// antiforgery-validated by <c>UseAntiforgery()</c>. They never touch <c>recipes.db</c>.
/// </summary>
public static class RecipeEndpoints
{
    /// <summary>The recipe is gone meanwhile: nothing stored, back to the list.</summary>
    private static IResult Gone(HttpRequest request) =>
        InstantResults.Done(request, stored: false, Results.LocalRedirect(RecipeListView.Page));

    /// <summary>Maps <c>POST /recipes/favorite</c> and <c>POST /recipes/categories</c>, <c>POST /recipes/note</c>, <c>POST /recipes/tolerated</c>, <c>POST /recipes/stars</c>,
    /// delete/restore and the media endpoints.</summary>
    public static IEndpointRouteBuilder MapRecipeEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(RecipeChrome.FavoritePath, (HttpRequest request, IFormCollection form, IRecipeQuery recipes, RecipeExtrasStore extras, AudienceResolver audiences) =>
        {
            var id = form["recipeId"].ToString();
            if (recipes.GetById(id) is null)
            {
                return Gone(request);
            }

            extras.SetFavorite(id, form["favorite"] == "true", audiences.Today());
            return InstantResults.Done(request, stored: true, Results.LocalRedirect(RecipePath(id)));
        });

        // Portions the recipe is for, when its page states none or a wrong one. The recipe's own
        // number stores nothing, so a later import with a better number still applies.
        _ = app.MapPost("/recipes/servings", (IFormCollection form, IRecipeQuery recipes, RecipeExtrasStore extras) =>
        {
            var id = form["recipeId"].ToString();
            if (recipes.GetById(id) is not { } recipe)
            {
                return Results.LocalRedirect(RecipeListView.Page);
            }

            // A typo or an out-of-range number changes nothing (the field limits it anyway).
            if (!int.TryParse(form["servings"].ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var servings)
                || servings is < 1 or > Portions.MaxServings)
            {
                return Results.LocalRedirect(RecipePath(id));
            }

            extras.SetServings(id, Portions.Correction(servings, recipe.Servings));
            return Results.LocalRedirect(RecipePath(id));
        });

        // Categories: the ticked ones plus own words (comma-separated). Matching the import's
        // suggestion again stores nothing, so a later, better suggestion still applies.
        _ = app.MapPost("/recipes/categories", (IFormCollection form, IRecipeQuery recipes, RecipeExtrasStore extras) =>
        {
            var id = form["recipeId"].ToString();
            var recipe = recipes.GetById(id);
            if (recipe is null)
            {
                return Results.LocalRedirect(RecipeListView.Page);
            }

            var chosen = RecipeTags.Clean(form["tag"].Concat(form["own"].ToString().Split(',')));
            var suggested = RecipeTags.Clean(recipe.Tags ?? []);
            var same = chosen.Count == suggested.Count && chosen.All(t => RecipeTags.Has(suggested, t));
            extras.SetTags(id, form["reset"] == "true" || same ? null : chosen);
            return Results.LocalRedirect(RecipePath(id));
        });

        _ = app.MapPost("/recipes/note", (IFormCollection form, IRecipeQuery recipes, RecipeExtrasStore extras) =>
        {
            var id = form["recipeId"].ToString();
            if (recipes.GetById(id) is null)
            {
                return Results.LocalRedirect(RecipeListView.Page);
            }

            extras.SetNote(id, form["delete"] == "true" ? null : form["note"].ToString());
            return Results.LocalRedirect(RecipePath(id) + "#notiz");
        });

        // "Tolerated it?" per person after cooking: only stored and shown, never rated.
        _ = app.MapPost("/recipes/tolerated", (HttpRequest request, IFormCollection form, IRecipeQuery recipes, ProfileStore people, RecipeExtrasStore extras, AudienceResolver audiences, TimeProvider time) =>
        {
            var id = form["recipeId"].ToString();
            if (recipes.GetById(id) is null)
            {
                return Gone(request);
            }

            var stored = false;
            if (people.Find(form["personId"].ToString()) is { } person)
            {
                if (form["delete"] == "true")
                {
                    extras.RemoveTried(id, person.Id);
                    stored = true;
                }
                else if (form["tolerated"].ToString() is "true" or "false")
                {
                    var on = audiences.LocalDate(InstantReplayMiddleware.TappedAt(request, time.GetUtcNow()));
                    stored = extras.SetTried(id, person.Id, form["tolerated"] == "true", form["note"].ToString(), on);
                }
                else
                {
                    stored = extras.SetTriedNote(id, person.Id, form["note"].ToString());
                }
            }

            return InstantResults.Done(request, stored, Results.LocalRedirect(RecipePath(id) + "#vertragen"));
        });

        // Stars per person (docs/features/rating.md): taste only, never the traffic light. 0 clears them,
        // which is what the chosen star sends; the same stars twice are stored once.
        _ = app.MapPost("/recipes/stars", (HttpRequest request, IFormCollection form, ProfileStore people, RecipeExtrasStore extras, IRecipeQuery recipes, AudienceResolver audiences, TimeProvider time) =>
        {
            var recipeId = form["recipeId"].ToString();
            var person = people.Find(form["personId"].ToString());
            var parsed = int.TryParse(form["stars"].ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var stars);
            if (recipes.GetById(recipeId) is null)
            {
                return Gone(request);
            }

            var stored = false;
            if (person is not null && parsed && stars <= RatingEntry.Max)
            {
                stored = extras.SetRating(recipeId, person.Id, stars == 0 ? null : stars, audiences.LocalDate(InstantReplayMiddleware.TappedAt(request, time.GetUtcNow())));
            }

            return InstantResults.Done(request, stored, Results.LocalRedirect(RecipePath(recipeId) + "#vertragen"));
        });

        // Learning from "not tolerated": the ticked suspects go onto the person's "does not
        // tolerate" list (own experience, #70). Only words the recipe offers are taken.
        _ = app.MapPost("/recipes/tolerated/remember", (IFormCollection form, IRecipeQuery recipes, ProfileStore people) =>
        {
            var id = form["recipeId"].ToString();
            if (recipes.GetById(id) is not { } recipe)
            {
                return Results.LocalRedirect(RecipeListView.Page);
            }

            if (people.Find(form["personId"].ToString()) is not { } person)
            {
                return Results.LocalRedirect(RecipePath(id) + "#vertragen");
            }

            var offered = recipe.Flags.Select(f => f.CanonicalName).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
            var chosen = form["word"].Where(w => w is not null && offered.Contains(w)).ToList();
            if (chosen.Count == 0)
            {
                return Results.LocalRedirect(RecipePath(id) + "#vertragen");
            }

            _ = people.Save(person.Id, person.Name, ToleranceSuspects.Note(person.Settings, chosen));
            return Results.LocalRedirect($"{RecipePath(id)}?noted={Uri.EscapeDataString(person.Id)}#vertragen");
        });

        // "What didn't agree with you?" on the person page: one tap notes an ingredient that keeps
        // coming back in "No" recipes. Only words the person page offers right now are taken.
        _ = app.MapPost(CommonCausePath, (IFormCollection form, IRecipeQuery recipes, RecipeExtrasStore extras, ProfileStore people) =>
        {
            if (people.Find(form["personId"].ToString()) is not { } person)
            {
                return Results.LocalRedirect("/profile");
            }

            var posted = form["word"].ToString();
            var offered = TriedCommonCauses.For(person, extras.GetAll(), id => recipes.GetById(id));
            if (offered.FirstOrDefault(c => string.Equals(c.CanonicalName, posted, StringComparison.OrdinalIgnoreCase)) is not { } cause)
            {
                return Results.LocalRedirect(PersonPath(person.Id));
            }

            // Read and write under the store lock, so two quick taps or a parallel save from
            // another device do not drop a change (lost update); a rename in between wins.
            var saved = people.SaveIf(all => all.Any(p => p.Id == person.Id && p.Name == person.Name), person.Id, person.Name, settings => ToleranceSuspects.Note(settings, [cause.CanonicalName]));
            return saved is null
                ? Results.LocalRedirect(PersonPath(person.Id))
                : Results.LocalRedirect($"{PersonPath(person.Id)}?cause={Uri.EscapeDataString(cause.CanonicalName)}&name={Uri.EscapeDataString(cause.DisplayName)}#ursachen");
        });

        // Delete with undo (ADR 0013): hidden at once, gone for good after RecipeTrash.KeepDays.
        _ = app.MapPost(RecipeChrome.DeletePath, (IFormCollection form, IRecipeQuery recipes, RecipeTrash trash, HomemadeView homemade, IImportJobScheduler jobs) =>
        {
            var id = form["recipeId"].ToString();
            if (recipes.GetById(id) is null)
            {
                return Results.LocalRedirect(RecipeListView.Page);
            }

            HomemadeEndpoints.UnlinkAll(homemade, jobs, id);
            trash.Delete(id);
            return Results.LocalRedirect($"{RecipeListView.Page}?{DeletedParam}={Uri.EscapeDataString(id)}");
        });

        _ = app.MapPost("/recipes/restore", (IFormCollection form, RecipeTrash trash) =>
        {
            var id = form["recipeId"].ToString();
            trash.Restore(id);
            return Results.LocalRedirect(RecipePath(id));
        });

        _ = app.MapRecipeMediaEndpoints();
        _ = app.MapOwnVersionEndpoints();
        _ = app.MapHomemadeEndpoints();
        _ = app.MapRecipeGapEndpoints();
        return app.MapRecipeSharing();
    }

    /// <summary>Query parameter on the list after a delete: the id, for the undo toast.</summary>
    public const string DeletedParam = "deleted";

    /// <summary>Form target of "What didn't agree with you?" on the person page.</summary>
    public const string CommonCausePath = "/profile/cause/remember";

    /// <summary>Path of a person's settings page.</summary>
    public static string PersonPath(string id) => $"/profile/person/{Uri.EscapeDataString(id)}";

    /// <summary>Path of a recipe page.</summary>
    public static string RecipePath(string id) => $"/recipe/{Uri.EscapeDataString(id)}";
}
