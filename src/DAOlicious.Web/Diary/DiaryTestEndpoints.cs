using System.Globalization;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Diary;

/// <summary>
/// Form posts of a guided test in the test phase (docs/features/reintroduction.md, stages 1 to 3;
/// a FODMAP group in low FODMAP, a typed food in the histamine diet): start a test, log today's test amount, answer the day check without complaints,
/// end the test early, choose the result in the pause or take it back. Complaints go through the diary's complaint sheet as always. Every post
/// checks the person's diary access like the other diary posts.
/// </summary>
public static class DiaryTestEndpoints
{
    /// <summary>Start value for a test that begins tomorrow.</summary>
    public const string Tomorrow = "morgen";

    /// <summary>Status of a typed food the recipes do not know (or know only from older flags without traits).</summary>
    public const string UnknownFood = "test-unbekannt";

    /// <summary>Status of a typed food with an allergen or diet trait the person avoids.</summary>
    public const string AvoidedFood = "test-meiden";

    /// <summary>Status of a typed food nobody checked for the allergens or diet the person avoids.</summary>
    public const string UncheckedFood = "test-ungeprueft";

    /// <summary>Maps the test endpoints.</summary>
    public static IEndpointRouteBuilder MapDiaryTestEndpoints(this IEndpointRouteBuilder app)
    {
        DiaryEndpoints.MapPost(app, "/diary/test/start", (ctx, form, person, now) =>
        {
            var services = ctx.RequestServices;
            var diary = services.GetRequiredService<DiaryStore>();
            var audiences = services.GetRequiredService<AudienceResolver>();
            var entries = diary.For(person.Id);
            if (DiaryPhases.Current(entries) is not { Phase: DietPhase.Testing } phase || Running(diary, person.Id, audiences) is not null)
            {
                return DiaryEndpoints.NothingSaved;
            }

            var (food, status) = phase.Diet == EliminationDiet.LowFodmap
                ? (Pick(person.Settings, form["pick"].ToString()), DiaryEndpoints.NothingSaved)
                : Typed(services.GetRequiredService<IIngredientCatalog>(), person.Settings, form["food"].ToString(), services.GetRequiredService<RecipeExtrasStore>().DeletedIds());
            if (food is null || Amounts(form, food) is not { } grams)
            {
                return food is null ? status : DiaryEndpoints.NothingSaved;
            }

            var at = form["start"] == Tomorrow ? audiences.FromLocal(audiences.LocalDate(now).AddDays(1).ToDateTime(new TimeOnly(6, 0))) : now;
            var test = new DiaryEntry("", person.Id, at, DiaryKind.Test, Title: food.Name, TestGroup: food.Group, DayGrams: grams);
            return diary.Add(test, now) ? "phase" : DiaryEndpoints.NothingSaved;
        });

        // "Gegessen": today's amount as a test meal of the running test, now.
        DiaryEndpoints.MapPost(app, "/diary/test/eaten", (ctx, form, person, now) =>
        {
            var services = ctx.RequestServices;
            var diary = services.GetRequiredService<DiaryStore>();
            if (RunningStep(diary, person.Id, services, form, TestStep.Eat) is not { } test)
            {
                return DiaryEndpoints.NothingSaved;
            }

            // The title in the UI language for the timeline; the food keeps its canonical name for the counting.
            var title = DiaryText.TestFood(test.Test.Title ?? "", services.GetRequiredService<Localization.Texts>());
            var meal = new DiaryEntry(
                "", person.Id, now, DiaryKind.Meal, Title: title, Foods: [new DiaryFood(test.Test.Title!, Grams: test.Grams)],
                IsTest: true, TestGroup: test.Test.TestGroup, TestId: test.Test.Id);
            return diary.Add(meal, now) ? "mahlzeit" : DiaryEndpoints.NothingSaved;
        });

        // "Ohne Beschwerden" in the day check: the same day mark as in the timeline, on the day of the test meal,
        // with what else played a part that day (stage 4), so the result can say the day tells less.
        DiaryEndpoints.MapPost(app, "/diary/test/no-symptoms", (ctx, form, person, now) =>
        {
            var services = ctx.RequestServices;
            var diary = services.GetRequiredService<DiaryStore>();
            var audiences = services.GetRequiredService<AudienceResolver>();
            if (RunningStep(diary, person.Id, services, form, TestStep.Check) is not { EatenAt: { } eaten })
            {
                return DiaryEndpoints.NothingSaved;
            }

            var day = audiences.LocalDate(eaten);
            var at = day == audiences.LocalDate(now) ? now : audiences.FromLocal(day.ToDateTime(new TimeOnly(21, 0)));
            if (!DiaryEndpoints.MarkNoComplaints(diary, person.Id, at, audiences, now))
            {
                return DiaryEndpoints.NothingSaved;
            }

            DiaryDayEndpoints.FromForm(ctx, form, person, eaten, now);
            return "ohne-beschwerden";
        });

        DiaryEndpoints.MapPost(app, "/diary/test/end", (ctx, form, person, now) =>
            ctx.RequestServices.GetRequiredService<DiaryStore>().EndTest(form["testId"].ToString(), person.Id, now) ? "phase" : DiaryEndpoints.NothingSaved);

        // The result at the end of a test (stage 2): only a choice that fits what happened,
        // written into the person's settings and kept on the test entry for the list of finished tests.
        DiaryEndpoints.MapPost(app, "/diary/test/result", (ctx, form, person, now) =>
        {
            var services = ctx.RequestServices;
            var diary = services.GetRequiredService<DiaryStore>();
            if (RunningStep(diary, person.Id, services, form, TestStep.Pause) is not { Test.Outcome: TestOutcome.None } test
                || Choice(form) is not { } choice
                || !ReintroductionResult.Fits(test, person.Settings, choice)
                || diary.SetTestResult(test.Test.Id, person.Id, choice, ReintroductionResult.Prior(person.Settings, test.Test), now) is null)
            {
                return DiaryEndpoints.NothingSaved;
            }

            // The diary entry is the "only once" gate; when the settings cannot be saved, take it back
            // so the diary never keeps a result the settings did not get.
            return SaveOrRollBack(services, person, ReintroductionResult.Apply(person.Settings, test.Test, choice), () => diary.ClearTestResult(test.Test.Id, person.Id, now, choice.Outcome))
                ? "test-ergebnis"
                : DiaryEndpoints.NothingSaved;
        });

        // "Rückgängig": while the pause runs, the result can be taken back; the settings return to what the result replaced.
        DiaryEndpoints.MapPost(app, "/diary/test/undo", (ctx, form, person, now) =>
        {
            var services = ctx.RequestServices;
            var diary = services.GetRequiredService<DiaryStore>();
            return RunningStep(diary, person.Id, services, form, TestStep.Pause) is { Test.Outcome: not TestOutcome.None } test
                && diary.ClearTestResult(test.Test.Id, person.Id, now) is { } before
                && SaveOrRollBack(services, person, ReintroductionResult.Undo(person.Settings, before), () => diary.PutBackTestResult(before, now))
                ? "phase"
                : DiaryEndpoints.NothingSaved;
        });

        return app;
    }

