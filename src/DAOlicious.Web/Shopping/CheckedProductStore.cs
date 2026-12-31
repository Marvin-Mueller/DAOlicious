using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping;

/// <summary>A barcode the household checked.</summary>
/// <param name="Barcode">Normalised barcode (<see cref="Gtin.Normalise"/>).</param>
/// <param name="At">When it was checked last.</param>
public sealed record CheckedProduct(string Barcode, DateTimeOffset At);

/// <summary>
/// The barcodes the household checked last, in <c>checked-products.json</c> in the household folder
/// (ADR 0027; also in the backup). Only the number and the time: name, list and answer always come
/// from the stored product and today's party, so an old answer is never shown again.
/// Runtime path: file reads and writes only.
/// </summary>
public sealed class CheckedProductStore(HouseholdFolder household)
{
    /// <summary>File name in the household folder.</summary>
    public const string FileName = "checked-products.json";

    /// <summary>
    /// Most barcodes kept; the oldest go first. More than the sheet shows, because barcodes that
    /// nobody knows are kept too: they get a product once their lookup or label photo is done.
    /// </summary>
    public const int MaxItems = 30;

    private readonly Lock _gate = household.Gate;
    private readonly JsonListFile<CheckedProduct> _file = household.ListFile<CheckedProduct>(FileName);

    /// <summary>Path of the JSON file.</summary>
    public string FilePath => _file.FilePath;

    /// <summary>The checked barcodes, newest first.</summary>
    public IReadOnlyList<string> Newest()
    {
        lock (_gate)
        {
            return [.. Load().OrderByDescending(p => p.At).Select(p => p.Barcode)];
        }
    }

    /// <summary>The barcodes checked at or after <paramref name="from"/>.</summary>
    public IReadOnlyList<string> Since(DateTimeOffset from)
    {
        lock (_gate)
        {
            return [.. Load().Where(p => p.At >= from).Select(p => p.Barcode)];
        }
    }

    /// <summary>Remembers a check; a barcode checked before moves to the front. Anything but a barcode is ignored.</summary>
    public void Remember(string? barcode, DateTimeOffset at)
    {
        if (Gtin.Normalise(barcode) is not { } code)
        {
            return;
        }

        lock (_gate)
        {
            _file.Save([.. Load()
                .Where(p => p.Barcode != code)
                .Append(new CheckedProduct(code, at))
                .OrderByDescending(p => p.At)
                .Take(MaxItems)]);
        }
    }

    /// <summary>Filters again after Save: JsonListFile returns the saved items from its cache unfiltered.</summary>
    private List<CheckedProduct> Load() => [.. (_file.Load(IsValid) ?? []).Where(IsValid)];

    private static bool IsValid(CheckedProduct p) => p is { Barcode.Length: > 0 };
}
