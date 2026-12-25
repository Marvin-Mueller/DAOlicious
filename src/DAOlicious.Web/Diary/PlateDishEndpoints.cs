using DAOlicious.Domain;
using DAOlicious.Web.EatingOut;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Diary;

/// <summary>
/// The form of a dish guessed from a photo (docs/features/plate-photo.md). Every tap keeps the
/// corrections in the plate folder and shows the new span, an added food is rated by the ingest,
/// saving logs the meal with its confirmed foods. Nothing is looked up or guessed here.
/// </summary>
public static class PlateDishEndpoints
{
    /// <summary>Form field naming the button that saves the meal; every other post only keeps the corrections.</summary>
    public const string StepField = "step";

    /// <summary>Value of <see cref="StepField"/> that logs the meal.</summary>
    public const string SaveStep = "save";

    /// <summary>Prefix of an answer's field, followed by the food's canonical name; the value is <c>yes</c>, <c>no</c> or empty.</summary>
    public const string AnswerPrefix = "ask-";

    /// <summary>Most foods a person can add to one dish.</summary>
    public const int MaxAdded = 20;

    /// <summary>The review page of a plate folder.</summary>
    /// <param name="id">The plate folder.</param>
    /// <param name="from">Where the photo was taken from (<see cref="PlateEndpoints.FromParam"/>).</param>
    /// <param name="job">The job the page waits for.</param>
    /// <param name="problem">Problem code of the last post.</param>
    public static string PageHref(string id, string? from = null, Guid? job = null, string? problem = null)
    {
        string?[] query =
        [
            from == PlateEndpoints.FromEatingOut ? $"{PlateEndpoints.FromParam}={from}" : null,
            job is null ? null : $"{PlateEndpoints.JobParam}={job}",
            problem is null ? null : $"{PlateEndpoints.ProblemParam}={problem}",
        ];
        var parts = query.OfType<string>().ToList();
        return $"{PlateEndpoints.Path}/{id}" + (parts.Count == 0 ? "" : "?" + string.Join('&', parts));
    }

    /// <summary>Maps the form's route.</summary>
    public static IEndpointRouteBuilder MapPlateDishEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(PlateEndpoints.Path + "/{id}", (string id, HttpContext ctx, IFormCollection form, AudienceResolver audiences,
            DraftStore drafts, IImportJobScheduler jobs, DiaryStore diary, TimeProvider time) =>
        {
            var from = form[PlateEndpoints.FromParam].ToString();
            var owner = drafts.PlateOwner(id);
            if (DiaryAccess.Find(ctx, audiences.People, owner) is null
                || DiaryAccess.Find(ctx, audiences.People, form["personId"].ToString()) is not { } person
                || drafts.PlateDishOf(id, owner) is not { } dish)
            {
                return Results.LocalRedirect(PageHref(DraftStore.IsValidId(id) ? id : "gone", from));
            }

            var review = Corrected(dish, drafts.PlateReviewOf(id)?.Settled(dish), form, person.Id);
            drafts.WritePlateReview(id, review);
            if (Typed(form["add"].ToString()).Count > 0)
            {
                // Also when the meal was to be saved: the new food may be the one that matters.
                return Results.LocalRedirect(PageHref(id, from, jobs.EnqueueMatchPlate(id).Id));
            }

            if (form[StepField] != SaveStep)
            {
                return Results.LocalRedirect(PageHref(id, from));
            }

            var now = time.GetUtcNow();
            var guess = new PlateGuess(dish, review.Answers, person.Settings, language: null);
            var meal = new DiaryEntry(
                StoreText.NewId(), person.Id, DiaryEndpoints.ParseTime(review.At, audiences, now), DiaryKind.Meal,
                Title: review.Name, Foods: guess.Foods(), Nutrition: guess.Nutrition?.Values);
            if (!diary.Add(meal, now))
            {
                return Results.LocalRedirect(PageHref(id, from, problem: "name"));
            }

            _ = ctx.RequestServices.CurrentHousehold().RecordMeal(person.Id, meal.Id, now);
            drafts.DeletePlate(id, owner);
            return Results.LocalRedirect(DiaryEndpoints.PageHref(person.Id, "mahlzeit"));
        });

        return app;
    }

    /// <summary>
    /// The corrections after a post. Only foods of the dish count; one the form did not show (it was
    /// rated in the meantime) keeps its state; typing a food again brings it back once it is rated
    /// (<see cref="PlateReview.Settled"/>).
    /// </summary>
    internal static PlateReview Corrected(PlateDish dish, PlateReview? before, IFormCollection form, string personId)
    {
        ArgumentNullException.ThrowIfNull(dish);
        ArgumentNullException.ThrowIfNull(form);
        var known = dish.Foods.Select(f => f.CanonicalName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var isIn = (before?.In ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var isOut = (before?.Out ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var chosen = form["food"].OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var food in form["shown"].OfType<string>().Where(known.Contains))
        {
            _ = chosen.Contains(food) ? isOut.Remove(food) : isOut.Add(food);
        }

        foreach (var (field, answer) in form.Where(f => f.Key.StartsWith(AnswerPrefix, StringComparison.Ordinal)))
        {
            var food = field[AnswerPrefix.Length..];
            if (!known.Contains(food))
            {
                continue;
            }

            _ = isIn.Remove(food);
            _ = isOut.Remove(food);
            _ = answer.ToString() switch
            {
                "yes" => isIn.Add(food),
                "no" => isOut.Add(food),
                _ => false,
            };
        }

        var typed = Typed(form["add"].ToString());
        // Words handed back into the field and taken out of it are not wanted any more.
        var added = (before?.Added ?? []).Except(before?.Pending ?? [], StringComparer.OrdinalIgnoreCase);
        return new PlateReview(
            personId,
            Clean(form["name"].ToString()),
            [.. isIn],
            [.. isOut],
            [.. added.Concat(typed).Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxAdded)],
            Enum.TryParse<PortionSize>(form["portion"].ToString(), out var portion) && Enum.IsDefined(portion) ? portion : PortionSize.Normal,
            form["at"].ToString(),
            typed);
    }

    private static List<string> Typed(string text) => [.. text.Split([',', '\n']).Select(Clean).Where(t => t.Length > 0)];

    private static string Clean(string text)
    {
        // One space between words, as the ingest writes them back: the rating is matched by the typed word.
        var clean = string.Join(' ', (DiaryEntry.Clean(text) ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return clean.Length > MenuReview.MaxText ? clean[..MenuReview.MaxText].TrimEnd() : clean;
    }
}