    /// <summary>The form value of a suggested food: group and name.</summary>
    public static string PickValue(ReintroductionFood food)
    {
        ArgumentNullException.ThrowIfNull(food);
        return $"{food.Group}:{food.Name}";
    }

    /// <summary>The offered food a form value names, or null.</summary>
    public static ReintroductionFood? Pick(IntoleranceSettings settings, string? value) =>
        value?.Split(':', 2) is [var group, var name] && Enum.TryParse<FodmapGroup>(group, out var g) ? Reintroduction.Find(settings, g, name) : null;

    /// <summary>
    /// The typed food of a histamine test (stage 3), looked up in what ingest stored for the recipes
    /// (no knowledge-base lookup at runtime): its canonical name, no suggested amount. Null with a
    /// status when the recipes do not know it, know it only from older flags that may lack traits,
    /// or it carries an allergen or diet trait the person avoids or was never checked for it. Recipes in the trash do not count
    /// (<paramref name="deleted"/>, ADR 0013).
    /// </summary>
    public static (ReintroductionFood? Food, string Status) Typed(IIngredientCatalog catalog, IntoleranceSettings settings, string? text, IReadOnlySet<string>? deleted = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(settings);
        return catalog.FindIngredient(text, excludeIds: deleted) switch
        {
            null or { LegacyOnly: true } => (null, UnknownFood),
            var info when Testable(info, settings) => (new ReintroductionFood(FodmapGroup.None, info.CanonicalName, 0), ""),
            var info when Reintroduction.Testable(settings, Known(info).Traits) => (null, UncheckedFood),
            _ => (null, AvoidedFood),
        };
    }

