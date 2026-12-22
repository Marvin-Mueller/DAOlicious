using DAOlicious.Web.Api;

namespace DAOlicious.App.Core;

/// <summary>Which diary entries this device has written to the phone's health app.</summary>
public sealed partial class DeviceData
{
    /// <summary>The signed-in account's own person; null when it is linked to none, or before the first sync.</summary>
    internal string? OwnPersonId => _store.Read<AppHouseholdResponse>(DeviceStore.Household)?.Me.PersonId;

    /// <summary>Ids of the entries whose values are in the health app.</summary>
    internal IReadOnlySet<string> InHealth() => (_store.Read<List<string>>(DeviceStore.Health) ?? []).ToHashSet();

    /// <summary>Notes that an entry's values are in the health app, or no longer.</summary>
    internal void SetInHealth(string entryId, bool added)
    {
        HashSet<string> ids = [.. InHealth()];
        if (added ? ids.Add(entryId) : ids.Remove(entryId))
        {
            _store.Write<List<string>>(DeviceStore.Health, [.. ids]);
        }
    }
}
