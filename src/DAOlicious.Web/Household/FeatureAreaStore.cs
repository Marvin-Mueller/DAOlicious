using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Household;

/// <summary>
/// The household's switched-off areas in <c>feature-areas.json</c> in its folder (ADR 0078):
/// one record, read by the tab bar, the pages and the news on every request (cached by
/// <see cref="JsonListFile{T}"/>). A missing or empty file means every area is on.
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

    /// <summary>Stores a choice.</summary>
    public void Save(FeatureAreaChoice choice)
    {
        ArgumentNullException.ThrowIfNull(choice);
        lock (_gate)
        {
            _file.Save([choice with { Off = [.. choice.Off], Chosen = true }]);
        }
    }

    private FeatureAreaChoice Current() =>
        _file.Load(c => c is not null)?.FirstOrDefault() is { } stored
            ? stored with { Off = stored.Off ?? [] }
            : FeatureAreaChoice.AllOn;
}
