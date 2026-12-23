using System.Globalization;
using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Web.Diary;

/// <summary>
/// Hands one logged meal to Apple Health (ADR 0031): a web app cannot write to
/// HealthKit, a one-time iOS Shortcut can. The diary opens the Shortcut by URL with the eaten
/// serving as JSON text; the Shortcut logs each value as a health sample. Nothing leaves the
/// phone through our server, and there is no token or account. The native app needs no Shortcut
/// (<c>HealthLog</c> in DAOlicious.App.Core); both hand over the same <see cref="HealthMeal"/>.
/// </summary>
public static class AppleHealth
{
    /// <summary>Name the person gives the Shortcut (help page, "Add meals to Apple Health"); the same in every language.</summary>
    public const string ShortcutName = "DAOlicious Health";

    /// <summary>Help anchor with the set-up steps.</summary>
    public const string HelpHref = "/help#health";

    /// <summary>Keys of the JSON, in the order the help page lists them for the Shortcut's set-up.</summary>
    public static readonly string[] Keys =
        ["energy_kcal", "protein_g", "carbohydrate_g", "fat_g", "saturates_g", "sugars_g", "fibre_g", "sodium_mg", "date", "name"];

    /// <summary>The meal as JSON for the Shortcut; null for complaints, phases and meals without values.</summary>
    public static string? Json(DiaryEntry entry)
    {
        if (HealthMeal.Of(entry) is not { } meal)
        {
            return null;
        }

        // Keys in English and fixed: the Shortcut reads them by name in every language.
        var sample = new Dictionary<string, object>
        {
            ["date"] = meal.At.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture),
            ["name"] = meal.Name,
            ["energy_kcal"] = meal.EnergyKcal,
            ["fat_g"] = meal.Fat,
            ["saturates_g"] = meal.Saturates,
            ["carbohydrate_g"] = meal.Carbohydrate,
            ["sugars_g"] = meal.Sugars,
            ["fibre_g"] = meal.Fibre,
            ["protein_g"] = meal.Protein,
            ["sodium_mg"] = meal.SodiumMg,
        };
        return JsonSerializer.Serialize(sample);
    }

    /// <summary>The <c>shortcuts://</c> link that runs the Shortcut with the meal; null where <see cref="Json"/> is.</summary>
    public static string? ShortcutLink(DiaryEntry entry) =>
        Json(entry) is { } json
            ? $"shortcuts://run-shortcut?name={Uri.EscapeDataString(ShortcutName)}&input=text&text={Uri.EscapeDataString(json)}"
            : null;

    /// <summary>
    /// Whether the diary shown is the phone owner's, so its meals may go to their Health: the
    /// signed-in account's own person. Without a signed-in account (local runs, no accounts
    /// yet) there is no way to tell whose phone it is, so every diary counts as its own.
    /// </summary>
    /// <param name="linkedToMe">The shown person is the signed-in account's person.</param>
    /// <param name="signedIn">An account is signed in.</param>
    public static bool IsOwnDiary(bool linkedToMe, bool signedIn) => linkedToMe || !signedIn;
}
