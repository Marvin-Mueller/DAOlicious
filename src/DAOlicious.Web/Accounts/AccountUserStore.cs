using Microsoft.AspNetCore.Identity;

namespace DAOlicious.Web.Accounts;

/// <summary>
/// Connects ASP.NET Core Identity to <see cref="AccountStore"/> (ADR 0015): users, passkeys
/// and security stamps. Identity brings the WebAuthn checks, cookies and stamp validation;
/// this class only persists. No passwords, no e-mail, no roles.
/// </summary>
public sealed class AccountUserStore(AccountStore store) :
    IUserPasskeyStore<Account>,
    IUserSecurityStampStore<Account>
{
    /// <inheritdoc />
    public Task<string> GetUserIdAsync(Account user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Task.FromResult(user.Id);
    }

    /// <inheritdoc />
    public Task<string?> GetUserNameAsync(Account user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Task.FromResult<string?>(user.Name);
    }

    /// <inheritdoc />
    public Task SetUserNameAsync(Account user, string? userName, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        user.Name = userName ?? string.Empty;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<string?> GetNormalizedUserNameAsync(Account user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Task.FromResult<string?>(user.Id);
    }

    /// <inheritdoc />
    public Task SetNormalizedUserNameAsync(Account user, string? normalizedName, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    /// <inheritdoc />
    public Task<IdentityResult> CreateAsync(Account user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (store.Find(user.Id) is not null)
        {
            return Task.FromResult(IdentityResult.Failed(new IdentityError { Code = "DuplicateId" }));
        }

        store.Save(user);
        return Task.FromResult(IdentityResult.Success);
    }

    /// <inheritdoc />
    public Task<IdentityResult> UpdateAsync(Account user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (store.Find(user.Id) is null)
        {
            // Removed meanwhile (another device revoked it): do not bring it back.
            return Task.FromResult(IdentityResult.Failed(new IdentityError { Code = "Missing" }));
        }

        store.Save(user);
        return Task.FromResult(IdentityResult.Success);
    }

    /// <inheritdoc />
    public Task<IdentityResult> DeleteAsync(Account user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        _ = store.Delete(user.Id);
        return Task.FromResult(IdentityResult.Success);
    }

    /// <inheritdoc />
    public Task<Account?> FindByIdAsync(string userId, CancellationToken cancellationToken) =>
        Task.FromResult(store.Find(userId));

    /// <inheritdoc />
    public Task<Account?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken) =>
        Task.FromResult(store.Find(normalizedUserName));

    /// <inheritdoc />
    public Task AddOrUpdatePasskeyAsync(Account user, UserPasskeyInfo passkey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(passkey);
        var stored = ToStored(passkey);
        var index = user.Passkeys.ToList().FindIndex(p => p.CredentialId == stored.CredentialId);
        user.Passkeys = index < 0
            ? [.. user.Passkeys, stored]
            : [.. user.Passkeys.Select((p, i) => i == index ? stored : p)];
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<IList<UserPasskeyInfo>> GetPasskeysAsync(Account user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Task.FromResult<IList<UserPasskeyInfo>>([.. user.Passkeys.Select(ToInfo)]);
    }

    /// <inheritdoc />
    public Task<Account?> FindByPasskeyIdAsync(byte[] credentialId, CancellationToken cancellationToken) =>
        Task.FromResult(store.FindByPasskey(AccountStore.EncodeId(credentialId)));

    /// <inheritdoc />
    public Task<UserPasskeyInfo?> FindPasskeyAsync(Account user, byte[] credentialId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var id = AccountStore.EncodeId(credentialId);
        var found = user.Passkeys.FirstOrDefault(p => p.CredentialId == id);
        return Task.FromResult(found is null ? null : ToInfo(found));
    }

    /// <inheritdoc />
    public Task RemovePasskeyAsync(Account user, byte[] credentialId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var id = AccountStore.EncodeId(credentialId);
        user.Passkeys = [.. user.Passkeys.Where(p => p.CredentialId != id)];
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task SetSecurityStampAsync(Account user, string stamp, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        user.SecurityStamp = stamp;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<string?> GetSecurityStampAsync(Account user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Task.FromResult<string?>(user.SecurityStamp);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        // Nothing to release: the store is a singleton.
    }

    private static StoredPasskey ToStored(UserPasskeyInfo p) => new(
        AccountStore.EncodeId(p.CredentialId),
        AccountStore.EncodeId(p.PublicKey),
        p.CreatedAt,
        p.SignCount,
        p.Transports,
        p.IsUserVerified,
        p.IsBackupEligible,
        p.IsBackedUp,
        AccountStore.EncodeId(p.AttestationObject),
        AccountStore.EncodeId(p.ClientDataJson),
        p.Name);

    private static UserPasskeyInfo ToInfo(StoredPasskey p) => new(
        AccountStore.DecodeId(p.CredentialId),
        AccountStore.DecodeId(p.PublicKey),
        p.CreatedAt,
        p.SignCount,
        p.Transports is null ? null : [.. p.Transports],
        p.IsUserVerified,
        p.IsBackupEligible,
        p.IsBackedUp,
        AccountStore.DecodeId(p.AttestationObject),
        AccountStore.DecodeId(p.ClientDataJson))
    {
        Name = p.Name,
    };
}
