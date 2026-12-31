using System.Globalization;
using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Pwa;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Recipes;

/// <summary>What the cooking mode's last screen still has to ask (docs/features/after-cooking.md).</summary>
/// <param name="People">Today's people who have not said how it was.</param>
/// <param name="Swaps">Substitutes nobody has judged in this recipe.</param>
/// <param name="TasteOpen">Those of them who have not given stars.</param>
/// <param name="ToleranceOpen">Those of them who have not said whether they tolerated it.</param>
/// <param name="Uses">Pantry rows the recipe used; empty when this cooking was finished already.</param>
/// <param name="Left">Portions cooked on top of what is eaten today; null = the screen does not ask what is left.</param>
public sealed record CookFinishView(
    IReadOnlyList<PersonProfile> People,
    IReadOnlyList<SubstituteWorkedRow> Swaps,
    IReadOnlyList<PersonProfile> TasteOpen,
    IReadOnlyList<PersonProfile> ToleranceOpen,
    IReadOnlyList<PantryUse> Uses,
    int? Left = null)
{
    /// <summary>Nothing to ask and nothing to take out.</summary>
    public static readonly CookFinishView None = new([], [], [], [], []);

    /// <summary>Whether "How was it?" is still open for somebody or something.</summary>
    public bool Asks => People.Count > 0 || Swaps.Count > 0;

    /// <summary>Rows of which the app cannot know what is left.</summary>
    public IReadOnlyList<PantryUse> Unclear => [.. Uses.Where(u => u.Unclear)];

    /// <summary>Whether finishing takes something out of the pantry.</summary>
    public bool TakesOut => Uses.Count > 0;

    /// <summary>Whether there is anything to send when the cooking ends.</summary>
    public bool HasForm => Asks || TakesOut || Left is not null;
}

/// <summary>
/// The end of cooking (docs/features/after-cooking.md): one post takes what was cooked out of the
/// pantry and stores "How was it?". It only fills what nobody has answered yet, so an earlier
/// "not tolerated" stays, and undoing it only has to remove what it stored.
/// </summary>
public static class CookFinish
{
    /// <summary>The form post of the last screen.</summary>
    public const string Path = "/recipes/cooked";

    /// <summary>Takes the post back.</summary>
    public const string UndoPath = "/recipes/cooked/undo";

    /// <summary>Query key on the recipe page: the cooking just finished.</summary>
    public const string Param = "cooked";

    /// <summary>Value of <c>answer</c>: everything was good.</summary>
    public const string Good = "good";

    /// <summary>Stars for "all good": "gladly again", one below the best, which nobody has given.</summary>
    public const int GoodStars = 4;

    /// <summary>Stars for "did not taste good": "rather not again", one above the worst.</summary>
    public const int NotLikedStars = 2;

