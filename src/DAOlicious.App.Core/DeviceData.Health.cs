using DAOlicious.Web.Api;

namespace DAOlicious.App.Core;

/// <summary>A meal in the phone's health app, with what it takes to get it out again.</summary>
/// <param name="EntryId">The diary entry.</param>
/// <param name="PersonId">Whose entry it is.</param>
/// <param name="At">When it was eaten: tells an entry that got too old for the diary from a deleted one.</param>
/// <param name="Values">The names of the values written for it, now or earlier.</param>
/// <param name="Written">The health app has confirmed it. Without that it may be there or not, because the note comes first.</param>
internal sealed record HealthNote(string EntryId, string PersonId, DateTimeOffset At, IReadOnlyList<string> Values, bool Written = false);

/// <summary>Which diary entries this device has written to the phone's health app.</summary>
public sealed partial class DeviceData
{
    /// <summary>The signed-in account's own person; null when it is linked to none, or before the first sync.</summary>
    internal string? OwnPersonId => _store.Read<AppHouseholdResponse>(DeviceStore.Household)?.Me.PersonId;

    /// <summary>The entries whose values are or may be in the health app.</summary>
    internal IReadOnlyList<HealthNote> HealthNotes() => _store.Read<List<HealthNote>>(DeviceStore.Health) ?? [];

    /// <summary>Notes an entry in place of what was noted about it; false when the device is no longer the account's.</summary>
    internal bool NoteHealth(string accountId, HealthNote note) =>
        _store.Change<List<HealthNote>>(accountId, DeviceStore.Health, notes => [.. Without(notes, note.EntryId), note]);

    /// <summary>Forgets an entry whose values are no longer in the health app, or no longer the diary's business.</summary>
    internal void ForgetHealth(string accountId, string entryId) =>
        _ = _store.Change<List<HealthNote>>(accountId, DeviceStore.Health, notes => [.. Without(notes, entryId)]);

    private static IEnumerable<HealthNote> Without(List<HealthNote>? notes, string entryId) => (notes ?? []).Where(n => n.EntryId != entryId);
}
