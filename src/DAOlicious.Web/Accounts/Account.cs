namespace DAOlicious.Web.Accounts;

/// <summary>
/// A person's sign-in account (ADR 0015). Accounts share the household's data; the account
/// only says who is signed in. There is no password: an account signs in with its passkeys.
/// Mutable because ASP.NET Core Identity changes users through its store; the store hands
/// out copies, so a change only counts once it is saved.
/// </summary>
public sealed class Account
{
    /// <summary>Stable id (a GUID), also the WebAuthn user handle.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Display name, chosen when the account is created.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Changes when access must end (passkey removed, account removed): signs out every device.</summary>
    public string SecurityStamp { get; set; } = string.Empty;

    /// <summary>When the account was created.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>The account's passkeys, one per device or password manager.</summary>
    public IReadOnlyList<StoredPasskey> Passkeys { get; set; } = [];

    /// <summary>The person in <c>profiles.json</c> this account is ("that's me"), or null.</summary>
    public string? ProfileId { get; set; }

    /// <summary>SHA-256 (hex) of the personal token for the browser extension, or null.</summary>
    public string? ApiTokenHash { get; set; }

    /// <summary>When the extension token was created.</summary>
    public DateTimeOffset? ApiTokenCreatedAt { get; set; }

    /// <summary>
    /// The share key for the iPhone image Shortcut (ADR 0081), or null: its SHA-256 hash, when
    /// it was created and the account's security stamp at that time (a new stamp ends it).
    /// </summary>
    public ShareKey? ShareKey { get; set; }

    /// <summary>
    /// The share key only while it still works: null when there is none or the security stamp
    /// changed since it was made (passkey removed), so the UI never shows a dead key as active.
    /// </summary>
    public ShareKey? LiveShareKey =>
        ShareKey is { } key && string.Equals(key.Stamp, SecurityStamp, StringComparison.Ordinal) ? key : null;

    /// <summary>Apps signed in with this account, one token each (wish 18b, ADR 0037).</summary>
    public IReadOnlyList<AppDevice> Devices { get; set; } = [];

    /// <summary>
    /// The household this account belongs to (ADR 0036); null is household one
    /// (<see cref="Household.HouseholdRegistry.HomeId"/>), so existing accounts stay where they are.
    /// </summary>
    public string? HouseholdId { get; set; }

    /// <summary>
    /// Counts saved changes to name, passkeys and stamp. A change made from an older copy is
    /// refused, so two devices signing in at once never undo each other's passkey update.
    /// </summary>
    public int Version { get; set; }

    /// <summary>Only for creating: the account may only be created while there is none (first account).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool OnlyAsFirst { get; set; }

    /// <summary>An independent copy (the store never hands out its own instances).</summary>
    public Account Copy() => new()
    {
        Id = Id,
        Name = Name,
        SecurityStamp = SecurityStamp,
        CreatedAt = CreatedAt,
        Passkeys = [.. Passkeys],
        ProfileId = ProfileId,
        ApiTokenHash = ApiTokenHash,
        ApiTokenCreatedAt = ApiTokenCreatedAt,
        ShareKey = ShareKey,
        HouseholdId = HouseholdId,
        Devices = [.. Devices],
        Version = Version,
    };
}

/// <summary>
/// A passkey as stored in <c>accounts.json</c>. Holds only public data (credential id and
/// public key): a copy of the file lets nobody sign in. Byte values are Base64url.
/// </summary>
/// <param name="CredentialId">The authenticator's credential id.</param>
/// <param name="PublicKey">The credential's public key (COSE).</param>
/// <param name="CreatedAt">When the passkey was added.</param>
/// <param name="SignCount">Signature counter, guards against cloned authenticators.</param>
/// <param name="Transports">How the browser reaches the authenticator (internal, hybrid, usb, …).</param>
/// <param name="IsUserVerified">Whether the user was verified (biometrics or device PIN).</param>
/// <param name="IsBackupEligible">Whether the passkey can sync (iCloud Keychain, Google Password Manager).</param>
/// <param name="IsBackedUp">Whether the passkey is synced right now.</param>
/// <param name="AttestationObject">Attestation object from registration.</param>
/// <param name="ClientDataJson">Client data from registration.</param>
/// <param name="Name">Device name shown in the settings ("iPhone", "Mac").</param>
public sealed record StoredPasskey(
    string CredentialId,
    string PublicKey,
    DateTimeOffset CreatedAt,
    uint SignCount,
    IReadOnlyList<string>? Transports,
    bool IsUserVerified,
    bool IsBackupEligible,
    bool IsBackedUp,
    string AttestationObject,
    string ClientDataJson,
    string? Name);

/// <summary>
/// A one-time link that lets someone in (ADR 0015): a new person creates an account, or an
/// existing account adds a device. Only the SHA-256 hash of the token is stored.
/// </summary>
/// <param name="Id">Short id to revoke the invitation.</param>
/// <param name="TokenHash">Hex SHA-256 of the secret token in the link.</param>
/// <param name="Name">Suggested name for the new account (may be empty).</param>
/// <param name="ForAccountId">Set when the link adds a device to this account instead of creating one.</param>
/// <param name="CreatedBy">Account id of the inviter, or <c>setup</c> for the machine command.</param>
/// <param name="CreatedAt">When the link was created.</param>
/// <param name="ExpiresAt">When the link stops working.</param>
/// <param name="ForProfileId">Person in the settings the new account becomes (invited from their page).</param>
/// <param name="HouseholdId">
/// The household the new account joins: the inviter's (ADR 0036, decision 4); null is household one.
/// </param>
/// <param name="NewHousehold">
/// Set when the link starts a new household (wish 17c, ADR 0036 decision 7): its name. The
/// household is created only when the passkey is saved, so an unused link leaves nothing behind.
/// </param>
public sealed record Invitation(
    string Id,
    string TokenHash,
    string Name,
    string? ForAccountId,
    string CreatedBy,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    string? ForProfileId = null,
    string? HouseholdId = null,
    string? NewHousehold = null)
{
    /// <summary>Whether the link starts a new household instead of joining one.</summary>
    public bool StartsHousehold => NewHousehold is not null;
}
