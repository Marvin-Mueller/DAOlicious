using System.Globalization;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Diary;

/// <summary>
/// Form posts of the food and symptom diary (ADR 0025): log a meal, log complaints, delete an
/// entry. Every post checks that the person's diary is visible to the request
/// (<see cref="DiaryAccess"/>). A meal from the collection stores a snapshot of its foods
/// (stored lines and flags, read only).
/// </summary>
public static class DiaryEndpoints
{
    /// <summary>The diary page.</summary>
    public const string PagePath = "/tagebuch";

    /// <summary>Format of the time field (<c>input type="datetime-local"</c>).</summary>
    public const string TimeFormat = "yyyy-MM-dd'T'HH:mm";

    /// <summary>Link to a person's diary, optionally with a confirmation.</summary>
    public static string PageHref(string personId, string? saved = null) =>
        $"{PagePath}?person={Uri.EscapeDataString(personId)}" + (saved is null ? "" : $"&eingetragen={saved}");

    /// <summary>Maps the diary endpoints.</summary>
    public static IEndpointRouteBuilder MapDiaryEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost("/tagebuch/mahlzeit", (HttpContext ctx, IFormCollection form, DiaryStore diary, IRecipeQuery recipes,
            AudienceResolver audiences, TimeProvider time, Localization.Texts texts) =>
        {
            if (DiaryAccess.Find(ctx, audiences.People, form["personId"].ToString()) is not { } person)
            {
                return Results.LocalRedirect(PagePath);
            }

            var now = time.GetUtcNow();
            var at = ParseTime(form["at"].ToString(), audiences, now);
            var entry = MealFrom(form["recipeId"].ToString(), form["what"].ToString(), recipes, texts.Language.Content) is { } meal
                ? meal with { PersonId = person.Id, At = at, Note = form["note"].ToString() }
                : null;
            return Results.LocalRedirect(PageHref(person.Id, entry is not null && diary.Add(entry, now) ? "mahlzeit" : "fehlt"));
        });

        _ = app.MapPost("/tagebuch/beschwerden", (HttpContext ctx, IFormCollection form, DiaryStore diary, AudienceResolver audiences, TimeProvider time) =>
        {
            if (DiaryAccess.Find(ctx, audiences.People, form["personId"].ToString()) is not { } person)
            {
                return Results.LocalRedirect(PagePath);
            }

            var kinds = Complaints.None;
            foreach (var value in form["complaint"])
            {
                if (Enum.TryParse<Complaints>(value, out var kind) && DiaryEntry.ComplaintKinds.Contains(kind))
                {
                    kinds |= kind;
                }
            }

            var strength = int.TryParse(form["strength"].ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var s) ? s : 0;
            var now = time.GetUtcNow();
            var entry = new DiaryEntry("", person.Id, ParseTime(form["at"].ToString(), audiences, now), DiaryKind.Complaint,
                Complaints: kinds, Strength: strength, Note: form["note"].ToString());
            return Results.LocalRedirect(PageHref(person.Id, diary.Add(entry, now) ? "beschwerden" : "fehlt"));
        });

        _ = app.MapPost("/tagebuch/loeschen", (HttpContext ctx, IFormCollection form, DiaryStore diary, AudienceResolver audiences, TimeProvider time) =>
        {
            if (DiaryAccess.Find(ctx, audiences.People, form["personId"].ToString()) is not { } person)
            {
                return Results.LocalRedirect(PagePath);
            }

            diary.Remove(form["id"].ToString(), person.Id, time.GetUtcNow());
            return Results.LocalRedirect(PageHref(person.Id, "geloescht"));
        });

        return app;
    }

    /// <summary>
    /// The meal for a recipe id or a typed text: an id, or a text that is exactly a recipe title
    /// (case ignored), takes the recipe with its foods; any other text stays free text.
    /// Null when neither is given.
    /// </summary>
    public static DiaryEntry? MealFrom(string? recipeId, string? what, IRecipeQuery recipes, ContentLanguage? language)
    {
        ArgumentNullException.ThrowIfNull(recipes);
        var text = DiaryEntry.Clean(what);
        var id = recipeId;
        if (string.IsNullOrWhiteSpace(id) && text is not null)
        {
            id = recipes.Query(new RecipeFilter(HideRed: false, Language: language))
                .FirstOrDefault(r => string.Equals(r.Title.Trim(), text, StringComparison.OrdinalIgnoreCase))?.Id;
        }

        if (!string.IsNullOrWhiteSpace(id) && recipes.GetById(id) is { } recipe)
        {
            var foods = DiaryFoods.Snapshot(recipe.Ingredients.Select(i => i.CanonicalName), recipe.Flags.Select(RecipeEvaluation.ToDomain));
            var title = language is null ? recipe.Title : recipes.GetById(id, language)?.Title ?? recipe.Title;
            return new DiaryEntry("", "", default, DiaryKind.Meal, recipe.Id, title, foods);
        }

        return text is null ? null : new DiaryEntry("", "", default, DiaryKind.Meal, Title: text);
    }

    /// <summary>The time field as a moment in the household's zone; empty, broken or future values mean now.</summary>
    public static DateTimeOffset ParseTime(string? value, AudienceResolver audiences, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(audiences);
        if (!DateTime.TryParseExact(value, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
        {
            return now;
        }

        var at = audiences.FromLocal(local);
        return at > now || at < now.AddDays(-DiaryStore.KeepDays) ? now : at;
    }
}
