using DAOlicious.Data;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// The measures this device shows amounts and oven temperatures in (ADR 0080). The web app takes
/// them from the request's cookie, the native app from the device; the stored recipe stays metric.
/// </summary>
/// <param name="System">Metric or US.</param>
/// <param name="Names">The US unit words in the language shown.</param>
public sealed record DeviceMeasures(MeasureSystem System, UsUnitNames Names)
{
    /// <summary>The measures with the unit words of the language shown.</summary>
    /// <param name="t">Texts in the reader's language.</param>
    /// <param name="system">Metric or US.</param>
    public static DeviceMeasures For(Texts t, MeasureSystem system)
    {
        ArgumentNullException.ThrowIfNull(t);
        return new(system, new(t["Measures.Unit.Cup"], t["Measures.Unit.Cups"], t["Measures.Unit.Tbsp"], t["Measures.Unit.Tsp"],
            t["Measures.Unit.Oz"], t["Measures.Unit.Lb"]));
    }

    /// <summary>An amount with its unit ("200 g").</summary>
    /// <param name="amount">The amount as stored.</param>
    public string Amount(string amount) => Measures.Convert(amount, System, Names);

    /// <summary>A step with the amounts and temperatures it names.</summary>
    /// <param name="step">The step as stored.</param>
    public string Step(string step) => Measures.ConvertStep(step, System, Names);

    /// <summary>A step as the household's kitchen cooks it (docs/plans/kitchen-fit.md), with its oven temperatures to set.</summary>
    /// <param name="step">The step as stored.</param>
    /// <param name="kitchen">The household's kitchen; null = as written.</param>
    public (string Step, IReadOnlyList<OvenSetting> Oven) Step(string step, Kitchen? kitchen)
    {
        var (fitted, oven) = StepKitchen.Apply(step, kitchen);
        return (Step(fitted), [.. oven.Select(setting => setting.In(Step))]);
    }
}
