using System.Collections.Concurrent;
using System.Globalization;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Pwa;

/// <summary>
/// The instant actions a household has already stored, by the id the device gave each tap
/// (docs/plans/instant.md 53c). A device that lost the answer sends the same tap again from its
/// outbox; it must not run twice, or it would undo what someone else changed in between. Kept in
/// memory only: the actions carry explicit states, so after a restart a repeat stores the same state.
/// </summary>
public sealed class InstantReplays
{
    /// <summary>Ids remembered per household; the oldest go first.</summary>
    public const int Kept = 500;

    private readonly ConcurrentDictionary<string, Seen> _households = new(StringComparer.Ordinal);

    /// <summary>Whether a tap still has to run.</summary>
    public enum Claim
    {
        /// <summary>New: run it, then call <see cref="Finish"/>.</summary>
        Run = 0,

        /// <summary>Its first post is still running; the device asks again later.</summary>
        Running = 1,

        /// <summary>Already stored.</summary>
        Stored = 2,
    }

    /// <summary>Claims a tap for this request.</summary>
    public Claim Begin(string householdId, string actionId)
    {
        var seen = _households.GetOrAdd(householdId, _ => new Seen());
        lock (seen)
        {
            var stored = seen.Stored.Contains(actionId);
            return (stored, !stored && seen.Running.Add(actionId)) switch
            {
                (true, _) => Claim.Stored,
                (false, true) => Claim.Run,
                (false, false) => Claim.Running,
            };
        }
    }

    /// <summary>Ends a claimed tap; one that stored nothing may be sent again.</summary>
    public void Finish(string householdId, string actionId, bool stored)
    {
        var seen = _households.GetOrAdd(householdId, _ => new Seen());
        lock (seen)
        {
            _ = seen.Running.Remove(actionId);
            if (!stored || !seen.Stored.Add(actionId))
            {
                return;
            }

            seen.Order.Enqueue(actionId);
            if (seen.Order.Count > Kept)
            {
                _ = seen.Stored.Remove(seen.Order.Dequeue());
            }
        }
    }

    private sealed class Seen
    {
        public HashSet<string> Running { get; } = [with(StringComparer.Ordinal)];

        public HashSet<string> Stored { get; } = [with(StringComparer.Ordinal)];

        public Queue<string> Order { get; } = new();
    }
}

/// <summary>Request side of the device's outbox (<c>js/outbox.js</c>).</summary>
public static class InstantReplayMiddleware
{
    /// <summary>Request header with the id the device gave the tap; the same on every try.</summary>
    public const string IdHeader = "X-DAO-Action-Id";

    /// <summary>Request header with the milliseconds since the tap.</summary>
    public const string AgeHeader = "X-DAO-Action-Age";

    /// <summary>Older taps count as this old: a phone clock that was set wrong must not date an entry years back.</summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromDays(30);

    /// <summary>
    /// Answers an instant post the household already stored with <c>204</c> without running it
    /// again, and one whose first try still runs with <c>409</c>.
    /// </summary>
    public static IApplicationBuilder UseInstantReplays(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        var id = context.Request.Headers[IdHeader].ToString();
        if (!HttpMethods.IsPost(context.Request.Method) || !InstantResults.IsInstant(context.Request) || !StoreText.IsDeviceId(id))
        {
            await next(context).ConfigureAwait(false);
            return;
        }

        var replays = context.RequestServices.GetRequiredService<InstantReplays>();
        var household = context.RequestServices.CurrentHousehold().Id;
        var claim = replays.Begin(household, id);
        if (claim != InstantReplays.Claim.Run)
        {
            context.Response.StatusCode = claim == InstantReplays.Claim.Stored ? StatusCodes.Status204NoContent : StatusCodes.Status409Conflict;
            return;
        }

        var stored = false;
        try
        {
            await next(context).ConfigureAwait(false);
            stored = context.Response.StatusCode == StatusCodes.Status204NoContent;
        }
        finally
        {
            replays.Finish(household, id, stored);
        }
    });

    /// <summary>
    /// When the person tapped: <paramref name="now"/>, or earlier for a tap that waited in the
    /// outbox, so "tolerated on" names the evening it was tapped, not the day it was sent.
    /// </summary>
    public static DateTimeOffset TappedAt(HttpRequest request, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(request);
        return long.TryParse(request.Headers[AgeHeader], NumberStyles.None, CultureInfo.InvariantCulture, out var ms)
            ? now - TimeSpan.FromMilliseconds(Math.Min(ms, MaxAge.TotalMilliseconds))
            : now;
    }
}
