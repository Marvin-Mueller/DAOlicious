using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping.Abroad;

/// <summary>
/// The export slip of one receipt from abroad: stamped at customs on the way home, redeemed at the
/// same shop on the next visit. Taps and a scan of the paper say how far it is, customs cannot be asked.
/// </summary>
/// <param name="Id">Id of the slip.</param>
/// <param name="MarketId">The shop that pays the VAT back.</param>
/// <param name="Market">Its name when the slip was made.</param>
/// <param name="Country">Country of the shop (ISO code), names the rule.</param>
/// <param name="Day">Day of the purchase.</param>
/// <param name="Amount">Total of the receipt, with VAT.</param>
/// <param name="StampedAt">When it was marked as stamped.</param>
/// <param name="RedeemedAt">When it was marked as redeemed.</param>
/// <param name="Earns">False for a receipt without a slip (too low, or the shop gave none): it only counts towards what was bought that day.</param>
/// <param name="Time">Time of day printed on the receipt, when it was read.</param>
/// <param name="SavedAt">When the receipt was saved: what is ticked at the shop later is not on it. Null in older rows.</param>
/// <param name="Digital">In the customs app: nothing to stamp and nothing to take along.</param>
public sealed record ExportSlip(
    string Id, string MarketId, string Market, string Country, DateOnly Day, decimal Amount,
    DateTimeOffset? StampedAt = null, DateTimeOffset? RedeemedAt = null, bool Earns = true, string? Time = null, DateTimeOffset? SavedAt = null, bool Digital = false)
{
    /// <summary>Stamped or in the customs app, and the money is still at the shop.</summary>
    public bool Waits => (Digital || StampedAt is not null) && RedeemedAt is null;

    /// <summary>
    /// What a receipt from abroad leaves behind, or null when the shop is at home or nobody knows. Above the
    /// limit of the shop's country it earns a slip.
    /// </summary>
    public static ExportSlip? Of(Market? shop, DateOnly day, decimal total, string? home) =>
        shop is not null && MarketCountry.Of(shop) is { } country && country != home
            && home is not null && BorderRules.Default.Homes.ContainsKey(home)
            ? new ExportSlip(StoreText.NewId(), shop.Id, shop.Name, country, day, total,
                Earns: RuleOf(country, home) is { } rule && rule.Holds(day) && total > rule.Over)
            : null;

    /// <summary>The rule for shops of a country, for a household that lives in <paramref name="home"/>.</summary>
    public static ExportSlipRule? RuleOf(string country, string? home) =>
        home is not null && BorderRules.Default.Homes.TryGetValue(home, out var rules) ? rules.Slips.GetValueOrDefault(country) : null;
}

/// <summary>
/// The household's export slips, and for a few days its other receipts from abroad, in <c>export-slips.json</c>. Changes run under the household's gate
/// (ADR 0027); the history can take back what a receipt did to them.
/// </summary>
public sealed class ExportSlipStore(HouseholdFolder household)
{
    /// <summary>File name in the household's folder (in <c>DataFiles</c>, so backup and export carry it).</summary>
    public const string FileName = "export-slips.json";

    /// <summary>Most slips kept; the oldest go first.</summary>
    public const int MaxItems = 200;

    /// <summary>So long a receipt without a slip stays; only the day of the purchase asks for it.</summary>
    private const int PlainDays = 2;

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

    /// <summary>
    /// Adds what a receipt leaves behind. The same receipt again (shop, day and printed time, or the same amount)
    /// keeps its row; a corrected total replaces the old one while the slip is not stamped.
    /// </summary>
    /// <param name="slip">What the receipt came to.</param>
    /// <param name="paper">The form itself was scanned: the slip exists, and not in the customs app.</param>
    /// <returns>The slip of that receipt.</returns>
    public ExportSlip Add(ExportSlip slip, bool paper = false)
    {
        ArgumentNullException.ThrowIfNull(slip);
        lock (_gate)
        {
            var all = Load();
            var sameDay = all.FindAll(s => s.MarketId == slip.MarketId && s.Day == slip.Day);
            // A stamped slip is settled: another amount in the same minute is a purchase split at the till.
            if ((sameDay.Find(s => s.Time is not null && s.Time == slip.Time && (s.Amount == slip.Amount || s.StampedAt is null))
                ?? sameDay.Find(s => (s.Time is null || slip.Time is null) && s.Amount == slip.Amount)) is { } known)
            {
                var read = known with
                {
                    Amount = slip.Amount,
                    Earns = known.Amount == slip.Amount && !paper ? known.Earns : slip.Earns,
                    Digital = known.Digital && !paper,
                    Time = known.Time ?? slip.Time,
                    SavedAt = slip.SavedAt ?? known.SavedAt, // what this reading ticked is on the receipt too
                };
                Save([.. all.Select(s => s.Id == known.Id ? read : s)]);
                return read;
            }

            // The way the last slip of this shop went.
            slip = slip with { Digital = !paper && slip.Earns && all.Find(s => s.MarketId == slip.MarketId && s.Earns) is { Digital: true } };
            Save([slip, .. all.Where(s => s.Earns || s.Day.AddDays(PlainDays) >= slip.Day)]);
            return slip;
        }
    }

    /// <summary>Marks a slip as stamped (so it is on paper), or takes that back together with "redeemed".</summary>
    public void Stamp(string? id, bool stamped, DateTimeOffset at) =>
        Change(s => s.Id == id, s => stamped ? s with { StampedAt = s.StampedAt ?? at, Digital = false } : s with { StampedAt = null, RedeemedAt = null });

    /// <summary>Marks a slip as one in the customs app, or as one on paper again.</summary>
    public void GoDigital(string? id, bool digital) =>
        Change(s => s.Id == id, s => s with { Digital = digital, StampedAt = null, RedeemedAt = null });

    /// <summary>Marks slips of one shop from before a day as redeemed; what is redeemed was stamped.</summary>
    public void Redeem(string marketId, IReadOnlyCollection<string> ids, DateOnly before, DateTimeOffset at) =>
        Change(s => s.MarketId == marketId && s.Day < before && s.RedeemedAt is null && ids.Contains(s.Id), s => s with { StampedAt = s.StampedAt ?? (s.Digital ? null : at), RedeemedAt = at });

    /// <summary>Marks one slip as redeemed, or takes that back.</summary>
    public void Redeem(string? id, bool redeemed, DateTimeOffset at) =>
        Change(s => s.Id == id, s => redeemed ? s with { StampedAt = s.StampedAt ?? (s.Digital ? null : at), RedeemedAt = s.RedeemedAt ?? at } : s with { RedeemedAt = null });

    /// <summary>The shop gave no slip; what the receipt came to still counts that day.</summary>
    public void Remove(string? id) => Change(s => s.Id == id, s => s with { Earns = false });

    /// <summary>The rows for the history: undoing a receipt takes its slip along, whatever was tapped on it since.</summary>
    internal History.IHistoryRows HistoryRows => new History.HistoryRows<ExportSlip>(
        "slips", _gate, Load, s => s.Id, Save,
        same: (a, b) => a with { StampedAt = b.StampedAt, RedeemedAt = b.RedeemedAt, Earns = b.Earns, Time = b.Time, SavedAt = b.SavedAt, Digital = b.Digital } == b);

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
