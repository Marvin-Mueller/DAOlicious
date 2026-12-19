using DAOlicious.Web.Recipes;

namespace DAOlicious.App;

/// <summary>The month for the seasonal marks (ADR 0039): today on the device.</summary>
public sealed class DeviceSeasonMonth : ISeasonMonth
{
    /// <inheritdoc />
    public int Current => DateTime.Now.Month;
}
