using DAOlicious.Data;

namespace DAOlicious.Web.Tests;

/// <summary>Products in memory, for the scanner tests.</summary>
internal sealed class FakeProductQuery : IProductQuery
{
    private readonly Dictionary<string, ProductReadModel> _rows = [];

    public void Add(ProductReadModel product) => _rows[product.Barcode] = product;

    public ProductReadModel? Find(string barcode) => _rows.GetValueOrDefault(barcode);
}
