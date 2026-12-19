namespace DAOlicious.Web.Recipes;

/// <summary>
/// The month the seasonal marks test (ADR 0039). The web app answers with today in the
/// household's time zone (<c>SeasonMonth</c>), the native app with the device's date.
/// </summary>
public interface ISeasonMonth
{
    /// <summary>The month to test, 1 to 12.</summary>
    int Current { get; }
}
