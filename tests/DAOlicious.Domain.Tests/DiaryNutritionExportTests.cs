using DAOlicious.Domain;

namespace DAOlicious.Domain.Tests;

/// <summary>Nutrition CSV export from the diary: rows per meal and per day, CSV quoting.</summary>
public sealed class DiaryNutritionExportTests
{
    private static readonly TimeSpan Zone = TimeSpan.FromHours(1);

    private static readonly string[] MealHeader = ["Day", "Time", "Meal", "kcal", "fat", "sat", "carb", "sugar", "fibre", "protein", "salt", "rough"];

    private static readonly string[] DayHeader = ["Day", "Meals", "Counted", "kcal", "fat", "sat", "carb", "sugar", "fibre", "protein", "salt"];

    private static DateTime ToLocal(DateTimeOffset at) => at.ToOffset(Zone).DateTime;

    private static DateOnly Local(DateTimeOffset at) => DateOnly.FromDateTime(ToLocal(at));

    private static DateTimeOffset On(int day, int hour = 12) => new(2026, 12, day, hour, 0, 0, Zone);

    private static DiaryEntry Meal(DateTimeOffset at, string title, decimal? kcal, bool rough = false) =>
        new("", "kim", at, DiaryKind.Meal, Title: title,
            Nutrition: kcal is { } k ? new MealNutrition(new Nutrients(k, 10.5m, 2, 50, 5, 3, 20, 1.25m), rough) : null);

    [Fact]
    public void Meals_AreOldestFirst_InLocalTime_WithoutComplaints()
    {
        var complaint = new DiaryEntry("", "kim", On(7, 13), DiaryKind.Complaint, Complaints: Complaints.Headache, Strength: 2);
        var late = new DateTimeOffset(2026, 12, 7, 23, 30, 0, TimeSpan.Zero);

        var meals = DiaryNutritionExport.Meals([Meal(late, "Spät", 300), complaint, Meal(On(7, 8), "Früh", null)], ToLocal);

        Assert.Equal(
            [(new DateTime(2026, 12, 7, 8, 0, 0), "Früh", false), (new DateTime(2026, 12, 8, 0, 30, 0), "Spät", true)],
            meals.Select(m => (m.At, m.Title, m.Nutrition is not null)));
    }

    [Fact]
    public void MealsCsv_WritesHeader_InvariantNumbers_AndEmptyFieldsWithoutValues()
    {
        var meals = DiaryNutritionExport.Meals([Meal(On(7, 8), "Porridge", 412.3m, rough: true), Meal(On(7, 19), "Käsebrot", null)], ToLocal);

        var csv = DiaryNutritionExport.MealsCsv(meals, MealHeader);

        Assert.Equal(
            "Day,Time,Meal,kcal,fat,sat,carb,sugar,fibre,protein,salt,rough\r\n"
            + "2026-12-07,08:00,Porridge,412.3,10.5,2,50,5,3,20,1.3,1\r\n"
            + "2026-12-07,19:00,Käsebrot,,,,,,,,,\r\n",
            csv);
    }

    [Fact]
    public void Days_SumCountedMeals_AndKeepDaysWithoutValues()
    {
        var days = DiaryNutritionExport.Days([Meal(On(8), "B", null), Meal(On(7, 8), "A", 400), Meal(On(7, 19), "C", 600), Meal(On(7, 20), "D", null)], Local);

        Assert.Equal(
            [(new DateOnly(2026, 12, 7), 3, 2, 1000m), (new DateOnly(2026, 12, 8), 1, 0, null)],
            days.Select(d => (d.Day, d.Meals, d.Counted, d.Values?.EnergyKcal)));
        Assert.Equal(
            "Day,Meals,Counted,kcal,fat,sat,carb,sugar,fibre,protein,salt\r\n"
            + "2026-12-07,3,2,1000,21,4,100,10,6,40,2.5\r\n"
            + "2026-12-08,1,0,,,,,,,,\r\n",
            DiaryNutritionExport.DaysCsv(days, DayHeader));
    }

    [Theory]
    [InlineData("Pasta", "Pasta")]
    [InlineData("Brot, Butter", "\"Brot, Butter\"")]
    [InlineData("Der \"gute\" Kuchen", "\"Der \"\"gute\"\" Kuchen\"")]
    [InlineData("Zeile\neins", "\"Zeile\neins\"")]
    [InlineData("=HYPERLINK(\"x\")", "\"'=HYPERLINK(\"\"x\"\")\"")]
    [InlineData("  =1+1", "'  =1+1")]
    [InlineData("+41", "'+41")]
    [InlineData("-", "'-")]
    [InlineData("@home", "'@home")]
    [InlineData("", "")]
    public void Field_QuotesAndDefusesFormulas(string value, string expected) =>
        Assert.Equal(expected, DiaryNutritionExport.Field(value));

    [Fact]
    public void Csv_RefusesAHeaderOfTheWrongWidth() =>
        Assert.Throws<ArgumentException>(() => DiaryNutritionExport.DaysCsv([], ["Day"]));

    [Fact]
    public void Meals_LeaveTheValuesOfAPhotoEstimateEmpty()
    {
        var guess = Meal(On(7), "Vom Foto", 700);
        var span = new NutrientSpan(guess.Nutrition!.Values, guess.Nutrition.Values);

        var meal = Assert.Single(DiaryNutritionExport.Meals([guess with { Nutrition = guess.Nutrition with { Estimate = span } }], ToLocal));

        Assert.Equal(("Vom Foto", null), (meal.Title, meal.Nutrition));
    }
}
