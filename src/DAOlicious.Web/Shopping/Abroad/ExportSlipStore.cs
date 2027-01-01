using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping.Abroad;

/// <summary>
/// The export slip of one receipt from abroad: stamped at customs on the way home, redeemed at the
/// same shop on the next visit. Only taps say how far it is, customs cannot be asked.
/// </summary>
/// <param name="Id">Id of the slip.</param>
/// <param name="MarketId">The shop that pays the VAT back.</param>
/// <param name="Market">Its name when the slip was made.</param>
/// <param name="Country">Country of the shop (ISO code), names the rule.</param>
/// <param name="Day">Day of the purchase.</param>
/// <param name="Amount">Total of the receipt, with VAT.</param>
/// <param name="StampedAt">When it was marked as stamped.</param>
/// <param name="RedeemedAt">When it was marked as redeemed.</param>
public sealed record ExportSlip(
    string Id, string MarketId, string Market, string Country, DateOnly Day, decimal Amount,
    DateTimeOffset? StampedAt = null, DateTimeOffset? RedeemedAt = null)
{
    /// <summary>Stamped, and the money is still at the shop.</summary>
    public bool Waits => StampedAt is not null && RedeemedAt is null;

    /// <summary>
    /// The slip a receipt earns, or null: the shop is at home or in a country without a rule, or the
    /// receipt is not above the limit.
    /// </summary>
    public static ExportSlip? Of(Market? shop, DateOnly day, decimal total, string? home) =>
        shop is not null && MarketCountry.Of(shop) is { } country && country != home
            && RuleOf(country, home) is { } rule && rule.Holds(day) && total > rule.Over
            ? new ExportSlip(StoreText.NewId(), shop.Id, shop.Name, country, day, total)
            : null;

    /// <summary>The rule for shops of a country, for a household that lives in <paramref name="home"/>.</summary>
    public static ExportSlipRule? RuleOf(string country, string? home) =>
        home is not null && BorderRules.Default.Homes.TryGetValue(home, out var rules) ? rules.Slips.GetValueOrDefault(country) : null;
}

/// <summary>
/// The household's export slips in <c>export-slips.json</c>. Changes run under the household's gate
/// (ADR 0027); the history can take back what a receipt did to them.
/// </summary>
public sealed class ExportSlipStore(HouseholdFolder household)
{
    /// <summary>File name in the household's folder (in <c>DataFiles</c>, so backup and export carry it).</summary>
    public const string FileName = "export-slips.json";

    /// <summary>Most slips kept; the oldest go first.</summary>
    public const int MaxItems = 200;

    private readonly Lock _gate = household.Gate;
    private readonly JsonListFile<ExportSlip> _file = household.ListFile<ExportSlip>(FileName);

    /// <summary>Every slip, the newest purchase first.</summary>
    public IReadOnlyList<ExportSlip> All()
    {
        lock (_gate)
        {
            return Load();
        }
    }

    /// <summary>Adds a slip unless the same receipt already has one.</summary>
    /// <returns>The slip of that receipt.</returns>
    public ExportSlip Add(ExportSlip slip)
    {
        ArgumentNullException.ThrowIfNull(slip);
        lock (_gate)
        {
            var all = Load();
            if (all.FirstOrDefault(s => s.MarketId == slip.MarketId && s.Day == slip.Day && s.Amount == slip.Amount) is { } known)
            {
                return known;
            }

            Save([slip, .. all]);
            return slip;
        }
    }

    /// <summary>Marks a slip as stamped, or takes that back together with "redeemed".</summary>
    public void Stamp(string? id, bool stamped, DateTimeOffset at) =>
        Change(s => s.Id == id, s => stamped ? s with { StampedAt = s.StampedAt ?? at } : s with { StampedAt = null, RedeemedAt = null });

    /// <summary>Marks slips of one shop from before a day as redeemed; what is redeemed was stamped.</summary>
    public void Redeem(string marketId, IReadOnlyCollection<string> ids, DateOnly before, DateTimeOffset at) =>
        Change(s => s.MarketId == marketId && s.Day < before && s.RedeemedAt is null && ids.Contains(s.Id), s => s with { StampedAt = s.StampedAt ?? at, RedeemedAt = at });

    /// <summary>Marks one slip as redeemed, or takes that back.</summary>
    public void Redeem(string? id, bool redeemed, DateTimeOffset at) =>
        Change(s => s.Id == id, s => redeemed ? s with { StampedAt = s.StampedAt ?? at, RedeemedAt = s.RedeemedAt ?? at } : s with { RedeemedAt = null });

    /// <summary>Removes a slip: the shop gave none.</summary>
    public void Remove(string? id)
    {
        lock (_gate)
        {
            _file.Save([.. Load().Where(s => s.Id != id)]);
        }
    }

    /// <summary>The rows for the history: undoing a receipt takes its slip along, whatever was tapped on it since.</summary>
    internal History.IHistoryRows HistoryRows => new History.HistoryRows<ExportSlip>(
        "slips", _gate, Load, s => s.Id, Save,
        same: (a, b) => a with { StampedAt = b.StampedAt, RedeemedAt = b.RedeemedAt } == b);

    private void Change(Func<ExportSlip, bool> which, Func<ExportSlip, ExportSlip> how)
    {
        lock (_gate)
        {
            var all = Load();
            if (all.Exists(s => which(s)))
            {
                Save([.. all.Select(s => which(s) ? how(s) : s)]);
            }
        }
    }

    private void Save(IReadOnlyList<ExportSlip> slips) => _file.Save([.. slips.OrderByDescending(s => s.Day).Take(MaxItems)]);

    private List<ExportSlip> Load() =>
        [.. _file.Load(s => s is { Id.Length: > 0, MarketId.Length: > 0, Market: not null, Country: not null, Amount: > 0 }) ?? []];
}
