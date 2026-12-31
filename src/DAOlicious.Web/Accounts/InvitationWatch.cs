using DAOlicious.Web.Household;
using Microsoft.AspNetCore.Identity;

namespace DAOlicious.Web.Accounts;

/// <summary>An invitation just made and its link, for the one page view that shows it.</summary>
/// <param name="Invitation">The open invitation.</param>
/// <param name="Link">The whole link with the secret token.</param>
public sealed record NewInvitation(Invitation Invitation, string Link)
{
    /// <summary>The link the last form post of this <paramref name="kind"/> left for this page view, or null.</summary>
    public static NewInvitation? Take(HttpContext context, AccountStore accounts, string kind)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(accounts);
        return OneTimeSecret.Take(context, kind, AccountEndpoints.SettingsPath) is { } token && accounts.FindInvitation(token) is { } invitation
            ? new(invitation, $"{AccountEndpoints.Origin(context.Request)}{AccountEndpoints.InvitationPath}/{token}")
            : null;
    }
}

/// <summary>
/// Tells the phone that shows an invitation's code whether somebody came in through it. A used
/// invitation is deleted, so the last used ones are remembered here: in memory only, since the
/// answer matters just while the code is on a screen.
/// </summary>
public sealed class InvitationWatch
{
    /// <summary>The link still works.</summary>
    public const string Open = "open";

    /// <summary>Somebody came in through it.</summary>
    public const string Used = "in";

    /// <summary>Ended, expired or unknown.</summary>
    public const string Gone = "gone";

    private const int Remembered = 100;

    private readonly Lock _gate = new();
    private readonly Queue<Invitation> _used = new();

    /// <summary>Remembers that somebody came in through <paramref name="invitation"/>.</summary>
    public void Add(Invitation invitation)
    {
        ArgumentNullException.ThrowIfNull(invitation);
        lock (_gate)
        {
            _used.Enqueue(invitation);
            if (_used.Count > Remembered)
            {
                _ = _used.Dequeue();
            }
        }
    }

    /// <summary>
    /// What became of an invitation, as far as <paramref name="me"/> may know: one of another
    /// household looks like one that never was.
    /// </summary>
    public string StateOf(string id, Account me, AccountStore accounts)
    {
        ArgumentNullException.ThrowIfNull(accounts);
        bool Mine(Invitation invitation)
        {
            return invitation.Id == id && HouseholdInvites.BelongsTo(invitation, me);
        }

        if (accounts.OpenInvitations().Any(Mine))
        {
            return Open;
        }

        lock (_gate)
        {
            return _used.Any(Mine) ? Used : Gone;
        }
    }

    /// <summary>Address that answers with the state of <paramref name="invitation"/>.</summary>
    internal static string PathOf(Invitation invitation) => $"/account/invite-state/{invitation.Id}";

    /// <summary>Maps the route; it names the invitation by its id, never by the secret of the link.</summary>
    internal static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/account/invite-state/{id}", (string id, HttpContext ctx, AccountStore store, InvitationWatch watch, UserManager<Account> users) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";
            return AccessEndpoints.Me(ctx, store, users) is { } me ? Results.Text(watch.StateOf(id, me, store)) : Results.Forbid();
        });
}