    /// <summary>What the last screen shows for the recipe as cooked.</summary>
    public static CookFinishView View(IServiceProvider services, RecipeDetail recipe, ActiveAudience audience, RecipeExtras extras, ContentLanguage language, string? version)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(audience);
        ArgumentNullException.ThrowIfNull(extras);
        ArgumentNullException.ThrowIfNull(language);
        var household = services.CurrentHousehold();
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow();
        var dish = household.Cooked.Of(recipe.Id, now);
        var done = dish is not null;
        var tried = Answered(extras, now);
        var people = TriedOpen.For(tried, audience.People, extras.Ratings);
        return new CookFinishView(
            people,
            OpenSwaps(services, recipe.Id, audience, language, version),
            [.. people.Where(p => extras.Ratings?.Any(r => r.PersonId == p.Id) != true)],
            [.. people.Where(p => !tried.Any(t => t.PersonId == p.Id))],
            done || RecipeVersionText.Load(services.GetRequiredService<IRecipeQuery>(), recipe.Id, language, version) is not { } stored
                ? []
                : PantryCooked.Uses(PantryCooked.Lines(services, stored, audience, extras.Servings, version), household.Pantry),
            dish?.Left is null && CookLeftovers.HasPlace(services, recipe.Id, now, dish is null ? audience : CookLeftovers.Eaters(dish, services.GetRequiredService<AudienceResolver>(), audience)) ? CookLeftovers.Expected(services, recipe.Id, now) : null);
    }

    /// <summary>Form value that names a substitute.</summary>
    public static string SwapValue(SubstituteWorkedRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return row.Original + "\t" + row.Substitute;
    }

    /// <summary>Maps finishing and its undo.</summary>
    public static IEndpointRouteBuilder MapCookFinish(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(Path, (HttpContext ctx, IFormCollection form, IRecipeQuery recipes, TimeProvider time) =>
        {
            var original = form["original"].ToString() == "1";
            var version = form["version"].ToString();
            var language = original ? ContentLanguage.Original : LanguagePreference.Resolve(ctx).Content;
            if (RecipeVersionText.Load(recipes, form["recipeId"].ToString(), language, version) is not { } recipe)
            {
                return InstantResults.Done(ctx.Request, stored: false, Results.LocalRedirect("/"));
            }

            var now = time.GetUtcNow();
            var dish = Finish(ctx, form, recipe, language, version, InstantReplayMiddleware.TappedAt(ctx.Request, now), now);
            var query = Components.UI.RecipeAdaptSwitch.Query(original, version);
            var cooked = dish.IsQuiet ? "" : $"{(query.Length == 0 ? "?" : "&")}{Param}={dish.Id}";
            // "Not tolerated" goes on with the question which ingredient it was.
            var learn = dish.Answers.Any(a => a.Tolerated == false) ? "#vertragen" : "";
            return InstantResults.Done(ctx.Request, stored: true, Results.LocalRedirect(RecipeEndpoints.RecipePath(recipe.Id) + query + cooked + learn));
        });

        _ = app.MapPost(UndoPath, (HttpContext ctx, IFormCollection form, TimeProvider time, AudienceResolver audiences) =>
        {
            var household = ctx.RequestServices.CurrentHousehold();
            var dish = Undo(household, form["id"].ToString(), time.GetUtcNow(), audiences);
            return Results.LocalRedirect(dish is null ? PantryEndpoints.PagePath : RecipeEndpoints.RecipePath(dish.RecipeId));
        });
        _ = app.MapCookLeftovers();
        return app;
    }

    /// <summary>
    /// Takes a cooking back, from its own message or from the history (docs/features/history.md), which
    /// notes the rows it moved.
    /// </summary>
    internal static CookedDish? Undo(HouseholdStores household, string? id, DateTimeOffset now, AudienceResolver audiences)
    {
        ArgumentNullException.ThrowIfNull(household);
        ArgumentNullException.ThrowIfNull(audiences);
        lock (household.Folder.Gate)
        {
            if (household.Cooked.Find(id, now) is { } left)
            {
                // Before the rows are compared: what is left is no part of the history's entry, so putting it back asks anew.
                CookLeftovers.TakeBack(household, left, DayOf(left));
            }

            CookedDish? dish = null;
            var rows = household.Changed(now, () => dish = household.Cooked.Undo(id ?? "", now, DayOf, d => Revert(household, d, DayOf)));
            if (dish is not null && household.History.Recent(now).FirstOrDefault(e => e.Source == HistorySource.Cooked && e.Group == dish.Id && !e.IsUndone) is { } entry)
            {
                household.History.SetMove(entry.Id, new HistoryMove(now, Undone: true, rows), now);
            }

            return dish;
        }

        DateOnly DayOf(CookedDish dish)
        {
            return audiences.LocalDate(dish.At);
        }
    }

    /// <summary>
    /// A cooking that counts again has opened the packs it uses, on its own day. The undo of another dish may
    /// have closed them meanwhile, and the rows the history sets back do not know that: the pack would stay
    /// closed while a dish uses it. Only such a pack: one that is closed for another reason (a new pack bought
    /// since, a day somebody cleared) was not opened by this cooking and stays closed.
    /// A pack that was open before this cooking's undo and shows the day of a later dish now gets the earlier day:
    /// also when it showed the day of a third dish then, which was undone since.
    /// Returns <paramref name="rows"/> as the pantry holds them now.
    /// </summary>
    /// <param name="entry">The cooking's entry, still undone.</param>
    /// <param name="entries">All entries, to find the dishes undone after this one.</param>
    /// <param name="rows">The rows that putting the cooking back has just stored.</param>
    internal static IReadOnlyList<HistoryChange> OpenAgain(
        HouseholdStores household, HistoryEntry entry, IReadOnlyList<HistoryEntry> entries, IReadOnlyList<HistoryChange> rows, DateTimeOffset now, Func<CookedDish, DateOnly> dayOf)
    {
        ArgumentNullException.ThrowIfNull(household);
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(dayOf);
        var pantry = household.Pantry.HistoryRows;
        if (household.Cooked.Undone(entry.Group, now) is not { } dish || entry.Move is not { Undone: true } undone)
        {
            return rows;
        }

        var used = dish.Takes.Select(t => t.Before.Key).ToHashSet(StringComparer.Ordinal);
        var closed = entries
            .Where(e => e.Id != entry.Id && e is { Source: HistorySource.Cooked, Move: { Undone: true } move } && move.At >= undone.At)
            .SelectMany(e => e.Move!.Rows)
            .Where(r => r.Store == pantry.Name && IsOpen(r.Before) == true && IsOpen(r.After) == false)
            .Select(r => r.Key)
            .ToHashSet(StringComparer.Ordinal);
        var mine = rows.Where(r => r.Store == pantry.Name && r.After is not null && used.Contains(r.Key)).ToList();
        var keys = mine.Where(r => closed.Contains(r.Key)).Select(r => r.Key).ToHashSet(StringComparer.Ordinal);
        var day = dayOf(dish);
        // The pack was open until this cooking's undo. A dish of a later day that kept it open, or opened it
        // again meanwhile, shows its own day now, and the amounts the history moves leave that day alone: the pack
        // would look fresher than it is.
        var fresher = mine
            .Where(r => OpenedOn(undone.Rows.FirstOrDefault(u => u.Store == r.Store && u.Key == r.Key)?.Before) is not null
                && OpenedOn(r.After) is { } shown && shown > day && household.Cooked.DaysOfOthers(dish, r.Key, dayOf).Contains(shown))
            .Select(r => r.Key)
            .ToHashSet(StringComparer.Ordinal);
        if ((keys.Count == 0 && fresher.Count == 0) || !household.Pantry.Open(keys, day, fresher))
        {
            return rows;
        }

        var stored = pantry.Current();
        return [.. rows.Select(r => r.Store == pantry.Name && stored.TryGetValue(r.Key, out var row) ? r with { After = row } : r)];

        // Null when the row is not there.
        static bool? IsOpen(JsonElement? row)
        {
            return row is { ValueKind: JsonValueKind.Object } json
                ? json.TryGetProperty("opened", out var opened) && opened.ValueKind == JsonValueKind.String
                : null;
        }

        static DateOnly? OpenedOn(JsonElement? row)
        {
            return row is { ValueKind: JsonValueKind.Object } json && json.TryGetProperty("opened", out var opened) && opened.ValueKind == JsonValueKind.String
                && DateOnly.TryParseExact(opened.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                ? day
                : null;
        }
    }

    /// <summary>Whether undoing a cooking would give back food or answers; not when somebody changed all of it since.</summary>
    internal static bool GivesBack(HouseholdStores household, CookedDish dish, Func<CookedDish, DateOnly> dayOf)
    {
        var pantry = household.Pantry.All();
        var extras = household.Extras.Get(dish.RecipeId);
        var since = household.Cooked.Since(dish, dayOf);
        return Pantry.Differs(pantry, Pantry.PutBack(pantry, dish.Takes, dayOf(dish), since))
            // A pack that only a later dish keeps open: undoing hands it over to that one, nobody changed anything.
            || dish.Takes.Any(t => t is { Gone: false, Before.Opened: null } && since.Any(s => s.Take.Before.Key == t.Before.Key && (s.Take.Gone || pantry.Any(p => p.Key == t.Before.Key))))
            || dish.Answers.Any(a => StillTried(a, extras) || StillRated(a, extras) is not null)
            || household.SubstituteExperience.ForRecipe(dish.RecipeId).Any(dish.Swaps.Contains);
    }

    private static CookedDish Finish(
        HttpContext ctx, IFormCollection form, RecipeDetail recipe, ContentLanguage language, string version, DateTimeOffset at, DateTimeOffset now)
    {
        var services = ctx.RequestServices;
        var household = services.CurrentHousehold();
        var audiences = services.GetRequiredService<AudienceResolver>();
        var audience = Party(ctx, form, audiences);
        CookedDish done = null!;
        // A later tap for the same cooking ("Jetzt leer") joins its entry.
        lock (household.Folder.Gate)
        {
            _ = household.Record(HistorySource.Cooked, now, () => done = Store(), SignedIn.Account(ctx)?.Name, recipe.Title, recipe.Id, group: () => done.Id);
            // Not part of that entry: putting a cooking back would freeze the rest again without knowing it is there.
            return done.Left is null && CookLeftovers.Read(form) is > 0 and var portions
                ? household.Cooked.Update(done.Id, now, d => d with { Left = CookLeftovers.Store(services, d, CookLeftovers.Eaters(d, audiences, audience), portions, freeze: false) }) ?? done
                : done;
        }

        CookedDish Store()
        {
            return household.Cooked.Finish(recipe.Id, at, now, before =>
            {
                // The recipe's own title: each phone shows its language, and the freezer rules know no other.
                var title = services.GetRequiredService<IRecipeQuery>().GetById(recipe.Id)?.Title ?? recipe.Title;
                var dish = before ?? new CookedDish(StoreText.NewId(), recipe.Id, title, at, now, [], [], [], [], Party: audience.Key);
                if (before is null)
                {
                    var lines = PantryCooked.Lines(services, recipe, audience, household.Extras.Get(recipe.Id).Servings, version);
                    var (takes, restocked) = household.Pantry.TakeOut(lines, Values(form, "empty"), audiences.LocalDate(at));
                    dish = dish with { Takes = takes, Restocked = restocked };
                }
                else if (Values(form, "empty") is var empty && dish.Takes.Any(t => t is { Unclear: true, Gone: false } && empty.Contains(t.Before.Key)))
                {
                    // Another phone finished first and left what it could not know.
                    var (takes, restocked) = household.Pantry.Empty(dish.Takes, empty);
                    dish = dish with { Takes = takes, Restocked = [.. dish.Restocked, .. restocked], Emptied = now };
                }

                // Whoever ticks something has answered: the rest was good, also when the browser sent "all good"
                // along. Without a tick only "all good" says anything.
                var (notTolerated, notLiked, notWorked) = (Values(form, "notTolerated"), Values(form, "notLiked"), Values(form, "notWorked"));
                return notTolerated.Count + notLiked.Count + notWorked.Count == 0 && form["answer"].ToString() != Good ? dish : Answer(dish, notTolerated, notLiked, notWorked);
            });
        }

        CookedDish Answer(CookedDish dish, HashSet<string> notTolerated, HashSet<string> notLiked, HashSet<string> notWorked)
        {
            // Only for the people the screen named: a tap that waited offline must not count for others.
            var named = Values(form, "person");
            var people = household.People.GetAll().Where(p => named.Contains(p.Id));
            var extras = household.Extras.Get(recipe.Id);
            var day = audiences.LocalDate(at);
            var answers = TriedOpen.For(Answered(extras, at), [.. people], extras.Ratings)
                .Select(p => StoreAnswer(p.Id, extras, notTolerated.Contains(p.Id), notLiked.Contains(p.Id), day))
                .Where(a => a is not { Tolerated: null, Stars: null })
                .ToList();
            // A dish that did not taste good says nothing about a substitute nobody mentioned.
            var swaps = OpenSwaps(services, recipe.Id, audience, language, version)
                .Select(r => (Row: r, Worked: !notWorked.Contains(SwapValue(r))))
                .Where(s => !s.Worked || notLiked.Count == 0)
                .Select(s => new SubstituteAnswer(s.Row.Original, s.Row.Substitute, recipe.Id, day, s.Worked))
                .Where(a => household.SubstituteExperience.Set(a.Original, a.Substitute, a.RecipeId, a.On, a.Worked))
                .ToList();
            return dish with { Answers = [.. dish.Answers, .. answers], Swaps = [.. dish.Swaps, .. swaps] };
        }

        CookedAnswer StoreAnswer(string personId, RecipeExtras extras, bool notTolerated, bool notLiked, DateOnly day)
        {
            bool? tolerated = Answered(extras, at).Any(t => t.PersonId == personId) ? null : !notTolerated;
            // A tap that waited offline can arrive after the complaints it did not know about.
            if (tolerated == true && household.Diary.For(personId).Any(e => e.Kind == DiaryKind.Complaint && TriedEntry.Doubts(at, e.At)))
            {
                tolerated = null;
            }

            TriedEntry? replaced = null;
            if (tolerated is { } answer)
            {
                replaced = extras.Tried?.FirstOrDefault(t => t.PersonId == personId);
                // "All good" at the table is not yet "tolerated": the moment is kept, so complaints of the next hours take it back.
                _ = household.Extras.SetTried(recipe.Id, personId, answer, replaced?.Note, day, answer ? at : null);
            }

            // Whoever did not tolerate it has said nothing about the taste.
            var given = notLiked ? NotLikedStars : GoodStars;
            int? stars = extras.Ratings?.Any(r => r.PersonId == personId) == true || (notTolerated && !notLiked) ? null : given;
            if (stars is not null)
            {
                _ = household.Extras.SetRating(recipe.Id, personId, stars, day);
            }

            return new CookedAnswer(personId, tolerated, stars, replaced);
        }
    }

    /// <summary>Who it was cooked for, as the screen said it; without that who is picked now.</summary>
    private static ActiveAudience Party(HttpContext ctx, IFormCollection form, AudienceResolver audiences) =>
        form["party"].ToString() is { Length: > 0 } party
            ? audiences.Resolve(party) with { Guests = int.TryParse(form["guests"], out var guests) ? Math.Clamp(guests, 0, Portions.MaxGuests) : 0 }
            : audiences.Resolve(ctx);

    /// <summary>Takes back what a cooking stored.</summary>
    internal static void Revert(HouseholdStores household, CookedDish dish, Func<CookedDish, DateOnly> dayOf)
    {
        household.Pantry.PutBack(dish.Takes, [.. dish.Restocked.Select(s => s.Key)], dayOf(dish), household.Cooked.Since(dish, dayOf));
        foreach (var answer in dish.Answers)
        {
            // An answer somebody changed since is theirs and stays.
            var now = household.Extras.Get(dish.RecipeId);
            if (StillTried(answer, now))
            {
                if (answer.Replaced is { } before)
                {
                    household.Extras.PutBackTried(dish.RecipeId, before);
                }
                else
                {
                    household.Extras.RemoveTried(dish.RecipeId, answer.PersonId);
                }
            }

            if (StillRated(answer, now) is { } rating)
            {
                _ = household.Extras.SetRating(dish.RecipeId, answer.PersonId, null, rating.On);
            }
        }

        foreach (var swap in dish.Swaps)
        {
            household.SubstituteExperience.Remove(swap);
        }
    }

    private static bool StillTried(CookedAnswer answer, RecipeExtras extras) =>
        answer.Tolerated is { } tolerated
        && extras.Tried?.FirstOrDefault(t => t.PersonId == answer.PersonId) is { } tried
        && tried.Note == answer.Replaced?.Note && tried.Tolerated == tolerated && tried.Early == tolerated;

    private static RatingEntry? StillRated(CookedAnswer answer, RecipeExtras extras) =>
        answer.Stars is { } stars && extras.Ratings?.FirstOrDefault(r => r.PersonId == answer.PersonId) is { } rating && rating.Stars == stars ? rating : null;

    /// <summary>
    /// The answers that count for a cooking at this moment. "All good" said after an earlier one is
    /// open again: complaints after today's would not take that one back. So is one that complaints took back.
    /// </summary>
    private static List<TriedEntry> Answered(RecipeExtras extras, DateTimeOffset at) =>
        [.. (extras.Tried ?? []).Where(t => !t.Withdrawn && !(t.Early && at - t.At >= CookedStore.Lifetime))];

    /// <summary>
    /// The substitutes that were really cooked and not judged yet: those of the adapted view and of portions
    /// taken out. None when the text was cooked as written or a written version was, which may do without them.
    /// </summary>
    private static IReadOnlyList<SubstituteWorkedRow> OpenSwaps(IServiceProvider services, string recipeId, ActiveAudience audience, ContentLanguage language, string? version)
    {
        var recipes = services.GetRequiredService<IRecipeQuery>();
        if (RecipeVersion.AsWritten(version) || recipes.GetById(recipeId) is not { } german)
        {
            return [];
        }

        var recipe = german.EvaluatedFor(audience.Settings);
        var swaps = AdaptedView.For(recipe, audience.People, 1, audience.Guests).Swaps;
        if (swaps is not null && RecipeVariantEndpoints.Cooked(services, recipe, audience) is not null)
        {
            return [];
        }

        var portions = SplitLines.Picked(recipe, audience.People, audience.Guests);
        var shown = language.IsOriginal ? german : recipes.GetById(recipeId, language) ?? german;
        return [.. SubstituteWorked.Rows(german, shown, audience.Settings, services.CurrentHousehold().SubstituteExperience.ForRecipe(recipeId)).Where(r => r.Answer is null && Cooked(r))];

        bool Cooked(SubstituteWorkedRow row)
        {
            return (swaps is not null && recipe.Flags.Any(f => SubstituteRanking.OriginalKey(f) == row.Original && swaps.SwapOf(f) is not null))
                || portions.Any(p => p.Value.Portion?.ToDisplay == row.Substitute && SubstituteRanking.OriginalKey(p.Key) == row.Original);
        }
    }

    private static HashSet<string> Values(IFormCollection form, string name) =>
        form[name].OfType<string>().ToHashSet(StringComparer.Ordinal);
}
