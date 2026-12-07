using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace DAOlicious.Web.Accounts;

/// <summary>
/// Identity store of the household's accounts in <c>accounts.db</c> next to <c>recipes.db</c>
/// (ADR 0015). Holds users, their passkeys and open invitations; the recipe DB stays the
/// ingest's business.
/// </summary>
public sealed class AccountsDbContext(DbContextOptions<AccountsDbContext> options)
    : IdentityDbContext<IdentityUser>(options)
{
    /// <summary>One-time invitation links (only their hashes).</summary>
    public DbSet<Invitation> Invitations => Set<Invitation>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        base.OnModelCreating(builder);
        _ = builder.Entity<Invitation>(e =>
        {
            _ = e.HasKey(i => i.Id);
            _ = e.HasIndex(i => i.TokenHash).IsUnique();
        });
    }
}

/// <summary>A one-time invitation: whoever opens the link may create one account.</summary>
public sealed class Invitation
{
    /// <summary>Row id.</summary>
    public int Id { get; set; }

    /// <summary>SHA-256 of the token in the link (hex); the token itself is never stored.</summary>
    public required string TokenHash { get; set; }

    /// <summary>When the link was created.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>After this moment the link no longer works.</summary>
    public DateTimeOffset ExpiresAt { get; set; }

    /// <summary>When an account was created with it (null while open).</summary>
    public DateTimeOffset? UsedAt { get; set; }

    /// <summary>Name of whoever created it (account name or "site password").</summary>
    public string CreatedBy { get; set; } = string.Empty;
}
