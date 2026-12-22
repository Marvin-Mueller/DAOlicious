#if MACCATALYST
using DAOlicious.App.Core;
using DAOlicious.Data;

namespace DAOlicious.App.Health;

/// <summary>A Mac keeps no health data of its own.</summary>
internal sealed class HealthStore : IHealthStore
{
    /// <inheritdoc/>
    public HealthApp App => HealthApp.None;

    /// <inheritdoc/>
    public Task<(HealthWrite Answer, IReadOnlyList<string> Values)> AskAsync() =>
        Task.FromResult<(HealthWrite, IReadOnlyList<string>)>((HealthWrite.Failed, []));

    /// <inheritdoc/>
    public Task<HealthWrite> WriteAsync(HealthMeal meal, IReadOnlyList<string> values) => Task.FromResult(HealthWrite.Failed);

    /// <inheritdoc/>
    public Task<HealthWrite> RemoveAsync(string entryId, IReadOnlyList<string> values) => Task.FromResult(HealthWrite.Failed);
}
#endif
