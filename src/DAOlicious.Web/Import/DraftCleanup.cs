using DAOlicious.Web.Household;

namespace DAOlicious.Web.Import;

/// <summary>
/// Deletes expired drafts and scanned photos (<see cref="DraftStore.RemoveExpired"/>) of every household,
/// also of one that never starts another draft.
/// </summary>
public sealed class DraftCleanup(HouseholdRegistry households, TimeProvider time, ILogger<DraftCleanup> logger)
    : HouseholdRounds(households, time, TimeSpan.FromHours(1), logger)
{
    /// <inheritdoc />
    protected override void Run(HouseholdStores household, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(household);
        household.Drafts.RemoveExpired();
    }
}
