using System.Text.Json;

namespace DAOlicious.Web.History;

/// <summary>What the app did, so the history can say it and offer the way there.</summary>
public enum HistorySource
{
    /// <summary>Unknown value of a later version; never written.</summary>
    None = 0,

    /// <summary>A recipe was added to the household.</summary>
    RecipeAdded = 1,

    /// <summary>A recipe went onto the shopping list.</summary>
    RecipeOnList = 2,

    /// <summary>A week of the plan went onto the shopping list.</summary>
    WeekOnList = 3,

    /// <summary>The bought lines went into the pantry.</summary>
    PutAway = 4,

    /// <summary>A scanned product went into the pantry, or a scanned list onto the shopping list.</summary>
    Scan = 5,

    /// <summary>A receipt brought prices, and what the app learned from it.</summary>
    Receipt = 6,

    /// <summary>What was cooked left the pantry.</summary>
    Cooked = 7,

    /// <summary>The app put something on the shopping list by itself.</summary>
    Restock = 8,

    /// <summary>A meal read from a photo went into one person's diary.</summary>
    Meal = 9,

    /// <summary>The scan of an export slip marked it as stamped.</summary>
    Slip = 10,

    /// <summary>A meal with guests was set up from one sentence: occasion, invitation, menu and its shopping lines.</summary>
    Evening = 11,

    /// <summary>A dish of an evening exchanged because a guest's answer turned it Red (docs/plans/evening.md).</summary>
    MenuRefit = 12,
}

/// <summary>One row of a store before and after; null = the row was not there.</summary>
/// <param name="Store">Name of the <see cref="IHistoryRows"/>.</param>
/// <param name="Key">The row's key in that store.</param>
/// <param name="Before">The row before.</param>
/// <param name="After">The row after.</param>
/// <param name="At">When. An entry that grows has changes of several moments.</param>
public sealed record HistoryChange(string Store, string Key, JsonElement? Before, JsonElement? After, DateTimeOffset At);

/// <summary>The last undo or "put back" of an entry.</summary>
/// <param name="At">When.</param>
/// <param name="Undone">True for the undo.</param>
/// <param name="Rows">One change per row it moved: as it was before the move, and as it left it.</param>
public sealed record HistoryMove(DateTimeOffset At, bool Undone, IReadOnlyList<HistoryChange> Rows);

/// <summary>One thing the app added or took out, as one step to undo (docs/features/history.md).</summary>
/// <param name="Id">Id for the undo.</param>
/// <param name="At">When it happened.</param>
/// <param name="Source">What the app did.</param>
/// <param name="Changes">The rows that changed; empty for a recipe or a meal.</param>
/// <param name="By">Name of the account that did it; null when nobody was signed in.</param>
/// <param name="Title">The recipe or the market it is about; null when the rows say it.</param>
/// <param name="RecipeId">The recipe, for its picture and the way there.</param>
/// <param name="PersonId">Only who may see this person's diary sees the entry.</param>
/// <param name="DiaryId">The diary entry. What was eaten stays in the diary only.</param>
/// <param name="Group">Later writes with the same key join this entry: one walk, one trip.</param>
/// <param name="Move">The last undo or "put back"; null = never undone.</param>
/// <param name="Bought">What a receipt taught about regular purchases.</param>
public sealed record HistoryEntry(
    string Id,
    DateTimeOffset At,
    HistorySource Source,
    IReadOnlyList<HistoryChange> Changes,
    string? By = null,
    string? Title = null,
    string? RecipeId = null,
    string? PersonId = null,
    string? DiaryId = null,
    string? Group = null,
    HistoryMove? Move = null,
    IReadOnlyList<Shopping.BoughtItem>? Bought = null)
{
    /// <summary>Whether it is undone right now.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsUndone => Move is { Undone: true };
}
