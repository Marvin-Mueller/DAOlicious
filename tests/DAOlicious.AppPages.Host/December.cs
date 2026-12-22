using DAOlicious.Web.Recipes;

namespace DAOlicious.AppPages.Host;

/// <summary>A fixed month, so what a page says about the season does not change over the year.</summary>
internal sealed class December : ISeasonMonth
{
    /// <inheritdoc/>
    public int Current => 12;
}
