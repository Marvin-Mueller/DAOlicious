using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Diary;

/// <summary>A dish the person may have eaten, from the week plan or cooked that day.</summary>
/// <param name="Id">The recipe.</param>
/// <param name="Title">Its title.</param>
/// <param name="IsEaten">The sentence says so itself. Otherwise the person is asked: planned is not eaten.</param>
public sealed record SentenceDish(string Id, string Title, bool IsEaten);

/// <summary>
/// What the app proposes to log from one sentence (docs/features/diary-sentence.md): the reading,
/// together with the dishes of that day the diary does not have yet. Nothing here is stored.
/// </summary>
/// <param name="Reading">What the sentence says.</param>
/// <param name="Dishes">Dishes to tick.</param>
/// <param name="IsLogged">The meal the sentence speaks of is in the diary already.</param>
public sealed record SentenceProposal(SentenceReading Reading, IReadOnlyList<SentenceDish> Dishes, bool IsLogged = false)
{
    /// <summary>How far a named time may be from a logged meal that is still the same one.</summary>
    private static readonly TimeSpan SameMeal = TimeSpan.FromHours(2);

    /// <summary>What to write into the field for food; empty when a dish of the household covers it or it is logged.</summary>
    public string? Food => IsLogged || Dishes.Any(d => d.IsEaten) ? null : Reading.Food;

    /// <summary>The kinds to tick: "Anderes" when it only says that something was wrong, the note has the words.</summary>
    public Complaints Complaints => Reading is { Unwell: true, Complaints: Complaints.None } ? Complaints.Other : Reading.Complaints;

    /// <summary>Whether the sheet asks what was eaten.</summary>
    public bool AsksForFood => Reading.IsEmpty || Food is not null || (Reading.Ate && !IsLogged && Dishes.Count == 0);

    /// <summary>Reads a sentence for a person.</summary>
    public static SentenceProposal For(string sentence, PersonProfile person, IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(sentence);
        ArgumentNullException.ThrowIfNull(person);
        ArgumentNullException.ThrowIfNull(services);
        var audiences = services.GetRequiredService<AudienceResolver>();
        var language = services.GetRequiredService<Texts>().Language;
        var recipes = DiaryEndpoints.Recipes(services);
        var meals = services.GetRequiredService<DiaryStore>().For(person.Id).Where(e => e.Kind == DiaryKind.Meal).ToList();
        var now = audiences.LocalNow();
        var plan = services.GetRequiredService<MealPlanStore>().GetAll()
            .Where(m => m.Day <= DateOnly.FromDateTime(now) && audiences.Resolve(m.AudienceKey).People.Any(p => p.Id == person.Id))
            .Select(m => m with { RecipeTitle = recipes.GetById(m.RecipeId, language.Content)?.Title ?? m.RecipeTitle })
            .ToList();

        var foods = new SentenceFoods([.. recipes.IngredientNames(), .. recipes.TranslatedIngredientNames(language.Content)], plan.Select(m => m.RecipeTitle));
        var reading = DiarySentence.Read(sentence, DiaryWords.For(language.BaseLanguage), now, foods.Contains, EatenAt);
        if (Logged(reading, [.. meals.Select(e => (audiences.ToLocal(e.At), e.Title))]) is { } logged)
        {
            return new SentenceProposal(reading with { MealAt = logged }, [], IsLogged: true);
        }

        var day = DateOnly.FromDateTime(reading.MealAt);
        var ofDay = plan.Where(m => m.Day == day && !meals.Any(e => e.RecipeId == m.RecipeId && audiences.LocalDate(e.At) == day)).ToList();
        return new SentenceProposal(reading, [.. Asked(reading, ofDay).DistinctBy(d => d.Id)]);

        DateTime? EatenAt(DateOnly on, MealSlot? slot)
        {
            return meals.Select(e => audiences.ToLocal(e.At))
                .Where(at => DateOnly.FromDateTime(at) == on && (slot is null || SlotOf(at) == slot))
                .Max(at => (DateTime?)at);
        }
    }

    /// <summary>
    /// When the named food was eaten, if the diary has it: "Bauchweh nach dem Käsebrot" speaks of the bread
    /// logged at noon, and a second one would count twice in the hints. "Käsebrot gegessen" alone logs a new one.
    /// </summary>
    internal static DateTime? Logged(SentenceReading reading, IReadOnlyList<(DateTime At, string? Title)> meals)
    {
        ArgumentNullException.ThrowIfNull(reading);
        ArgumentNullException.ThrowIfNull(meals);
        if (reading.Food is not { } food || !(reading.HasComplaint || reading.Good || reading.MaybeGood))
        {
            return null;
        }

        return meals
            .Where(m => m.At.Date == reading.MealAt.Date
                && (!reading.HasComplaint || m.At <= reading.ComplaintAt)
                && (!reading.KnowsMealTime || (m.At - reading.MealAt).Duration() <= SameMeal)
                && m.Title is { } title && (string.Equals(title, food, StringComparison.CurrentCultureIgnoreCase) || SentenceFoods.IsAllOf(food, title)))
            .Max(m => (DateTime?)m.At);
    }

    /// <summary>
    /// The planned dishes worth asking about: the one the sentence names, else those of the meal it
    /// names, else the last meal before the complaint. One it names only in part is not ticked. A meal the person already described needs no question.
    /// </summary>
    internal static IEnumerable<SentenceDish> Asked(SentenceReading reading, IReadOnlyList<PlannedMeal> ofDay)
    {
        ArgumentNullException.ThrowIfNull(reading);
        ArgumentNullException.ThrowIfNull(ofDay);
        if (reading.Food is { } food)
        {
            return ofDay.Where(m => SentenceFoods.SameDish(food, m.RecipeTitle)).Select(m => new SentenceDish(m.RecipeId, m.RecipeTitle, SentenceFoods.IsAllOf(food, m.RecipeTitle)));
        }

        if (!reading.HasComplaint && !reading.Ate)
        {
            return [];
        }

        var slot = reading.Meal ?? ofDay.Where(m => reading.ComplaintAt.Date > reading.MealAt.Date || m.Meal <= SlotOf(reading.ComplaintAt))
            .Max(m => (MealSlot?)m.Meal);
        // "Znacht gegessen": the dish planned for it is what the person says they ate.
        return ofDay.Where(m => m.Meal == slot).Select(m => new SentenceDish(m.RecipeId, m.RecipeTitle, reading.Ate));
    }

    /// <summary>The meal a time of day belongs to.</summary>
    internal static MealSlot SlotOf(DateTime at) => at.Hour switch
    {
        < 11 => MealSlot.Breakfast,
        < 17 => MealSlot.Lunch,
        _ => MealSlot.Dinner,
    };
}
