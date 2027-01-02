namespace DAOlicious.Web.Recipes;

/// <summary>What the household has said about its kitchen (docs/plans/kitchen-fit.md); everything else is not known.</summary>
/// <param name="Oven">How its oven heats; null = never said.</param>
public sealed record Kitchen(OvenMode? Oven = null)
{
    /// <summary>A kitchen nothing is known about: every step stays as written.</summary>
    public static Kitchen Unknown { get; } = new();
}

/// <summary>
/// A step as the household cooks it (docs/plans/kitchen-fit.md). Display only: the stored step stays, and
/// everything that reads the shown step (measures, timers, pictures) reads the result.
/// </summary>
public static class StepKitchen
{
    /// <summary>The step for this kitchen, and the oven temperatures in it that can be set another way.</summary>
    /// <param name="step">The step as stored.</param>
    /// <param name="kitchen">The household's kitchen; null = the recipe as written, with nothing to set.</param>
    public static (string Step, IReadOnlyList<OvenSetting> Oven) Apply(string step, Kitchen? kitchen) =>
        kitchen is null ? (step, []) : StepOven.Apply(step, kitchen.Oven);
}
