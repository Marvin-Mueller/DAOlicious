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
public sealed record SentenceProposal(SentenceReading Reading, IReadOnlyList<SentenceDish> Dishes)
{
    /// <summary>What to write into the field for food; empty when a dish of the household covers it.</summary>
    public string? Food => Dishes.Any(d => d.IsEaten) ? null : Reading.Food;

    /// <summary>The kinds to tick: "Anderes" when it only says that something was wrong, the note has the words.</summary>
    public Complaints Complaints => Reading is { Unwell: true, Complaints: Complaints.None } ? Complaints.Other : Reading.Complaints;

    /// <summary>Whether the sheet asks what was eaten.</summary>
    public bool AsksForFood => Reading.IsEmpty || Food is not null || (Reading.Ate && Dishes.Count == 0);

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

        var foods = new SentenceFoods(recipes.IngredientNames(), plan.Select(m => m.RecipeTitle));
        var reading = DiarySentence.Read(sentence, DiaryWords.For(language.BaseLanguage), now, foods.Contains, EatenAt);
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
