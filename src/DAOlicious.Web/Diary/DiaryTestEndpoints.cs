using System.Globalization;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Diary;

/// <summary>
/// Form posts of a guided test in the low FODMAP test phase (docs/plans/reintroduction.md,
/// stages 1 and 2): start a test, log today's test amount, answer the day check without complaints,
/// end the test early, choose the result in the pause or take it back. Complaints go through the diary's complaint sheet as always. Every post
/// checks the person's diary access like the other diary posts.
/// </summary>
public static class DiaryTestEndpoints
{
    /// <summary>Start value for a test that begins tomorrow.</summary>
    public const string Tomorrow = "morgen";

    /// <summary>Maps the test endpoints.</summary>
    public static IEndpointRouteBuilder MapDiaryTestEndpoints(this IEndpointRouteBuilder app)
    {
        DiaryEndpoints.MapPost(app, "/tagebuch/test/start", (ctx, form, person, now) =>
        {
            var services = ctx.RequestServices;
            var diary = services.GetRequiredService<DiaryStore>();
            var audiences = services.GetRequiredService<AudienceResolver>();
            var entries = diary.For(person.Id);
            if (DiaryPhases.Current(entries) is not { Phase: DietPhase.Testing, Diet: EliminationDiet.LowFodmap }
                || Running(diary, person.Id, audiences) is not null
                || Pick(person.Settings, form["pick"].ToString()) is not { } food
                || Amounts(form, food) is not { } grams)
            {
                return "fehlt";
            }

            var at = form["start"] == Tomorrow ? audiences.FromLocal(audiences.LocalDate(now).AddDays(1).ToDateTime(new TimeOnly(6, 0))) : now;
            var test = new DiaryEntry("", person.Id, at, DiaryKind.Test, Title: food.Name, TestGroup: food.Group, DayGrams: grams);
            return diary.Add(test, now) ? "phase" : "fehlt";
        });

        // "Gegessen": today's amount as a test meal of the running test, now.
        DiaryEndpoints.MapPost(app, "/tagebuch/test/gegessen", (ctx, form, person, now) =>
        {
            var services = ctx.RequestServices;
            var diary = services.GetRequiredService<DiaryStore>();
            if (RunningStep(diary, person.Id, services, form, TestStep.Eat) is not { } test)
            {
                return "fehlt";
            }

            // The title in the UI language for the timeline; the food keeps its canonical name for the counting.
            var title = DiaryText.TestFood(test.Test.Title ?? "", services.GetRequiredService<Localization.Texts>());
            var meal = new DiaryEntry(
                "", person.Id, now, DiaryKind.Meal, Title: title, Foods: [new DiaryFood(test.Test.Title!, Grams: test.Grams)],
                IsTest: true, TestGroup: test.Test.TestGroup, TestId: test.Test.Id);
            return diary.Add(meal, now) ? "mahlzeit" : "fehlt";
        });

        // "Ohne Beschwerden" in the day check: the same day mark as in the timeline, on the day of the test meal.
        DiaryEndpoints.MapPost(app, "/tagebuch/test/ohne-beschwerden", (ctx, form, person, now) =>
        {
            var services = ctx.RequestServices;
            var diary = services.GetRequiredService<DiaryStore>();
            var audiences = services.GetRequiredService<AudienceResolver>();
            if (RunningStep(diary, person.Id, services, form, TestStep.Check) is not { EatenAt: { } eaten })
            {
                return "fehlt";
            }

            var day = audiences.LocalDate(eaten);
            var at = day == audiences.LocalDate(now) ? now : audiences.FromLocal(day.ToDateTime(new TimeOnly(21, 0)));
            return DiaryEndpoints.MarkNoComplaints(diary, person.Id, at, audiences, now) ? "ohne-beschwerden" : "fehlt";
        });

        DiaryEndpoints.MapPost(app, "/tagebuch/test/beenden", (ctx, form, person, now) =>
            ctx.RequestServices.GetRequiredService<DiaryStore>().EndTest(form["testId"].ToString(), person.Id, now) ? "phase" : "fehlt");

        // The result at the end of a test (stage 2): only a choice that fits what happened,
        // written into the person's settings and kept on the test entry for the list of finished tests.
        DiaryEndpoints.MapPost(app, "/tagebuch/test/ergebnis", (ctx, form, person, now) =>
        {
            var services = ctx.RequestServices;
            var diary = services.GetRequiredService<DiaryStore>();
            if (RunningStep(diary, person.Id, services, form, TestStep.Pause) is not { Test.Outcome: TestOutcome.None } test
                || Choice(form) is not { } choice
                || !ReintroductionResult.Fits(test, person.Settings, choice)
                || diary.SetTestResult(test.Test.Id, person.Id, choice, ReintroductionResult.Prior(person.Settings, test.Test), now) is null)
            {
                return "fehlt";
            }

            // The diary entry is the "only once" gate; when the settings cannot be saved, take it back
            // so the diary never keeps a result the settings did not get.
            return SaveOrRollBack(services, person, ReintroductionResult.Apply(person.Settings, test.Test, choice), () => diary.ClearTestResult(test.Test.Id, person.Id, now, choice.Outcome))
                ? "test-ergebnis"
                : "fehlt";
        });

        // "Rückgängig": while the pause runs, the result can be taken back; the settings return to what the result replaced.
        DiaryEndpoints.MapPost(app, "/tagebuch/test/rueckgaengig", (ctx, form, person, now) =>
        {
            var services = ctx.RequestServices;
            var diary = services.GetRequiredService<DiaryStore>();
            return RunningStep(diary, person.Id, services, form, TestStep.Pause) is { Test.Outcome: not TestOutcome.None } test
                && diary.ClearTestResult(test.Test.Id, person.Id, now) is { } before
                && SaveOrRollBack(services, person, ReintroductionResult.Undo(person.Settings, before), () => diary.PutBackTestResult(before, now))
                ? "phase"
                : "fehlt";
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
