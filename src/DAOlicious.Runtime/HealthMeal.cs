using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>
/// The eaten serving of a logged meal as the health apps take it (ADR 0031): rounded, and with sodium
/// instead of salt. The same numbers go through the web app's Shortcut and the native app.
/// </summary>
/// <param name="EntryId">The diary entry.</param>
/// <param name="At">When it was eaten.</param>
/// <param name="Name">What was eaten.</param>
/// <param name="EnergyKcal">Energy in kilocalories.</param>
/// <param name="Protein">Protein in grams.</param>
/// <param name="Carbohydrate">Carbohydrate in grams.</param>
/// <param name="Fat">Fat in grams.</param>
/// <param name="Saturates">Saturated fat in grams.</param>
/// <param name="Sugars">Sugars in grams.</param>
/// <param name="Fibre">Fibre in grams.</param>
/// <param name="SodiumMg">Sodium in milligrams.</param>
public sealed record HealthMeal(
    string EntryId,
    DateTimeOffset At,
    string Name,
    decimal EnergyKcal,
    decimal Protein,
    decimal Carbohydrate,
    decimal Fat,
    decimal Saturates,
    decimal Sugars,
    decimal Fibre,
    decimal SodiumMg)
{
    /// <summary>Milligrams of sodium per gram of salt (salt = sodium × 2.5, EU Regulation 1169/2011, Annex I).</summary>
    public const decimal SodiumMgPerGramSalt = 400m;

    /// <summary>The meal of a diary entry; null for complaints, phases, and meals without values or with values only estimated from a photo.</summary>
    /// <param name="entry">The entry.</param>
    public static HealthMeal? Of(DiaryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.Kind == DiaryKind.Meal && DiaryNutrition.Calculated(entry) is { Values: var v }
            ? new HealthMeal(
                entry.Id,
                entry.At,
                entry.Title ?? "",
                Math.Round(v.EnergyKcal, 0, MidpointRounding.AwayFromZero),
                Grams(v.Protein),
                Grams(v.Carbohydrate),
                Grams(v.Fat),
                Grams(v.Saturates),
                Grams(v.Sugars),
                Grams(v.Fibre),
                Math.Round(v.Salt * SodiumMgPerGramSalt, 0, MidpointRounding.AwayFromZero))
            : null;
    }

    private static decimal Grams(decimal value) => Math.Round(value, 1, MidpointRounding.AwayFromZero);
}

/// <summary>How handing a meal to the phone's health app ended.</summary>
public enum HealthWrite
{
    /// <summary>It is done.</summary>
    Done = 0,

    /// <summary>The person does not allow the app to write there.</summary>
    Refused = 1,

    /// <summary>It did not work this time; another try may.</summary>
    Failed = 2,
}

/// <summary>The phone's own health app.</summary>
public enum HealthApp
{
    /// <summary>This device has none the app can write to.</summary>
    None = 0,

    /// <summary>Apple Health on iPhone and iPad.</summary>
    AppleHealth = 1,

    /// <summary>Health Connect on Android.</summary>
    HealthConnect = 2,
}
