namespace DAOlicious.Web.Accounts;

public sealed partial class AccountStore
{
    /// <summary>
    /// People of a household who had an account that was removed: their diary stays private
    /// (ADR 0025, addendum 6) until an invitation for them is used or the person is deleted.
    /// </summary>
    public IReadOnlySet<string> KeptPeople(string householdId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(householdId);
        lock (_lock)
        {
            return Current().Kept.Where(k => k.HouseholdId == householdId).Select(k => k.ProfileId).ToHashSet(StringComparer.Ordinal);
        }
    }

    /// <summary>Forgets a deleted person: there is no diary left to keep.</summary>
    public void ForgetKept(string householdId, string? profileId)
    {
        lock (_lock)
        {
            using var guard = LockFile();
            var data = Fresh();
            var person = new KeptPerson(householdId, profileId ?? "");
            if (data.Kept.Contains(person))
            {
                Write(data with { Kept = [.. data.Kept.Where(k => k != person)] });
            }
        }
    }

    /// <summary>A person without an account whose diary is kept for them.</summary>
    private sealed record KeptPerson(string HouseholdId, string ProfileId);
}
