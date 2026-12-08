using DAOlicious.Data;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping;

/// <summary>The household's walking order through one market: department keys, first walked first.</summary>
/// <param name="MarketId">OSM id of the market ("node/123").</param>
/// <param name="Departments">Department keys (<see cref="ShoppingDepartments"/>) in the household's order.</param>
public sealed record MarketWalkOrder(string MarketId, IReadOnlyList<string> Departments);

/// <summary>
/// "Our walking order" per market in <c>market-walk-orders.json</c>, next to the market notes
/// (also in the backup): what the household knows about a store, shared by everyone. There is
/// no order per chain: we have no source for it and a guessed one would mislead. Like the notes,
/// an order stays when a market stops being a favourite. Runtime path: file reads and writes only.
/// <paramref name="gate"/> is the household's lock (ADR 0027); without one the store locks on its own.
/// </summary>
public sealed class MarketWalkOrderStore(string filePath, Lock? gate = null)
{
    /// <summary>File name next to the profiles (also in the backup).</summary>
    public const string FileName = "market-walk-orders.json";

    private readonly Lock _gate = gate ?? new();
    private readonly JsonListFile<MarketWalkOrder> _file = new(filePath);

    /// <summary>Path of the JSON file.</summary>
    public string FilePath => _file.FilePath;

    /// <summary>The household's order for a market, made whole; null when it walks the default order.</summary>
    public IReadOnlyList<string>? For(string? marketId)
    {
        if (string.IsNullOrWhiteSpace(marketId))
        {
            return null;
        }

        lock (_gate)
        {
            var stored = Load().FirstOrDefault(o => o.MarketId == marketId);
            return stored is null || ShoppingDepartments.IsDefault(stored.Departments)
                ? null
                : ShoppingDepartments.Complete(stored.Departments);
        }
    }

    /// <summary>
    /// Moves a department one place up or down in the market's order. Back at the default order
    /// the entry is removed, so later changes to the default reach this market again.
    /// </summary>
    public void Move(string? marketId, string? department, bool up)
    {
        if (string.IsNullOrWhiteSpace(marketId))
        {
            return;
        }

        lock (_gate)
        {
            var all = Load();
            var current = all.FirstOrDefault(o => o.MarketId == marketId)?.Departments;
            var next = ShoppingDepartments.Move(current, department, up);
            Save(all, marketId, next);
        }
    }

    /// <summary>Back to the default order for a market.</summary>
    public void Reset(string? marketId)
    {
        if (string.IsNullOrWhiteSpace(marketId))
        {
            return;
        }

        lock (_gate)
        {
            Save(Load(), marketId, ShoppingDepartments.Order);
        }
    }

    private void Save(List<MarketWalkOrder> all, string marketId, IReadOnlyList<string> order)
    {
        var removed = all.RemoveAll(o => o.MarketId == marketId) > 0;
        if (!ShoppingDepartments.IsDefault(order))
        {
            all.Add(new MarketWalkOrder(marketId, [.. order]));
        }
        else if (!removed)
        {
            return;
        }

        _file.Save(all);
    }

    private List<MarketWalkOrder> Load() =>
        [.. _file.Load(o => o is { MarketId.Length: > 0, Departments.Count: > 0 }) ?? []];
}