    /// <summary>
    /// Whether the start form takes this ingredient as a histamine test: known from current flags,
    /// without an allergen or diet trait the person avoids, and checked for it.
    /// </summary>
    public static bool Testable(IngredientInfo info, IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(info);
        ArgumentNullException.ThrowIfNull(settings);
        var (traits, gap) = Known(info);
        return !info.LegacyOnly && Reintroduction.Testable(settings, traits, gap);
    }

    /// <summary>What any line of the food carries: a trait only one recipe names counts too.</summary>
    private static (FoodTraits Traits, KnowledgeGap Gap) Known(IngredientInfo info)
    {
        List<FlaggedIngredient> flags = [.. IngredientCatalog.FlagsOf(info).Select(RecipeEvaluation.ToDomain)];
        return (flags.Aggregate(FoodTraits.None, (all, f) => all | f.Contains | f.MayContain), KnowledgeGapRule.Combine(flags.Select(f => f.Gap)));
    }

    /// <summary>The person's running test (pure rule over the stored entries).</summary>
    public static RunningTest? Running(DiaryStore diary, string personId, AudienceResolver audiences)
    {
        ArgumentNullException.ThrowIfNull(diary);
        ArgumentNullException.ThrowIfNull(audiences);
        return Reintroduction.Current(diary.For(personId).Concat(diary.Tests(personId)), audiences.Today(), audiences.LocalDate);
    }

    /// <summary>
    /// The three amounts of the start form: typed values, an empty first day takes the food's
    /// suggestion, an empty later day twice or three times the first. Null when one is out of range.
    /// </summary>
    public static IReadOnlyList<int>? Amounts(IFormCollection form, ReintroductionFood food)
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(food);
        int? first = null;
        var grams = new List<int>();
        for (var day = 1; day <= Reintroduction.TestDays; day++)
        {
            var text = form[$"grams{day}"].ToString().Trim();
            int? typed = int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var g) ? g : null;
            if (typed is null && text.Length > 0)
            {
                return null;
            }

            first ??= typed ?? food.FirstDayGrams;
            grams.Add(typed ?? (first.Value * day));
        }

        return Reintroduction.ValidAmounts(grams) ? grams : null;
    }

    /// <summary>The result a form names: an outcome and, for "up to", its grams.</summary>
    public static TestChoice? Choice(IFormCollection form)
    {
        ArgumentNullException.ThrowIfNull(form);
        if (!Enum.TryParse<TestOutcome>(form["outcome"].ToString(), out var outcome) || outcome == TestOutcome.None || !Enum.IsDefined(outcome))
        {
            return null;
        }

        var grams = int.TryParse(form["grams"].ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var g) ? g : (int?)null;
        return (outcome, grams) switch
        {
            (TestOutcome.UpTo, null) => null,
            (TestOutcome.UpTo, _) => new TestChoice(outcome, grams),
            _ => new TestChoice(outcome),
        };
    }

    private static bool SaveOrRollBack(IServiceProvider services, PersonProfile person, IntoleranceSettings settings, Action rollBack)
    {
        var saved = false;
        try
        {
            saved = settings == person.Settings || services.GetRequiredService<ProfileStore>().Save(person.Id, person.Name, settings, person.Dislikes).Id == person.Id;
        }
        finally
        {
            if (!saved)
            {
                rollBack();
            }
        }

        return saved;
    }

    private static RunningTest? RunningStep(DiaryStore diary, string personId, IServiceProvider services, IFormCollection form, TestStep step) =>
        Running(diary, personId, services.GetRequiredService<AudienceResolver>()) is { } test && test.Step == step && test.Test.Id == form["testId"].ToString()
            ? test
            : null;
}
