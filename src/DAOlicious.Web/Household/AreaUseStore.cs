using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Household;

/// <summary>
/// The household's use of its areas in <c>area-use.json</c>. Use is written at most once a day per
/// area, and never as a change that open pages would have to fetch; an answer is one.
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
            return Stored()?.AsOf(today) ?? new(today, []);
        }
    }

    /// <summary>Notes that somebody used the app, and this area when it was one.</summary>
    /// <param name="area">The area; null for any other page.</param>
    /// <param name="settling">What has joined a new household so far; null for any other.</param>
    /// <param name="today">The household's today.</param>
    public void Note(FeatureArea? area, SettlingIn? settling, DateOnly today) => Change(today, quiet: true, uses =>
    {
        var there = uses.There(today).With(settling);
        return area is { } used ? there.Used(used, today) : there;
    });

    /// <summary>Notes the day these areas were there for the first time.</summary>
    public void Join(IEnumerable<FeatureArea> areas, DateOnly today) =>
        Change(today, quiet: true, uses => areas.Aggregate(uses, (all, area) => all.Join(area, today)));

    /// <summary>Notes that the question was answered, so that it rests for the day.</summary>
    public void Answer(DateOnly today) => Change(today, quiet: false, uses => uses.Answer(today));

    /// <summary>Never suggests hiding the area again.</summary>
    public void Keep(FeatureArea area, DateOnly today) => Change(today, quiet: false, uses => uses.Keep(area));

    private void Change(DateOnly today, bool quiet, Func<AreaUses, AreaUses> change)
    {
        lock (_gate)
        {
            var before = Stored();
            var after = change(before?.AsOf(today) ?? new(today, []));
            if (!ReferenceEquals(before, after))
            {
                _file.Save([after], quiet);
            }
        }
    }

    private AreaUses? Stored() => _file.Load(u => u is { Areas: not null })?.FirstOrDefault();
}
