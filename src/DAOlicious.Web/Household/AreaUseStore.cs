using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Household;

/// <summary>
/// The household's use of its areas in <c>area-use.json</c>. Written at most once a day per area,
/// and never as a change that open pages would have to fetch.
/// </summary>
public sealed class AreaUseStore(HouseholdFolder household)
{
    /// <summary>File name in the household's folder (in <c>DataFiles</c>, so backup and export carry it).</summary>
    public const string FileName = "area-use.json";

    private readonly Lock _gate = household.Gate;
    private readonly JsonListFile<AreaUses> _file = household.ListFile<AreaUses>(FileName);

    /// <summary>What is known; from today on when nothing was noted yet.</summary>
    public AreaUses Get(DateOnly today)
    {
        lock (_gate)
        {
            return Stored() ?? new(today, []);
        }
    }

    /// <summary>Notes that somebody used the app, and this area when it was one.</summary>
    public void Note(FeatureArea? area, DateOnly today) => Change(today, uses => area is { } used ? uses.Used(used, today) : uses);

    /// <summary>Never suggests hiding the area again.</summary>
    public void Keep(FeatureArea area, DateOnly today) => Change(today, uses => uses.Keep(area));

    private void Change(DateOnly today, Func<AreaUses, AreaUses> change)
    {
        lock (_gate)
        {
            var before = Stored();
            var after = change(before ?? new(today, []));
            if (!ReferenceEquals(before, after))
            {
                _file.Save([after], quiet: true);
            }
        }
    }

    private AreaUses? Stored() => _file.Load(u => u is { Areas: not null })?.FirstOrDefault();
}
