using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Import;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Mvc;

namespace DAOlicious.Web.Profiles.Words;

/// <summary>
/// A person described in own words or by a photo of their allergy pass (docs/features/person-in-own-words.md):
/// the words are read on this server, a photo by the ingest; the review page shows every setting as a
/// proposal and only its form saves the ones that stayed switched on.
/// </summary>
public static class PersonWordsEndpoints
{
    /// <summary>Route of the first form; the review page is below it.</summary>
    public const string Path = "/profile/words";

    /// <summary>Longest description.</summary>
    public const int MaxChars = 1000;

    /// <summary>Longest text that is kept to be shortened; a longer one was pasted by mistake.</summary>
    private const int MaxKeptChars = 20 * MaxChars;

    /// <summary>Query parameter and form field with the folder of a text that was refused, so it can be shortened.</summary>
    public const string RefusedParam = "refused";

    /// <summary>Query parameter with the reading job's id.</summary>
    public const string JobParam = "job";

    /// <summary>Query parameter with a problem code.</summary>
    public const string ProblemParam = "words";

    /// <summary>Form field naming the button.</summary>
    public const string StepField = "step";

    /// <summary>Value of <see cref="StepField"/> that sends the open words to the ingest.</summary>
    public const string ReadStep = "read";

    /// <summary>Value of <see cref="StepField"/> that only keeps what was changed.</summary>
    public const string KeepStep = "keep";

    /// <summary>Form field of a switch; the value is the setting (<see cref="PersonChoice"/>).</summary>
    public const string PickField = "pick";

    /// <summary>Form field with every setting the page showed.</summary>
    public const string ShownField = "shown";

    /// <summary>Form field with every setting the page proposed switched on, whatever the switch says now.</summary>
    public const string ProposedField = "proposed";

    /// <summary>Problem code on the person page: something was not understood and has to be set by hand.</summary>
    public const string OpenProblem = "open";

    /// <summary>The review page.</summary>
    public static string PageHref(string id, Guid? job = null, string? problem = null) =>
        $"{Path}/{id}" + (job, problem) switch
        {
            ({ } j, _) => $"?{JobParam}={j}",
            (_, { } p) => $"?{ProblemParam}={p}",
            _ => "",
        };

    /// <summary>The proposals for a description as it stands; plain lookups in stored words.</summary>
    internal static PersonReading Read(string id, PersonWords words, DraftStore drafts, Texts texts, IRecipeQuery recipes) =>
        PersonReview.Of(new PersonReader(texts, recipes.IngredientNames()), words.Text, drafts.PersonAnswerOf(id));

    /// <summary>Maps the two forms.</summary>
    public static IEndpointRouteBuilder MapPersonWordsEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(Path, async (IFormCollection form, ProfileStore people, DraftReading reading, DraftStore drafts,
            IImportJobScheduler jobs, Texts texts, IRecipeQuery recipes, CancellationToken ct) =>
        {
            var person = people.Find(form["id"].ToString());
            var today = ProfileEndpoints.IsChecked(form, Components.Pages.PersonSettings.TodayKey);
            var back = ProfileEndpoints.SafeReturnUrl(form["returnUrl"].ToString());
            // A form sends two characters for a line break, the field counts one.
            var text = form["text"].ToString().ReplaceLineEndings("\n").Trim();
            if (form[RefusedParam].ToString() is { Length: > 0 } refused && drafts.PersonOf(refused) is not null)
            {
                drafts.Delete(refused);
            }

            var files = reading.Enabled ? form.Files.Where(f => f.Length > 0).ToList() : [];
            var problem = Problem(files, text);
            if (problem is not null && text.Length is 0 or > MaxChars)
            {
                var start = new PersonWords(person?.Id, null, text, today, back);
                var kept = text.Length is > 0 and <= MaxKeptChars ? await drafts.CreatePersonAsync(start, [], ct).ConfigureAwait(false) : null;
                return Results.LocalRedirect(StartHref(start, problem, kept));
            }

            // What was typed is not lost over a photo that cannot be read.
            files = problem is null ? files : [];

            var words = new PersonWords(person?.Id, person?.Name, text, today, back);
            words = words with { Name = person?.Name ?? new PersonReader(texts, recipes.IngredientNames()).Statements(text).Select(s => s.Name).FirstOrDefault(n => n is not null) };
            var uploads = files.ConvertAll(f => new DraftFile(f.FileName, f.ContentType, f.OpenReadStream()));
            try
            {
                var id = await drafts.CreatePersonAsync(words, uploads, ct).ConfigureAwait(false);
                if (files.Count == 0)
                {
                    return Results.LocalRedirect(PageHref(id, problem: problem));
                }

                if (!drafts.RequestPersonRead(id, [], Choices(texts)))
                {
                    // The photo is not kept for later: nobody said it may wait here.
                    drafts.DeleteInputs(id);
                    return Results.LocalRedirect(PageHref(id, problem: "limit"));
                }

                return Results.LocalRedirect(PageHref(id, jobs.EnqueueReadPerson(id).Id));
            }
            finally
            {
                foreach (var upload in uploads)
                {
                    await upload.Content.DisposeAsync().ConfigureAwait(false);
                }
            }
        }).WithMetadata(new RequestSizeLimitAttribute((DraftEndpoints.MaxFiles * DraftEndpoints.MaxFileBytes) + (1024 * 1024)));

