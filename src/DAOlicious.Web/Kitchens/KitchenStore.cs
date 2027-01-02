using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Kitchens;

/// <summary>
/// What the household has said about its kitchen, in <c>kitchen.json</c> in its folder
/// (docs/plans/kitchen-fit.md): one record. Nobody fills it in beforehand; a tap on a step writes it.
/// A missing file means nothing is known, so every recipe reads as written.
/// </summary>
public sealed class KitchenStore(HouseholdFolder household)
{
    /// <summary>File name in the household's folder (in <c>DataFiles</c>, so backup and export carry it).</summary>
    public const string FileName = "kitchen.json";

    private readonly Lock _gate = household.Gate;
    private readonly JsonListFile<Kitchen> _file = household.ListFile<Kitchen>(FileName);

    /// <summary>The household's kitchen as far as it is known.</summary>
    public Kitchen Get()
    {
        lock (_gate)
        {
            return _file.Load(k => k is not null)?.FirstOrDefault() ?? Kitchen.Unknown;
        }
    }

    /// <summary>Keeps how the oven heats; null forgets it.</summary>
    public void SetOven(OvenMode? oven)
    {
        lock (_gate)
        {
            var before = Get();
            if (before.Oven != oven)
            {
                _file.Save([before with { Oven = oven }]);
            }
        }
    }
}
