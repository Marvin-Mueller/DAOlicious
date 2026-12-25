using System.Data.Common;
using DAOlicious.Data;
using DAOlicious.Web.Import;

namespace DAOlicious.Web.Operations;

/// <summary>
/// How the nightly search for new recipes went (ADR 0094), for <c>/ops/status</c>: nobody else would
/// notice a portal that turns the server away, because the card on the recipe list just stays hidden.
/// </summary>
/// <param name="LastRunAt">When the last search ended (or started, while it runs); null when none ran since the app started.</param>
/// <param name="State">Its state, or null.</param>
/// <param name="Result">What the ingest said, a text key first when it failed; null while it runs.</param>
/// <param name="Finds">Stored finds, whoever they suit.</param>
/// <param name="NewestFind">The day of the newest one, or null.</param>
public sealed record DiscoverStatus(DateTimeOffset? LastRunAt, string? State, string? Result, int Finds, DateOnly? NewestFind)
{
    /// <summary>Reads the queue and the stored finds; a file that cannot be read counts as no finds.</summary>
    public static DiscoverStatus Read(IImportJobScheduler jobs, IDiscoveries discoveries)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        ArgumentNullException.ThrowIfNull(discoveries);
        var last = jobs.Recent(int.MaxValue).FirstOrDefault(j => j.Kind == ImportJobKind.Discover);
        var result = last?.Outcome is { } outcome ? string.Join(' ', [outcome.Message.Key, .. outcome.Message.Args]) : null;
        var finds = FindsOf(discoveries);
        return new DiscoverStatus(
            last?.FinishedAt ?? last?.StartedAt, last?.State.ToString(), result, finds.Count, finds.Count == 0 ? null : finds[0].FoundOn);
    }

    private static IReadOnlyList<Discovery> FindsOf(IDiscoveries discoveries)
    {
        try
        {
            return discoveries.All();
        }
        catch (DbException)
        {
            return []; // healthDetail already names a database that cannot be read
        }
    }
}
