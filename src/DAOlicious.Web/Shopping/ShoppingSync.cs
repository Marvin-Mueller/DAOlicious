namespace DAOlicious.Web.Shopping;

/// <summary>An own line typed in on a device without a connection, with the id the device gave it.</summary>
/// <param name="Id">Device id (8 to 64 letters, digits or hyphens); the same id is added once.</param>
/// <param name="Name">What was typed in.</param>
/// <param name="Department">Department picked in the form; empty or null lets the app guess.</param>
public sealed record OfflineOwnLine(string Id, string Name, string? Department = null);

/// <summary>
/// Applies what a device changed on the shopping list without a connection (ADR 0017): the
/// browser's offline script and the native app's outbox (ADR 0037 point 4) send the same
/// changes. Explicit states instead of toggles and device ids for own lines, so a change
/// sent twice after a flaky connection neither flips back nor adds a line twice.
/// </summary>
public sealed class ShoppingSync(ShoppingListStore list, OwnEntryDepartment departments, ShoppingAisleMemory memory, TimeProvider time)
{
    /// <summary>Most lines one sync may change (a long list, with room to spare).</summary>
    public const int MaxChanges = 500;

    /// <summary>
    /// Adds the own lines (each once), then sets the ticked state and the market per line key;
    /// the last word per line wins and lines removed meanwhile are skipped.
    /// </summary>
    /// <param name="done">Line key and its state as the device last saw it.</param>
    /// <param name="own">Own lines typed in on the device.</param>
    /// <param name="addedBy">Account name shown on new lines.</param>
    /// <param name="markets">
    /// Line key and the market it was moved to (null or empty: anywhere, 48b2). The caller keeps
    /// only the household's favourite markets; devices that never moved a line send none.
    /// </param>
    public void Apply(IReadOnlyCollection<(string Key, bool Done)> done, IReadOnlyCollection<OfflineOwnLine> own, string? addedBy,
        IReadOnlyCollection<(string Key, string? MarketId)>? markets = null)
    {
        ArgumentNullException.ThrowIfNull(done);
        ArgumentNullException.ThrowIfNull(own);
        var picked = new Dictionary<string, OfflineOwnLine>(StringComparer.Ordinal);
        foreach (var line in own)
        {
            _ = picked.TryAdd(line.Id ?? "", line);
        }

        var added = list.AddOwnOffline(
            [.. own.Select(o => (o.Id ?? "", o.Name ?? ""))], addedBy,
            item => departments.For(picked.GetValueOrDefault(item.Id)?.Department ?? OwnEntryDepartment.GuessValue, item.Name));
        // Like the online form: a hand-picked department is remembered, but only for a line
        // that is really new, so a replayed sync never undoes a later move.
        foreach (var id in added)
        {
            if (picked.TryGetValue(id, out var pick) && pick.Department is { } department && OwnEntryDepartment.IsKnown(department))
            {
                memory.Remember(pick.Name, department, time.GetUtcNow());
            }
        }

        list.SetDone(done);
        if (markets is { Count: > 0 })
        {
            _ = list.SetLineMarkets(markets);
        }
    }
}
