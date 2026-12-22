using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Web.Shopping;

/// <summary>Why the native app has no answer for a barcode.</summary>
public enum ProductScanProblem
{
    /// <summary>No connection.</summary>
    Offline = 0,

    /// <summary>The source of the products cannot be reached or did not answer in time.</summary>
    LookupFailed = 1,

    /// <summary>Too many new products within a minute.</summary>
    Busy = 2,

    /// <summary>The server speaks a newer contract; only an update of the app helps.</summary>
    AppTooOld = 3,

    /// <summary>DAOlicious's own server failed; trying later helps.</summary>
    ServerFailed = 4,
}

/// <summary>The product of a barcode, or why there is none.</summary>
/// <param name="Product">The stored product; "not found" is a product too (<see cref="ProductState.NotFound"/>).</param>
/// <param name="Problem">Why there is no product.</param>
public sealed record ProductScanResult(ProductReadModel? Product, ProductScanProblem? Problem = null);

/// <summary>What the camera read.</summary>
/// <param name="Code">The number; null when the person closed the camera.</param>
/// <param name="Refused">The person does not allow the camera.</param>
/// <param name="Failed">The camera did not start this time; another try may work.</param>
public sealed record ProductScanCode(string? Code, bool Refused = false, bool Failed = false);