        _ = app.MapPost(Path + "/{id}", (string id, HttpContext ctx, IFormCollection form, ProfileStore people, GroupStore groups,
            AudienceResolver audiences, Household.HouseholdFolder household, DraftReading reading, DraftStore drafts,
            IImportJobScheduler jobs, Texts texts, IRecipeQuery recipes) =>
        {
            if (drafts.PersonOf(id) is not { } words)
            {
                return Results.LocalRedirect(PageHref(DraftStore.IsValidId(id) ? id : "gone"));
            }

            var chosen = form[PickField].OfType<string>().Where(PersonChoice.IsKnown).Distinct(StringComparer.Ordinal).ToList();
            var proposed = form[ProposedField].OfType<string>().ToHashSet(StringComparer.Ordinal);
            words = words with
            {
                Name = form["name"].ToString().Trim(),
                // Only what the person changed: a switch nobody touched follows the next reading.
                Picks = form[ShownField].OfType<string>().Distinct(StringComparer.Ordinal)
                    .Where(k => chosen.Contains(k) != proposed.Contains(k)).ToDictionary(k => k, chosen.Contains, StringComparer.Ordinal),
            };
            drafts.WritePerson(id, words);
            var found = Read(id, words, drafts, texts, recipes);
            if (form[StepField] == KeepStep)
            {
                return Results.LocalRedirect(PageHref(id));
            }

            if (form[StepField] == ReadStep)
            {
                var unread = PersonReview.Unread(new PersonReader(texts, recipes.IngredientNames()), words.Text, drafts.PersonAnswerOf(id));
                return Results.LocalRedirect((reading.Enabled, unread.Count > 0) switch
                {
                    (true, true) when drafts.RequestPersonRead(id, unread, Choices(texts)) => PageHref(id, jobs.EnqueueReadPerson(id).Id),
                    (true, true) => PageHref(id, problem: "limit"),
                    _ => PageHref(id),
                });
            }

            if (chosen.Count == 0)
            {
                return Results.LocalRedirect(PageHref(id, problem: "none"));
            }

            if (Save(words, chosen, people, groups, household) is not { } saved)
            {
                return Results.LocalRedirect(PageHref(id, problem: "many"));
            }

            drafts.Delete(id);
            if (words.ForToday)
            {
                ProfileEndpoints.JoinToday(ctx, audiences, saved.Id);
            }

            return Results.LocalRedirect((found.Open.Count > 0, words.ForToday) switch
            {
                (true, _) => $"{RecipeEndpoints.PersonPath(saved.Id)}?{ProblemParam}={OpenProblem}",
                (_, true) => ProfileEndpoints.SafeReturnUrl(words.ReturnUrl),
                _ => "/profile?saved=1",
            });
        });

        return app;
    }

    /// <summary>Stores the person with the confirmed settings on top of theirs; null when a list of foods would outgrow its limit.</summary>
    private static PersonProfile? Save(
        PersonWords words, IReadOnlyList<string> chosen, ProfileStore people, GroupStore groups, Household.HouseholdFolder household)
    {
        // One step under the household's gate, like the person page (ADR 0027).
        lock (household.Gate)
        {
            var stored = people.Find(words.PersonId);
            if (PersonChoice.Apply(stored?.Settings ?? IntoleranceSettings.Unrestricted, stored?.Dislikes, chosen) is not var (settings, dislikes))
            {
                return null;
            }

            var saved = people.Save(stored?.Id, words.Name ?? "", settings, dislikes);
            if (stored is null)
            {
                // Someone added for today is mostly a visitor and must not count on later days by accident.
                ProfileEndpoints.SetInHousehold(people, groups, saved.Id, member: !words.ForToday, isNew: true);
            }

            return saved;
        }
    }

    private static IReadOnlyList<PersonWordsChoice> Choices(Texts texts) =>
        [.. PersonChoice.Fixed.Select(key => new PersonWordsChoice(key, PersonChoice.Name(texts, key) ?? key))];

    private static string? Problem(List<IFormFile> files, string text) => true switch
    {
        _ when files.Count == 0 && text.Length == 0 => "empty",
        _ when text.Length > MaxChars => "long",
        _ when files.Count > DraftEndpoints.MaxFiles || files.Exists(f => f.Length > DraftEndpoints.MaxFileBytes) => "large",
        _ when !files.TrueForAll(f => DraftStore.IsSupported(new DraftFile(f.FileName, f.ContentType, Stream.Null))) => "type",
        _ => null,
    };

    /// <summary>The form the words came from.</summary>
    internal static string StartHref(PersonWords? words, string? problem = null, string? refused = null)
    {
        string?[] query =
        [
            words?.PersonId is null ? null : $"{Components.Pages.PersonSettings.WelcomeKey}=1",
            words is { ForToday: true } ? $"{Components.Pages.PersonSettings.TodayKey}=1" : null,
            words is { ForToday: true, ReturnUrl: { } back } ? $"returnUrl={Uri.EscapeDataString(back)}" : null,
            problem is null ? null : $"{ProblemParam}={problem}",
            refused is null ? null : $"{RefusedParam}={refused}",
        ];
        var parts = query.OfType<string>().ToList();
        return RecipeEndpoints.PersonPath(words?.PersonId ?? "new") + (parts.Count == 0 ? "" : "?" + string.Join('&', parts));
    }
}
