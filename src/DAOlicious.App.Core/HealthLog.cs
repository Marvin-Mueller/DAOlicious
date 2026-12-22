using DAOlicious.Data;
using DAOlicious.Domain;
using Microsoft.Data.Sqlite;

namespace DAOlicious.App.Core;

/// <summary>
/// Hands meals of the phone owner's own diary to the phone's health app, and takes them out again when
/// the person says so or the entry is gone from the diary, wherever it was deleted.
/// </summary>
public sealed class HealthLog : IDisposable
{
    /// <summary>
    /// How long before the diary's own limit a missing entry already counts as too old, in case the
    /// clocks of phone and server differ. A meal left in the health app does less harm than a lost one.
    /// </summary>
    private const int ExpiryMarginDays = 7;

    private readonly IHealthStore _store;
    private readonly HouseholdSync _household;
    private readonly TimeProvider _time;

    /// <summary>The list of handed-over meals is read, changed and written in one go.</summary>
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Follows <paramref name="household"/> to notice deleted entries, also those deleted before; the app creates it at its start.</summary>
    /// <param name="store">The phone's health app.</param>
    /// <param name="household">The household on this device.</param>
    /// <param name="time">The clock.</param>
    public HealthLog(IHealthStore store, HouseholdSync household, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(household);
        ArgumentNullException.ThrowIfNull(time);
        (_store, _household, _time) = (store, household, time);
        _household.Changed += Follow;
        Follow(this, EventArgs.Empty);
    }

    /// <summary>Which health app this device has.</summary>
    public HealthApp App => _store.App;

    /// <summary>Entries whose values this device has written to the health app.</summary>
    public IReadOnlySet<string> Added() => (_household.Data?.HealthNotes() ?? []).Where(n => n.Written).Select(n => n.EntryId).ToHashSet();

    /// <summary>Adds a meal to the health app or takes it out again; only from the owner's own diary, because it is their body the values are about.</summary>
    /// <param name="entry">The diary entry.</param>
    /// <param name="add">Adds it when true.</param>
    public async Task<HealthWrite> ChangeAsync(DiaryEntry entry, bool add)
    {
        ArgumentNullException.ThrowIfNull(entry);
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            return (OwnerOf(entry), add) switch
            {
                (null, _) => HealthWrite.Failed,
                ({ } owner, true) => await AddAsync(owner.Data, owner.AccountId, entry).ConfigureAwait(false),
                ({ } owner, false) => await RemoveAsync(owner.Data, owner.AccountId, entry.Id).ConfigureAwait(false),
            };
        }
        catch (SqliteException)
        {
            // A full phone, for example. The note is made before the values are written, so nothing is lost track of.
            return HealthWrite.Failed;
        }
        finally
        {
            _ = _gate.Release();
        }
    }

    /// <summary>Takes meals out of the health app whose entry was deleted from the diary. What fails stays noted for the next time.</summary>
    public async Task TidyAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_household.Data is not { AccountId: { } account } data || data.HealthNotes() is not { Count: > 0 } notes || data.Diary() is not { } diary)
            {
                return;
            }

            // Only a diary at hand can say that an entry was deleted from it.
            var people = diary.People.Select(p => p.Id).ToHashSet();
            var entries = diary.Entries.Select(e => e.Id).ToHashSet();
            var kept = _time.GetUtcNow().AddDays(ExpiryMarginDays - DiaryEntry.KeepDays);
            foreach (var gone in notes.Where(n => people.Contains(n.PersonId) && !entries.Contains(n.EntryId)))
            {
                if (gone.At < kept)
                {
                    // Too old for the diary, nobody deleted it: it stays in the person's health history.
                    data.ForgetHealth(account, gone.EntryId);
                }
                else
                {
                    _ = await RemoveAsync(data, account, gone.EntryId).ConfigureAwait(false);
                }
            }
        }
        finally
        {
            _ = _gate.Release();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _household.Changed -= Follow;
        _gate.Dispose();
    }

    /// <summary>The household on this device while the entry is from the signed-in account's own diary; null otherwise.</summary>
    private (DeviceData Data, string AccountId)? OwnerOf(DiaryEntry entry) =>
        _household.Data is { AccountId: { } account } data && data.OwnPersonId == entry.PersonId ? (data, account) : null;

    private async Task<HealthWrite> AddAsync(DeviceData data, string account, DiaryEntry entry)
    {
        if (HealthMeal.Of(entry) is not { } meal)
        {
            return HealthWrite.Failed;
        }

        var (answer, values) = await _store.AskAsync().ConfigureAwait(false);
        if (answer != HealthWrite.Done)
        {
            return answer;
        }

        // The system's question can stay open for long: somebody else may be signed in by now.
        if (OwnerOf(entry)?.AccountId != account)
        {
            return HealthWrite.Failed;
        }

        // Noted first: when the app ends in between, deleting the entry still takes the meal out.
        var before = data.HealthNotes().FirstOrDefault(n => n.EntryId == entry.Id);
        var note = new HealthNote(entry.Id, entry.PersonId, entry.At, [.. values.Union(before?.Values ?? [])]);
        if (!data.NoteHealth(account, note))
        {
            return HealthWrite.Failed;
        }

        var outcome = await _store.WriteAsync(meal, values).ConfigureAwait(false);
        if (outcome == HealthWrite.Done)
        {
            _ = data.NoteHealth(account, note with { Written = true });
        }
        else if (before is null)
        {
            data.ForgetHealth(account, entry.Id);
        }

        return outcome;
    }

    private async Task<HealthWrite> RemoveAsync(DeviceData data, string account, string entryId)
    {
        if (data.HealthNotes().FirstOrDefault(n => n.EntryId == entryId) is not { } note)
        {
            return HealthWrite.Done;
        }

        var outcome = await _store.RemoveAsync(entryId, note.Values).ConfigureAwait(false);
        if (outcome == HealthWrite.Done)
        {
            data.ForgetHealth(account, entryId);
        }

        return outcome;
    }

    private void Follow(object? sender, EventArgs e) =>
        // Raised on the thread of a tap too, and reading the diary takes a moment.
        _ = Task.Run(TidyAsync);
}
