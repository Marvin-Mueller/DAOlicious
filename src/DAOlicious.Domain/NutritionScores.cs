namespace DAOlicious.Domain;

/// <summary>
/// Food group of a food in the composition table, as far as the scores need it (ADR 0031):
/// the Nutri-Score counts fruit, vegetables and legumes and treats red meat and cheese apart;
/// the balanced plate looks for vegetables, a protein source and a starch.
/// </summary>
public enum FoodGroup
{
    /// <summary>Not classified (counts for nothing).</summary>
    Other = 0,

    /// <summary>Vegetables (incl. herbs, mushrooms, potatoes are <see cref="Starch"/>).</summary>
    Vegetable = 1,

    /// <summary>Fruit.</summary>
    Fruit = 2,

    /// <summary>Pulses (beans, lentils, peas, chickpeas, soy beans).</summary>
    Legume = 3,

    /// <summary>Potatoes, grains, rice, pasta, bread, flour.</summary>
    Starch = 4,

    /// <summary>Poultry, fish, egg, tofu: a protein source that is not red meat.</summary>
    Protein = 5,

    /// <summary>Beef, pork, lamb, game and products thereof.</summary>
    RedMeat = 6,

    /// <summary>Milk, yoghurt, quark, cream.</summary>
    Dairy = 7,

    /// <summary>Cheese.</summary>
    Cheese = 8,

    /// <summary>Oils and fats, nuts and seeds.</summary>
    Fat = 9,

    /// <summary>Sugar, honey, syrups.</summary>
    Sugar = 10,
}

/// <summary>Weight of one food group in a dish (grams of the counted lines).</summary>
public sealed record GroupGrams(FoodGroup Group, decimal Grams);

/// <summary>
/// Nutri-Score letter computed with the 2023 method for general solid foods (EU scientific
/// committee update, in force in CH and DE since 2024). Pure. Labelled in the app as
/// "calculated with the Nutri-Score method", never as the official label.
/// Thresholds are per 100 g; dishes are treated as general foods (no beverage, fat or cheese
/// category for the whole dish).
/// </summary>
public static class NutriScore2023
{
    private static readonly decimal[] EnergyKj = [335, 670, 1005, 1340, 1675, 2010, 2345, 2680, 3015, 3350];
    private static readonly decimal[] Sugars = [3.4m, 6.8m, 10, 14, 17, 20, 24, 27, 31, 34, 37, 41, 44, 48, 51];
    private static readonly decimal[] Saturates = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    private static readonly decimal[] Salt = [0.2m, 0.4m, 0.6m, 0.8m, 1.0m, 1.2m, 1.4m, 1.6m, 1.8m, 2.0m, 2.2m, 2.4m, 2.6m, 2.8m, 3.0m, 3.2m, 3.4m, 3.6m, 3.8m, 4.0m];
    private static readonly decimal[] Protein = [2.4m, 4.8m, 7.2m, 9.6m, 12, 14, 17];
    private static readonly decimal[] Fibre = [3.0m, 4.1m, 5.2m, 6.3m, 7.4m];

    /// <summary>kJ per kcal (EU 1169/2011 Annex XIV).</summary>
    public const decimal KjPerKcal = 4.184m;

    /// <summary>Negative points from 11 on drop the protein points (unless the dish is mostly cheese).</summary>
    public const int ProteinCutOff = 11;

    /// <summary>The letter A to E for values per 100 g.</summary>
    /// <param name="per100g">Nutrients per 100 g of the dish.</param>
    /// <param name="fruitVegLegumePercent">Share of fruit, vegetables and legumes by weight, 0–100.</param>
    /// <param name="redMeat">The dish is a red meat product (protein points capped at 2).</param>
    /// <param name="cheese">The dish is mainly cheese (protein always counts).</param>
    public static char Grade(Nutrients per100g, decimal fruitVegLegumePercent, bool redMeat = false, bool cheese = false) =>
        Letter(Score(per100g, fruitVegLegumePercent, redMeat, cheese));

