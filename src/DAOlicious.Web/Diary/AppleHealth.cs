using System.Globalization;
using System.Text.Json;
using DAOlicious.Domain;

namespace DAOlicious.Web.Diary;

/// <summary>
/// Hands one logged meal to Apple Health (wish 12h, ADR 0031): a web app cannot write to
/// HealthKit, a one-time iOS Shortcut can. The diary opens the Shortcut by URL with the eaten
/// serving as JSON text; the Shortcut logs each value as a health sample. Nothing leaves the
/// phone through our server, and there is no token or account.
/// </summary>
public static class AppleHealth
{
    /// <summary>Name the person gives the Shortcut (help page, "Add meals to Apple Health"); the same in every language.</summary>
    public const string ShortcutName = "DAOlicious Health";

    /// <summary>Help anchor with the set-up steps.</summary>
    public const string HelpHref = "/hilfe#health";

    /// <summary>Keys of the JSON, in the order the help page lists them for the Shortcut's set-up.</summary>
    public static readonly string[] Keys =
        ["energy_kcal", "protein_g", "carbohydrate_g", "fat_g", "saturates_g", "sugars_g", "fibre_g", "sodium_mg", "date", "name"];

    /// <summary>Milligrams of sodium per gram of salt (salt = sodium × 2.5, EU Regulation 1169/2011, Annex I).</summary>
    public const decimal SodiumMgPerGramSalt = 400m;

    /// <summary>The meal as JSON for the Shortcut; null for complaints, phases and meals without values.</summary>
    public static string? Json(DiaryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry is not { Kind: DiaryKind.Meal, Nutrition: { } eaten })
        {
            return null;
        }

        var v = eaten.Values;
        // Keys in English and fixed: the Shortcut reads them by name in every language.
        var sample = new Dictionary<string, object>
        {
            ["date"] = entry.At.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture),
            ["name"] = entry.Title ?? "",
            ["energy_kcal"] = Math.Round(v.EnergyKcal, 0, MidpointRounding.AwayFromZero),
            ["fat_g"] = Grams(v.Fat),
            ["saturates_g"] = Grams(v.Saturates),
            ["carbohydrate_g"] = Grams(v.Carbohydrate),
            ["sugars_g"] = Grams(v.Sugars),
            ["fibre_g"] = Grams(v.Fibre),
            ["protein_g"] = Grams(v.Protein),
            ["sodium_mg"] = Math.Round(v.Salt * SodiumMgPerGramSalt, 0, MidpointRounding.AwayFromZero),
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

    private static decimal Grams(decimal value) => Math.Round(value, 1, MidpointRounding.AwayFromZero);
}
