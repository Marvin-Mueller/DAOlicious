using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.App.Core;

/// <summary>
/// Hands meals of the phone owner's own diary to the phone's health app, and takes them out again when
/// the person says so or the entry is gone from the diary, wherever it was deleted.
/// </summary>
public sealed class HealthLog : IDisposable
{
    private readonly IHealthStore _store;
    private readonly HouseholdSync _household;

    /// <summary>The list of handed-over meals is read, changed and written in one go.</summary>
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Follows <paramref name="household"/> to notice deleted entries.</summary>
    /// <param name="store">The phone's health app.</param>
    /// <param name="household">The household on this device.</param>
    public HealthLog(IHealthStore store, HouseholdSync household)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(household);
        (_store, _household) = (store, household);
        _household.Changed += Follow;
    }

    /// <summary>Which health app this device has.</summary>
    public HealthApp App => _store.App;

    /// <summary>Entries whose values this device has written to the health app.</summary>
    public IReadOnlySet<string> Added() => _household.Data?.InHealth() ?? new HashSet<string>();

    /// <summary>Adds a meal to the health app or takes it out again; only from the owner's own diary, because it is their body the values are about.</summary>
    /// <param name="entry">The diary entry.</param>
    /// <param name="add">Adds it when true.</param>
    public async Task<HealthWrite> ChangeAsync(DiaryEntry entry, bool add)
    {
        ArgumentNullException.ThrowIfNull(entry);
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_household.Data is not { } data || data.OwnPersonId != entry.PersonId)
            {
                return HealthWrite.Failed;
            }

            var outcome = (add, HealthMeal.Of(entry)) switch
            {
                (false, _) => await _store.RemoveAsync(entry.Id).ConfigureAwait(false),
                (true, { } meal) => await _store.WriteAsync(meal).ConfigureAwait(false),
                _ => HealthWrite.Failed,
            };
            if (outcome == HealthWrite.Done)
            {
                data.SetInHealth(entry.Id, add);
            }

            return outcome;
        }
        finally
        {
            _ = _gate.Release();
        }
    }

    /// <summary>Takes meals out of the health app whose entry the diary no longer has. What fails stays noted for the next time.</summary>
    public async Task TidyAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            // Without the owner's own diary at hand nothing says that an entry was deleted.
            if (_household.Data is not { } data || data.InHealth() is not { Count: > 0 } added
                || data.Diary() is not { } diary || data.OwnPersonId is not { } own || diary.People.All(p => p.Id != own))
            {
                return;
            }

            foreach (var gone in added.Except(diary.Entries.Select(e => e.Id)))
            {
                if (await _store.RemoveAsync(gone).ConfigureAwait(false) == HealthWrite.Done)
                {
                    data.SetInHealth(gone, false);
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

    private void Follow(object? sender, EventArgs e) =>
        // Raised on the thread of a tap too, and reading the diary takes a moment.
        _ = Task.Run(TidyAsync);
}