    /// <summary>The score (negative minus positive points); lower is better.</summary>
    public static int Score(Nutrients per100g, decimal fruitVegLegumePercent, bool redMeat = false, bool cheese = false)
    {
        ArgumentNullException.ThrowIfNull(per100g);
        var negative = Points(per100g.EnergyKcal * KjPerKcal, EnergyKj)
            + Points(per100g.Sugars, Sugars)
            + Points(per100g.Saturates, Saturates)
            + Points(per100g.Salt, Salt);
        var protein = Points(per100g.Protein, Protein);
        if (redMeat)
        {
            protein = Math.Min(protein, 2);
        }

        var positive = Points(per100g.Fibre, Fibre) + FruitVegLegumePoints(fruitVegLegumePercent)
            + (negative < ProteinCutOff || cheese ? protein : 0);
        return negative - positive;
    }

    /// <summary>Letter for a score of general foods (2023): A ≤ 0, B 1–2, C 3–10, D 11–18, E ≥ 19.</summary>
    public static char Letter(int score) => score switch
    {
        <= 0 => 'A',
        <= 2 => 'B',
        <= 10 => 'C',
        <= 18 => 'D',
        _ => 'E',
    };

    /// <summary>0 up to 40 %, 1 above 40 %, 2 above 60 %, 5 above 80 %.</summary>
    public static int FruitVegLegumePoints(decimal percent) => percent switch
    {
        > 80 => 5,
        > 60 => 2,
        > 40 => 1,
        _ => 0,
    };

    /// <summary>Number of thresholds the value is strictly above.</summary>
    private static int Points(decimal value, decimal[] thresholds) => thresholds.Count(t => value > t);
}

/// <summary>The parts of the "optimal plate" (Swiss Society for Nutrition) a dish has.</summary>
[Flags]
public enum PlateParts
{
    /// <summary>None of the three parts.</summary>
    None = 0,

    /// <summary>Vegetables or fruit.</summary>
    Vegetables = 1,

    /// <summary>A protein source (meat, fish, egg, tofu, legumes, cheese, quark).</summary>
    Protein = 2,

    /// <summary>A starch (potatoes, grains, rice, pasta, bread).</summary>
    Starch = 4,

    /// <summary>All three parts.</summary>
    All = Vegetables | Protein | Starch,
}

/// <summary>
/// Balanced-plate check (SGE "optimal plate": half vegetables, a quarter protein, a quarter
/// starch). Says which of the three parts a dish has by weight; a part counts from
/// <see cref="MinShare"/> of the counted weight, so a garnish does not make a plate. Pure.
/// </summary>
public static class PlateCheck
{
    /// <summary>Smallest share of the counted weight for a part to count.</summary>
    public const decimal MinShare = 0.1m;

    /// <summary>The parts present in a dish with these group weights.</summary>
    public static PlateParts Parts(IEnumerable<GroupGrams> groups)
    {
        ArgumentNullException.ThrowIfNull(groups);
        var list = groups.ToList();
        var total = list.Sum(g => g.Grams);
        if (total <= 0)
        {
            return PlateParts.None;
        }

        var parts = PlateParts.None;
        foreach (var (part, members) in Members)
        {
            if (list.Where(g => members.Contains(g.Group)).Sum(g => g.Grams) / total >= MinShare)
            {
                parts |= part;
            }
        }

        return parts;
    }

    /// <summary>How many of the three parts are present (0–3).</summary>
    public static int Count(PlateParts parts) =>
        ((parts & PlateParts.Vegetables) != 0 ? 1 : 0) + ((parts & PlateParts.Protein) != 0 ? 1 : 0) + ((parts & PlateParts.Starch) != 0 ? 1 : 0);

    private static readonly (PlateParts Part, FoodGroup[] Members)[] Members =
    [
        (PlateParts.Vegetables, [FoodGroup.Vegetable, FoodGroup.Fruit]),
        (PlateParts.Protein, [FoodGroup.Protein, FoodGroup.RedMeat, FoodGroup.Legume, FoodGroup.Cheese, FoodGroup.Dairy]),
        (PlateParts.Starch, [FoodGroup.Starch]),
    ];
}
