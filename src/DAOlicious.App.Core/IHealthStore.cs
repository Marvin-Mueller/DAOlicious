using DAOlicious.Data;

namespace DAOlicious.App.Core;

/// <summary>The phone's health app. The app only writes there and never reads what is in it.</summary>
public interface IHealthStore
{
    /// <summary>Which one this device has.</summary>
    HealthApp App { get; }

    /// <summary>
    /// Writes a meal's values, asking for permission the first time. Writing the same entry again
    /// replaces it, so a meal never counts twice.
    /// </summary>
    /// <param name="meal">The meal.</param>
    Task<HealthWrite> WriteAsync(HealthMeal meal);

    /// <summary>Takes out what was written for a diary entry; done too when nothing is there any more. Never asks for permission.</summary>
    /// <param name="entryId">The diary entry.</param>
    Task<HealthWrite> RemoveAsync(string entryId);
}
