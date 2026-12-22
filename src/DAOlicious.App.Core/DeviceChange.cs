using System.Text.Json.Serialization;
using DAOlicious.Data;
using DAOlicious.Web.Api;

namespace DAOlicious.App.Core;

/// <summary>The household data a change belongs to: changes keep their order within one lane, and a stuck lane does not hold back the others.</summary>
public enum OutboxLane
{
    /// <summary>The shopping list.</summary>
    Shopping = 0,

    /// <summary>The week plan.</summary>
    Plan = 1,

    /// <summary>The food diary.</summary>
    Diary = 2,

    /// <summary>What the household keeps with its recipes.</summary>
    Recipes = 3,
}

/// <summary>
/// One change made on the device, as the outbox keeps it until the server has it. Every change
/// is safe to send twice (explicit states and ids made on the device, ADR 0017).
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "change")]
[JsonDerivedType(typeof(LineTicked), "tick")]
[JsonDerivedType(typeof(LineAdded), "line")]
[JsonDerivedType(typeof(StapleSet), "staple")]
[JsonDerivedType(typeof(MealPlanned), "plan")]
[JsonDerivedType(typeof(MealRemoved), "unplan")]
[JsonDerivedType(typeof(LeftoversSet), "leftovers")]
[JsonDerivedType(typeof(MealMoved), "move")]
[JsonDerivedType(typeof(DiaryAdded), "log")]
[JsonDerivedType(typeof(DiaryRemoved), "unlog")]
[JsonDerivedType(typeof(FavoriteSet), "favorite")]
[JsonDerivedType(typeof(ServingsSet), "servings")]
[JsonDerivedType(typeof(NoteWritten), "note")]
public abstract record DeviceChange
{
    /// <summary>Which data the change belongs to.</summary>
    [JsonIgnore]
    public abstract OutboxLane Lane { get; }
}

/// <summary>A shopping line ticked off or opened again.</summary>
/// <param name="Key">The line's <see cref="ShoppingLine.Key"/>.</param>
/// <param name="Done">The state the person set.</param>
public sealed record LineTicked(string Key, bool Done) : DeviceChange
{
    /// <inheritdoc/>
    public override OutboxLane Lane => OutboxLane.Shopping;
}

/// <summary>An own shopping line.</summary>
/// <param name="Id">Id made on the device.</param>
/// <param name="Name">What was typed in.</param>
/// <param name="Department">Department picked by hand, or null to let the server guess.</param>
public sealed record LineAdded(string Id, string Name, string? Department) : DeviceChange
{
    /// <inheritdoc/>
    public override OutboxLane Lane => OutboxLane.Shopping;
}

/// <summary>"Immer im Haus" switched for a line.</summary>
/// <param name="Name">The line's name.</param>
/// <param name="Department">The line's department.</param>
/// <param name="On">The state the person set.</param>
public sealed record StapleSet(string Name, string? Department, bool On) : DeviceChange
{
    /// <inheritdoc/>
    public override OutboxLane Lane => OutboxLane.Shopping;
}

/// <summary>A recipe planned for a meal; planned again for the same meal it only changes the party.</summary>
/// <param name="LocalId">Id the meal has on the device until the server gives it its own.</param>
/// <param name="Day">Day of the meal.</param>
/// <param name="Meal">Meal of the day.</param>
/// <param name="RecipeId">The recipe.</param>
/// <param name="RecipeTitle">Its title, to show until the server answered.</param>
/// <param name="Party">"Today for" key of the party.</param>
public sealed record MealPlanned(string LocalId, DateOnly Day, MealSlot Meal, string RecipeId, string RecipeTitle, string Party) : DeviceChange
{
    /// <inheritdoc/>
    public override OutboxLane Lane => OutboxLane.Plan;

    /// <summary>Whether <paramref name="meal"/> is this dish on this meal: the plan holds it once.</summary>
    public bool IsSameDish(PlannedMeal meal)
    {
        ArgumentNullException.ThrowIfNull(meal);
        return meal.Day == Day && meal.Meal == Meal && meal.RecipeId == RecipeId;
    }
}

/// <summary>A planned meal removed.</summary>
/// <param name="MealId">Its id, from the server or still the device's own.</param>
public sealed record MealRemoved(string MealId) : DeviceChange
{
    /// <inheritdoc/>
    public override OutboxLane Lane => OutboxLane.Plan;
}

/// <summary>A planned meal marked as leftovers or as cooked fresh.</summary>
/// <param name="MealId">Its id, from the server or still the device's own.</param>
/// <param name="Leftovers">The state the person set.</param>
public sealed record LeftoversSet(string MealId, bool Leftovers) : DeviceChange
{
    /// <inheritdoc/>
    public override OutboxLane Lane => OutboxLane.Plan;
}

/// <summary>A planned meal moved to another day or meal.</summary>
/// <param name="MealId">Its id, from the server or still the device's own.</param>
/// <param name="Day">The new day.</param>
/// <param name="Meal">The new meal of the day.</param>
public sealed record MealMoved(string MealId, DateOnly Day, MealSlot Meal) : DeviceChange
{
    /// <inheritdoc/>
    public override OutboxLane Lane => OutboxLane.Plan;
}

/// <summary>A meal, complaint or day without complaints logged in the diary.</summary>
/// <param name="Entry">The entry as it is sent.</param>
/// <param name="RecipeTitle">Title of the recipe eaten, to show until the server answered.</param>
public sealed record DiaryAdded(AppDiaryAdd Entry, string? RecipeTitle = null) : DeviceChange
{
    /// <inheritdoc/>
    public override OutboxLane Lane => OutboxLane.Diary;

    /// <summary>The id the entry has in the diary, on the device as on the server.</summary>
    [JsonIgnore]
    public string EntryId => AppApiContract.DiaryIdPrefix + Entry.Id;
}

/// <summary>A diary entry removed.</summary>
/// <param name="EntryId">Its id in the diary.</param>
public sealed record DiaryRemoved(string EntryId) : DeviceChange
{
    /// <inheritdoc/>
    public override OutboxLane Lane => OutboxLane.Diary;
}

/// <summary>A change to what the household keeps with a recipe.</summary>
/// <param name="RecipeId">The recipe.</param>
public abstract record RecipeChange(string RecipeId) : DeviceChange
{
    /// <inheritdoc/>
    public override OutboxLane Lane => OutboxLane.Recipes;
}

/// <summary>A recipe marked or unmarked as a favourite.</summary>
/// <param name="RecipeId">The recipe.</param>
/// <param name="On">The state the person set.</param>
public sealed record FavoriteSet(string RecipeId, bool On) : RecipeChange(RecipeId);

/// <summary>The portions a recipe is written for, corrected.</summary>
/// <param name="RecipeId">The recipe.</param>
/// <param name="Servings">The number the person set.</param>
public sealed record ServingsSet(string RecipeId, int Servings) : RecipeChange(RecipeId);

/// <summary>The note on a recipe written, changed or removed.</summary>
/// <param name="RecipeId">The recipe.</param>
/// <param name="Note">The note, or null without one.</param>
public sealed record NoteWritten(string RecipeId, string? Note) : RecipeChange(RecipeId);
