using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;

namespace DAOlicious.Web.Accounts;

/// <summary>
/// Creates and redeems one-time invitation links (valid <see cref="Lifetime"/>). Only a
/// hash of the token is stored, so a copy of <c>accounts.db</c> cannot be used to sign up.
/// </summary>
public sealed class InvitationService(AccountsDbContext db, TimeProvider time)
{
    /// <summary>How long a link stays valid.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    /// <summary>Creates an invitation and returns the token for the link.</summary>
    public async Task<string> CreateAsync(string createdBy, CancellationToken ct = default)
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24))
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');
        var now = time.GetUtcNow();
        _ = db.Invitations.Add(new Invitation
        {
            TokenHash = Hash(token),
            CreatedAt = now,
            ExpiresAt = now + Lifetime,
            CreatedBy = createdBy,
        });
        _ = await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return token;
    }

    /// <summary>The open invitation for <paramref name="token"/>, or null if unknown, used or expired.</summary>
    public async Task<Invitation?> FindOpenAsync(string? token, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 100)
        {
            return null;
        }

        var hash = Hash(token);
        var invitation = await db.Invitations.FirstOrDefaultAsync(i => i.TokenHash == hash, ct).ConfigureAwait(false);
        return invitation is { UsedAt: null } && invitation.ExpiresAt > time.GetUtcNow() ? invitation : null;
    }

    /// <summary>Marks the invitation as used; false when it was no longer open.</summary>
    public async Task<bool> RedeemAsync(string token, CancellationToken ct = default)
    {
        var invitation = await FindOpenAsync(token, ct).ConfigureAwait(false);
        if (invitation is null)
        {
            return false;
        }

        invitation.UsedAt = time.GetUtcNow();
        _ = await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return true;
    }

    /// <summary>Open invitations, newest first (for the settings page).</summary>
    public async Task<IReadOnlyList<Invitation>> OpenAsync(CancellationToken ct = default)
    {
        var now = time.GetUtcNow();
        var all = await db.Invitations.Where(i => i.UsedAt == null).ToListAsync(ct).ConfigureAwait(false);
        return [.. all.Where(i => i.ExpiresAt > now).OrderByDescending(i => i.CreatedAt)];
    }

    /// <summary>Withdraws an open invitation.</summary>
    public async Task RevokeAsync(int id, CancellationToken ct = default)
    {
        var invitation = await db.Invitations.FindAsync([id], ct).ConfigureAwait(false);
        if (invitation is not null)
        {
            _ = db.Invitations.Remove(invitation);
            _ = await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
    }

    internal static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
