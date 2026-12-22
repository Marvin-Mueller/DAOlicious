using DAOlicious.Data;

namespace DAOlicious.App.Core;

/// <summary>The phone's health app. The app only writes there and never reads what is in it.</summary>
public interface IHealthStore
{
    /// <summary>Which one this device has.</summary>
    HealthApp App { get; }

    /// <summary>Asks for permission the first time, and says what the person allows.</summary>
    /// <returns>Done when something may be written, and the names of the values that may; none where one permission covers all.</returns>
    Task<(HealthWrite Answer, IReadOnlyList<string> Values)> AskAsync();

    /// <summary>Writes a meal. Writing the same entry again replaces it, so a meal never counts twice.</summary>
    /// <param name="meal">The meal.</param>
    /// <param name="values">Which of its values, as <see cref="AskAsync"/> named them.</param>
    Task<HealthWrite> WriteAsync(HealthMeal meal, IReadOnlyList<string> values);

    /// <summary>
    /// Takes out what was written for a diary entry; done too when nothing is there any more, but not
    /// while a value has to stay because the person no longer allows it. Never asks for permission.
    /// </summary>
    /// <param name="entryId">The diary entry.</param>
    /// <param name="values">The names of all values that were written for it.</param>
    Task<HealthWrite> RemoveAsync(string entryId, IReadOnlyList<string> values);
}
