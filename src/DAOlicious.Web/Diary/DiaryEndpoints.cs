using System.Globalization;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Pwa;
using DAOlicious.Web.Recipes;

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
    public const string PagePath = "/diary";

    /// <summary>Format of the time field (<c>input type="datetime-local"</c>).</summary>
    public const string TimeFormat = "yyyy-MM-dd'T'HH:mm";

    /// <summary>Link to a person's diary, optionally with a confirmation.</summary>
    public static string PageHref(string personId, string? saved = null) =>
        $"{PagePath}?person={Uri.EscapeDataString(personId)}" + (saved is null ? "" : $"&added={saved}");

    /// <summary>Maps the diary endpoints.</summary>
    public static IEndpointRouteBuilder MapDiaryEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPlateEndpoints();
        _ = app.MapDiaryCooked();
        DiaryDayEndpoints.Map(app);
        MapPost(app, "/diary/meal", (ctx, form, person, now) =>
        {
            var services = ctx.RequestServices;
            var at = ParseTime(form["at"].ToString(), services.GetRequiredService<AudienceResolver>(), now);
            var saved = LogMeal(services, person, form["recipeId"], form["what"], at, now, meal => TestMarked(meal, form) with { Note = form["note"].ToString() });
            if (saved != NothingSaved)
            {
                // A meal picked from a plate photo's candidates: the folder is no longer needed (docs/features/plate-photo.md).
                services.GetRequiredService<Import.DraftStore>().DeletePlate(form[PlateEndpoints.PlateParam].ToString(), person.Id);
            }

            return saved;
        });

        MapPost(app, "/diary/symptoms", (ctx, form, person, now) =>
        {
            var at = ParseTime(form["at"].ToString(), ctx.RequestServices.GetRequiredService<AudienceResolver>(), now);
            var saved = ctx.RequestServices.GetRequiredService<DiaryStore>().Add(ComplaintFrom(form, person.Id, at), now);
            if (saved)
            {
                ctx.RequestServices.GetRequiredService<RecipeExtrasStore>().WithdrawEarly(person.Id, at);
                DiaryDayEndpoints.FromForm(ctx, form, person, at, now);
            }

            return saved ? "beschwerden" : NothingSaved;
        });

        // "Without complaints" for one day (today or an earlier day of the timeline): only such a
        // day, or one with complaints, lets its meals count as tolerated (DiaryPatterns.Known).
        MapPost(app, "/diary/no-symptoms", (ctx, form, person, now) =>
        {
            var services = ctx.RequestServices;
            var audiences = services.GetRequiredService<AudienceResolver>();
            var diary = services.GetRequiredService<DiaryStore>();
            // A day with complaints keeps them alone: both answers would contradict each other in the timeline and the report.
            return NoComplaintsAt(form["day"].ToString(), audiences, now) is { } at
                && !HasComplaints(diary, person.Id, audiences.LocalDate(at), audiences)
                && MarkNoComplaints(diary, person.Id, at, audiences, now)
                ? "ohne-beschwerden"
                : NothingSaved;
        });

        MapPost(app, "/diary/delete", (ctx, form, person, now) =>
        {
            var diary = ctx.RequestServices.GetRequiredService<DiaryStore>();
            var id = form["id"].ToString();
            return RemovedState.Apply(form, () => diary.Remove(id, person.Id, now), () => diary.Restore(id, person.Id, now))
                ? "geloescht"
                : NothingSaved;
        });

        // Elimination diet: start a phase or end the diet (ADR 0025, stage 4). Starting the low
        // FODMAP avoidance ticks all six groups in the person's settings, so the traffic light helps.
        MapPost(app, "/diary/phase", (ctx, form, person, now) =>
        {
            var services = ctx.RequestServices;
            var phase = Enum.TryParse<DietPhase>(form["phase"].ToString(), out var p) && Enum.IsDefined(p) ? p : (DietPhase?)null;
            var diet = Enum.TryParse<EliminationDiet>(form["diet"].ToString(), out var d) && Enum.IsDefined(d) ? d : EliminationDiet.Histamine;
            if (phase is not { } chosen
                || !services.GetRequiredService<DiaryStore>().Add(new DiaryEntry("", person.Id, now, DiaryKind.Phase, Phase: chosen, Diet: diet), now))
            {
                return NothingSaved;
            }

            if (chosen == DietPhase.Avoidance && diet == EliminationDiet.LowFodmap)
            {
                _ = services.GetRequiredService<ProfileStore>().Save(person.Id, person.Name, FodmapPhases.AvoidAll(person.Settings), person.Dislikes);
            }

            return "phase";
        });

        // Low FODMAP reintroduction: the result of one group goes into the person's settings
        // (tolerated: no longer avoided; otherwise it stays avoided).
        MapPost(app, "/diary/fodmap-result", (ctx, form, person, _) =>
        {
            if (!Enum.TryParse<FodmapGroup>(form["group"].ToString(), out var group) || !FodmapPhases.Groups.Contains(group))
            {
                return NothingSaved;
            }

            var settings = FodmapPhases.WithResult(person.Settings, group, form["tolerated"] == "true");
            var saved = ctx.RequestServices.GetRequiredService<ProfileStore>().Save(person.Id, person.Name, settings, person.Dislikes);
            return saved.Id == person.Id ? "ergebnis" : NothingSaved;
        });

        // "Avoid any of these?": suspects from the hints go onto the person's "does not
        // tolerate" list (own experience, #70). Only names the collection or the diary knows.
        MapPost(app, "/diary/remember", (ctx, form, person, _) =>
        {
            var services = ctx.RequestServices;
            var recipes = Recipes(services);
            var known = recipes.IngredientNames()
                .Concat(services.GetRequiredService<DiaryStore>().For(person.Id).SelectMany(e => e.Foods ?? []).Select(f => f.Name))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var chosen = form["word"].Where(w => w is not null && known.Contains(w)).ToList();
            if (chosen.Count == 0)
            {
                // Without the recipe DB the names cannot be checked: an outage, not a missing choice.
                return recipes.Failed ? "rezepte-fehlen" : NothingSaved;
            }

            var saved = services.GetRequiredService<ProfileStore>().Save(person.Id, person.Name, ToleranceSuspects.Note(person.Settings, chosen), person.Dislikes);
            return saved.Id == person.Id ? "gemerkt" : NothingSaved;
        });

        // Threshold offers (docs/features/personal-thresholds.md): "Yes" sets the trait's "small amounts are fine", "Undo"
        // clears it again, "Not now" is remembered with the count at that time.
        MapPost(app, "/diary/threshold", (ctx, form, person, now) =>
        {
            if (!Enum.TryParse<FoodTraits>(form["trait"].ToString(), out var trait)
                || trait == FoodTraits.None
                || (trait & TraitDoseRule.Dosable) != trait
                || (person.Settings.EffectiveAvoid & trait) != trait)
            {
                return NothingSaved;
            }

            var services = ctx.RequestServices;
            var answer = form["answer"].ToString();
            if (answer == "spaeter")
            {
                var count = int.TryParse(form["count"].ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var c) ? Math.Min(c, 10_000) : 0;
                var dismissal = new DiaryEntry("", person.Id, now, DiaryKind.ThresholdDismissed, Title: trait.ToString(), Count: count);
                return services.GetRequiredService<DiaryStore>().Add(dismissal, now) ? "schwelle-spaeter" : NothingSaved;
            }

            var fine = answer switch
            {
                "ja" => person.Settings.SmallAmountsFine | trait,
                "zurueck" => person.Settings.SmallAmountsFine & ~trait,
                _ => (FoodTraits?)null,
            };
            if (fine is not { } small)
            {
                return NothingSaved;
            }

            var saved = services.GetRequiredService<ProfileStore>().Save(person.Id, person.Name, person.Settings with { SmallAmountsFine = small }, person.Dislikes);
            return (saved.Id == person.Id, answer) switch
            {
                (false, _) => NothingSaved,
                (true, "ja") => $"schwelle-{trait}",
                _ => "schwelle-zurueck",
            };
        });

        // Ingredient offers (docs/features/personal-thresholds.md): "Yes" puts the word on "tolerates" with the
        // offered amount, "Undo" takes it off again, "Not now" is remembered like a trait offer.
        MapPost(app, "/diary/threshold-ingredient", (ctx, form, person, now) =>
        {
            var services = ctx.RequestServices;
            var food = form["food"].ToString().Trim();
            var known = Recipes(services).IngredientNames()
                .Concat(services.GetRequiredService<DiaryStore>().For(person.Id).SelectMany(e => e.Foods ?? []).Select(f => f.Name))
                .FirstOrDefault(n => string.Equals(n, food, StringComparison.OrdinalIgnoreCase));
            if (known is null)
            {
                return NothingSaved;
            }

            var answer = form["answer"].ToString();
            if (answer == "spaeter")
            {
                var count = int.TryParse(form["count"].ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var c) ? Math.Min(c, 10_000) : 0;
                var key = new ThresholdOffer(FoodTraits.None, count, known).Key;
                var dismissal = new DiaryEntry("", person.Id, now, DiaryKind.ThresholdDismissed, Title: key, Count: count);
                return services.GetRequiredService<DiaryStore>().Add(dismissal, now) ? "schwelle-spaeter" : NothingSaved;
            }

            var settings = answer switch
            {
                "ja" when int.TryParse(form["grams"].ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var grams)
                    && grams is >= 1 and <= ToleratedAmounts.MaxGrams => ToleratedAmounts.Add(person.Settings, known, grams),
                "zurueck" => ToleratedAmounts.Remove(person.Settings, known),
                _ => null,
            };
            if (settings is null || settings == person.Settings)
            {
                return NothingSaved;
            }

            var saved = services.GetRequiredService<ProfileStore>().Save(person.Id, person.Name, settings, person.Dislikes);
            return (saved.Id == person.Id, answer) switch
            {
                (false, _) => NothingSaved,
                (true, "ja") => SavedFood + Uri.EscapeDataString(known),
                _ => "schwelle-zurueck",
            };
        });

        DiarySentenceEndpoints.Map(app);
        _ = app.MapDiaryTestEndpoints();
        return app.MapDiaryExportEndpoints();
    }

    /// <summary>The complaint of a form (<c>complaint</c>, <c>strength</c>, <c>note</c>); without a kind it is not valid and is not stored.</summary>
    internal static DiaryEntry ComplaintFrom(IFormCollection form, string personId, DateTimeOffset at)
    {
        var kinds = Complaints.None;
        foreach (var value in form["complaint"])
        {
            if (Enum.TryParse<Complaints>(value, out var kind) && DiaryEntry.ComplaintKinds.Contains(kind))
            {
                kinds |= kind;
            }
        }

        var strength = int.TryParse(form["strength"].ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var s) ? s : 0;
        return new DiaryEntry("", personId, at, DiaryKind.Complaint, Complaints: kinds, Strength: strength, Note: form["note"].ToString());
    }

    /// <summary>Logs a recipe of the collection with its foods and values, or a typed text; returns the confirmation.</summary>
    internal static string LogMeal(
        IServiceProvider services, PersonProfile person, string? recipeId, string? what, DateTimeOffset at, DateTimeOffset now, Func<DiaryEntry, DiaryEntry>? with = null)
    {
        var language = services.GetRequiredService<Localization.Texts>().Language.Content;
        var recipes = Recipes(services);
        var meal = MealFrom(recipeId, what, recipes, language)
            ?? (recipes.Failed ? PlannedFallback(recipeId, services.GetRequiredService<MealPlanStore>()) : null);
        if (meal is null)
        {
            return NothingSaved;
        }

        var entry = (with?.Invoke(meal) ?? meal) with
        {
            PersonId = person.Id,
            At = at,
            Nutrition = NutritionOf(meal.RecipeId, person.Settings, recipes, services.GetRequiredService<RecipeExtrasStore>()),
        };
        // Logged, but without the recipe's foods: say so instead of the plain confirmation.
        var saved = recipes.Failed && meal.RecipeId is null ? "mahlzeit-text" : "mahlzeit";
        return services.GetRequiredService<DiaryStore>().Add(entry, now) ? saved : NothingSaved;
    }

    /// <summary>
    /// The test marker of a meal: the switch, or a FODMAP group chosen in the low FODMAP test
    /// phase (a chosen group marks the meal as a test by itself).
    /// </summary>
    internal static DiaryEntry TestMarked(DiaryEntry meal, IFormCollection form)
    {
        var group = Enum.TryParse<FodmapGroup>(form["testGroup"].ToString(), out var g) && FodmapPhases.Groups.Contains(g) ? g : FodmapGroup.None;
        return meal with { IsTest = form["test"] == "true" || group != FodmapGroup.None, TestGroup = group };
    }

    /// <summary>Confirmation prefix after "Yes" to an ingredient offer; the food follows, escaped.</summary>
    public const string SavedFood = "schwelle-zutat-";

    /// <summary>The recipes for a diary post: an unreadable recipe DB never loses the entry (a meal stays free text).</summary>
    internal static FailSafeRecipeQuery Recipes(IServiceProvider services) => new(
        services.GetRequiredService<IRecipeQuery>(),
        services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DiaryEndpoints)));

    /// <summary>
    /// A planned-meal chip tapped while the recipe DB fails: the chip posts only the recipe id,
    /// so the title comes from the week plan and the meal is stored as free text.
    /// </summary>
    private static DiaryEntry? PlannedFallback(string? recipeId, MealPlanStore plan)
    {
        var title = string.IsNullOrWhiteSpace(recipeId)
            ? null
            : DiaryEntry.Clean(plan.GetAll().LastOrDefault(m => m.RecipeId == recipeId)?.RecipeTitle);
        return title is null ? null : new DiaryEntry("", "", default, DiaryKind.Meal, Title: title);
    }

    /// <summary>Query parameter with the confirmation, on the diary and on the start page.</summary>
    internal const string SavedParam = "added";

    /// <summary>Form field naming the page a post came from; left out on the diary itself.</summary>
    internal const string FromField = "from";

    /// <summary>Value of <see cref="FromField"/> on the start page.</summary>
    internal const string FromStart = "today";

    /// <summary>The confirmation of a post that stored nothing.</summary>
    internal const string NothingSaved = "fehlt";

    /// <summary>
    /// Every diary post: the person must be visible to the request (ADR 0025); the handler returns the confirmation
    /// for the page, which an instant post (ADR 0089) does not need.
    /// </summary>
    internal static void MapPost(IEndpointRouteBuilder app, string path, Func<HttpContext, IFormCollection, PersonProfile, DateTimeOffset, string> handle) =>
        _ = app.MapPost(path, (HttpContext ctx, IFormCollection form, AudienceResolver audiences, TimeProvider time) =>
            DiaryAccess.Find(ctx, audiences.People, form["personId"].ToString()) is { } person
                ? Answer(ctx.Request, form, person.Id, handle(ctx, form, person, time.GetUtcNow()))
                : InstantResults.Done(ctx.Request, stored: false, Results.LocalRedirect(PagePath)));

    private static IResult Answer(HttpRequest request, IFormCollection form, string personId, string saved) =>
        InstantResults.Done(request, saved != NothingSaved, Results.LocalRedirect(
            form[FromField] == FromStart ? $"/?{SavedParam}={Uri.EscapeDataString(saved)}" : PageHref(personId, saved)));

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

    /// <summary>
    /// The values of one serving of the recipe for this person, as the recipe page shows them
    /// for the person alone (their substitutes, the household's servings correction first);
    /// null for free text or when the recipe has no values to show (ADR 0031, point 8).
    /// </summary>
    public static MealNutrition? NutritionOf(string? recipeId, IntoleranceSettings settings, IRecipeQuery recipes, RecipeExtrasStore extras)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(extras);
        if (string.IsNullOrWhiteSpace(recipeId) || recipes.GetById(recipeId) is not { } recipe)
        {
            return null;
        }

        var servings = extras.Get(recipe.Id).Servings ?? recipe.Servings;
        return DiaryNutrition.Snapshot(recipe.EvaluatedFor([settings]).NutritionPerServing(servings));
    }

    internal static bool HasComplaints(DiaryStore diary, string personId, DateOnly day, AudienceResolver audiences) =>
        diary.For(personId).Any(e => e.Kind == DiaryKind.Complaint && audiences.LocalDate(e.At) == day);

    /// <summary>Stores the day mark "without complaints" at a moment, once per person and day (the timeline's day row and the test's day check).</summary>
    internal static bool MarkNoComplaints(DiaryStore diary, string personId, DateTimeOffset at, AudienceResolver audiences, DateTimeOffset now)
    {
        var day = audiences.LocalDate(at);
        var done = diary.For(personId).Any(e => e.Kind == DiaryKind.NoComplaints && audiences.LocalDate(e.At) == day);
        return done || diary.Add(new DiaryEntry("", personId, at, DiaryKind.NoComplaints), now);
    }

    /// <summary>Format of the day field of "without complaints".</summary>
    public const string DayFormat = "yyyy-MM-dd";

    /// <summary>
    /// The moment a "without complaints" for a day is stored at: now for today, the evening of an
    /// earlier day; null for a broken day, a future day or one older than the diary keeps.
    /// </summary>
    public static DateTimeOffset? NoComplaintsAt(string? day, AudienceResolver audiences, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(audiences);
        if (!DateOnly.TryParseExact(day, DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return null;
        }

        var today = audiences.LocalDate(now);
        return date switch
        {
            _ when date > today || date < today.AddDays(-DiaryEntry.KeepDays + 1) => null,
            _ when date == today => now,
            _ => audiences.FromLocal(date.ToDateTime(new TimeOnly(21, 0))),
        };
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
        return at > now || at < now.AddDays(-DiaryEntry.KeepDays) ? now : at;
    }
}
