using System.Security.Cryptography;
using System.Text;

namespace DAOlicious.Web.Accounts;

/// <summary>One-time invitation and device links (ADR 0015).</summary>
public sealed partial class AccountStore
{
    /// <summary>
    /// Creates a one-time invitation and returns the secret token for the link (shown once,
    /// only its hash is stored). <paramref name="forAccountId"/> makes it a link that adds a
    /// device to that account; <paramref name="forProfileId"/> links the new account to that
    /// person. <paramref name="householdId"/> is the household the new account joins (the
    /// inviter's); <paramref name="newHousehold"/>, when set, makes it a link that starts a new
    /// household with that name instead (wish 17c).
    /// </summary>
    public string Invite(
        string createdBy, string? name = null, string? forAccountId = null, string? forProfileId = null,
        string? householdId = null, string? newHousehold = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(createdBy);
        var token = EncodeId(RandomNumberGenerator.GetBytes(32));
        var now = _time.GetUtcNow();
        var invitation = new Invitation(
            EncodeId(RandomNumberGenerator.GetBytes(6)),
            Hash(token),
            (name ?? string.Empty).Trim(),
            forAccountId,
            createdBy,
            now,
            now + InvitationLifetime,
            forAccountId is null && newHousehold is null ? forProfileId : null,
            forAccountId is null && newHousehold is null && householdId is not Household.HouseholdRegistry.HomeId ? householdId : null,
            forAccountId is null ? newHousehold?.Trim() : null);
        lock (_lock)
        {
            using var guard = LockFile();
            var data = Fresh();
            Write(data with { Invitations = [.. data.Invitations.Where(i => i.ExpiresAt > now), invitation] });
        }

        return token;
    }

    /// <summary>The open (unused, unexpired) invitation behind <paramref name="token"/>, or null.</summary>
    public Invitation? FindInvitation(string? token)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 100)
        {
            return null;
        }

        var hash = Hash(token);
        var now = _time.GetUtcNow();
        lock (_lock)
        {
            return Current().Invitations.FirstOrDefault(i =>
                i.ExpiresAt > now
                && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(i.TokenHash), Encoding.ASCII.GetBytes(hash)));
        }
    }

    /// <summary>Open invitations, newest first.</summary>
    public IReadOnlyList<Invitation> OpenInvitations()
    {
        var now = _time.GetUtcNow();
        lock (_lock)
        {
            return [.. Current().Invitations.Where(i => i.ExpiresAt > now).OrderByDescending(i => i.CreatedAt)];
        }
    }

    /// <summary>Ends an invitation (used or revoked). False when it was not open.</summary>
    public bool RemoveInvitation(string id)
    {
        lock (_lock)
        {
            using var guard = LockFile();
            var data = Fresh();
            if (data.Invitations.All(i => i.Id != id))
            {
                return false;
            }

            Write(data with { Invitations = [.. data.Invitations.Where(i => i.Id != id)] });
            return true;
        }
    }

    /// <summary>Puts back an invitation that was taken for a passkey that could not be saved.</summary>
    public void RestoreInvitation(Invitation invitation)
    {
        ArgumentNullException.ThrowIfNull(invitation);
        lock (_lock)
        {
            using var guard = LockFile();
            var data = Fresh();
            if (invitation.ExpiresAt > _time.GetUtcNow() && data.Invitations.All(i => i.Id != invitation.Id))
            {
                Write(data with { Invitations = [.. data.Invitations, invitation] });
            }
        }
    }
}
