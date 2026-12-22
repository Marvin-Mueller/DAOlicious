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
    public Task<HealthWrite> WriteAsync(HealthMeal meal) => Task.FromResult(HealthWrite.Failed);

    /// <inheritdoc/>
    public Task<HealthWrite> RemoveAsync(string entryId) => Task.FromResult(HealthWrite.Failed);
}
#endif
