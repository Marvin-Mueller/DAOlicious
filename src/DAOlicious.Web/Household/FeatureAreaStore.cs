using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Household;

/// <summary>
/// The household's switched-off areas in <c>feature-areas.json</c> in its folder (ADR 0078):
/// one record, read by the tab bar, the pages and the news on every request (cached by
/// <see cref="JsonListFile{T}"/>). A missing or empty file means every area is on,
/// unless the household is new: then the rest joins by and by (ADR 0099).
/// Switching an area off hides it; its data stays and comes back when it is switched on.
/// </summary>
public sealed class FeatureAreaStore(HouseholdFolder household)
{
    /// <summary>File name in the household's folder (in <c>DataFiles</c>, so backup and export carry it).</summary>
    public const string FileName = "feature-areas.json";

    private readonly Lock _gate = household.Gate;
    private readonly JsonListFile<FeatureAreaChoice> _file = household.ListFile<FeatureAreaChoice>(FileName);

    /// <summary>The current choice (every area on when nothing is stored).</summary>
    public FeatureAreaChoice Get()
    {
        lock (_gate)
        {
            return Current();
        }
    }

    /// <summary>True when the area shows for this household.</summary>
    public bool Shows(FeatureArea area) => Get().Shows(area);

    /// <summary>
    /// Whether the household has stored nothing yet, so it starts settling in (ADR 0099).
    /// Not set (tests, tools): every household is settled.
    /// </summary>
    public Func<bool> IsNew { get; init; } = () => false;

    /// <summary>What the household has done so far, read only while it settles in.</summary>
    public Func<SettlingTraces> Traces { get; init; } = () => SettlingTraces.None;

    /// <summary>The household's today.</summary>
    public Func<DateOnly> Today { get; init; } = () => default;

    /// <summary>
    /// Stores the switches. While the household settles in, an area switched on joins at once and
    /// one that still waits stays waiting instead of being switched off for good.
    /// </summary>
    public void Save(FeatureAreaChoice choice)
    {
        ArgumentNullException.ThrowIfNull(choice);
        lock (_gate)
        {
            var before = Current();
            if (before.Settling is not { } settling)
            {
                Write(choice with { Chosen = true, Settling = null });
                return;
            }

            var on = SettlingRule.All.Where(r => r.Area is { } area && choice.IsOn(area)).Select(r => r.Part);
            var after = settling.With(on, Today());
            Write(new(
                [.. choice.Off.Where(o => !(Enum.TryParse<FeatureArea>(o, out var area) && after.Waits(area)))],
                Chosen: true,
                after));
        }
    }

    /// <summary>Ends settling in: everything shows, except what the household switched off itself.</summary>
    public void ShowEverything()
    {
        lock (_gate)
        {
            Write(Current() with { Settling = null });
        }
    }

    /// <summary>Lets join what is due (<see cref="SettlingIn.Advance"/>); writes only when something changed.</summary>
    public void Advance()
    {
        lock (_gate)
        {
            if (Current() is { Settling: { } settling } choice)
            {
                var after = settling.Advance(Traces(), Today());
                if (after.Joined.Count != Stored()?.Settling?.Joined?.Count)
                {
                    Write(choice with { Settling = after });
                }
            }
        }
    }

    private void Write(FeatureAreaChoice choice) => _file.Save([choice with { Off = [.. choice.Off] }]);

    /// <summary>A household without a file is asked once whether it is new; "no" stays true for good.</summary>
    private bool _known;

    private FeatureAreaChoice Current()
    {
        if (Stored() is { } stored)
        {
            return stored with
            {
                Off = stored.Off ?? [],
                Settling = stored.Settling is { } settling ? WithUsed(settling with { Joined = settling.Joined ?? [] }) : null,
            };
        }

        _known = _known || !IsNew();
        return _known ? FeatureAreaChoice.AllOn : FeatureAreaChoice.AllOn with { Settling = new(Today(), []) };
    }

    private FeatureAreaChoice? Stored() => _file.Load(c => c is not null)?.FirstOrDefault();

    /// <summary>A part in use shows at once, also before the start page has noted it.</summary>
    private SettlingIn WithUsed(SettlingIn settling) =>
        SettlingRule.All.Any(r => settling.Waits(r.Part)) ? settling.With(Traces().Used, Today()) : settling;
}
