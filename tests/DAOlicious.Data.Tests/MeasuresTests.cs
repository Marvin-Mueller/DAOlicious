using DAOlicious.Data;

namespace DAOlicious.Data.Tests;

/// <summary>Showing amounts and oven temperatures in metric or US measures (ADR 0080).</summary>
public sealed class MeasuresTests
{
    private static readonly UsUnitNames English = new("cup", "cups", "tbsp", "tsp", "oz", "lb");

    [Theory]
    [InlineData("300 g", "11 oz")]
    [InlineData("50 g", "1 ¾ oz")]
    [InlineData("200g", "7 oz")]
    [InlineData("500 g", "18 oz")]
    [InlineData("950 g", "2 lb")]
    [InlineData("1 kg", "2 ¼ lb")]
    [InlineData("250-300 g", "8 ¾–11 oz")]
    [InlineData("2 bis 3 dl", "¾–1 ¼ cups")]
    [InlineData("250 ml", "1 cup")]
    [InlineData("500 ml", "2 cups")]
    [InlineData("0,5 l", "2 cups")]
    [InlineData("30 ml", "2 tbsp")]
    [InlineData("5 ml", "1 tsp")]
    [InlineData("265 ml", "1 cup")]
    [InlineData("266.16 ml", "1 cup")]
    [InlineData("250-300g", "8 ¾–11 oz")]
    public void Metric_amounts_are_shown_in_US_measures(string amount, string expected) =>
        Assert.Equal(expected, Measures.Convert(amount, MeasureSystem.Us, English));

    [Theory]
    [InlineData("1 Cup", "235 ml")]
    [InlineData("1 ½ cups", "355 ml")]
    [InlineData("8 oz", "225 g")]
    [InlineData("1 lb", "455 g")]
    [InlineData("1/2 cup", "120 ml")]
    [InlineData("1½cups", "355 ml")]
    [InlineData("1 ⅜ cups", "325 ml")]
    public void US_amounts_are_shown_in_metric_measures(string amount, string expected) =>
        Assert.Equal(expected, Measures.Convert(amount, MeasureSystem.Metric, English));

    [Theory]
    [InlineData("300 g", MeasureSystem.Metric)]
    [InlineData("1 cup", MeasureSystem.Us)]
    [InlineData("2 EL", MeasureSystem.Us)]
    [InlineData("1 Prise", MeasureSystem.Us)]
    [InlineData("3", MeasureSystem.Us)]
    [InlineData("2 x 200 g", MeasureSystem.Us)]
    [InlineData("1 g", MeasureSystem.Us)]
    [InlineData("etwas g", MeasureSystem.Us)]
    public void Amounts_already_right_or_not_convertible_stay(string amount, MeasureSystem system) =>
        Assert.Equal(amount, Measures.Convert(amount, system, English));

    [Fact]
    public void US_unit_words_come_from_the_language_shown()
    {
        var german = new UsUnitNames("Cup", "Cups", "EL", "TL", "oz", "lb");
        Assert.Equal("1 Cup", Measures.Convert("250 ml", MeasureSystem.Us, german));
        Assert.Equal("2 EL", Measures.Convert("30 ml", MeasureSystem.Us, german));
    }

    [Theory]
    [InlineData("200 g Mehl und 1,5 l Milch unterrühren.", MeasureSystem.Us, "7 oz Mehl und 6 ⅓ cups Milch unterrühren.")]
    [InlineData("In 3 mm dünne Scheiben schneiden, 10 Minuten backen.", MeasureSystem.Us, "In 3 mm dünne Scheiben schneiden, 10 Minuten backen.")]
    [InlineData("Add 1 cup of stock and bake at 350 °F.", MeasureSystem.Metric, "Add 235 ml of stock and bake at 180 °C.")]
    [InlineData("250-300 g Rahm", MeasureSystem.Metric, "250-300 g Rahm")]
    public void Steps_show_amounts_and_temperatures_in_the_measures(string step, MeasureSystem system, string expected) =>
        Assert.Equal(expected, Measures.ConvertStep(step, system, English));

    [Theory]
    [InlineData("Bei 180 °C backen.", MeasureSystem.Us, "Bei 350 °F backen.")]
    [InlineData("Ofen auf 200°C vorheizen", MeasureSystem.Us, "Ofen auf 400 °F vorheizen")]
    [InlineData("Bei 180-200 °C backen.", MeasureSystem.Us, "Bei 350–400 °F backen.")]
    [InlineData("Ofen auf 200/180 °C vorheizen.", MeasureSystem.Us, "Ofen auf 400/350 °F vorheizen.")]
    [InlineData("Bei -18 °C einfrieren.", MeasureSystem.Us, "Bei -18 °C einfrieren.")]
    [InlineData("Bei −18 °C einfrieren.", MeasureSystem.Us, "Bei −18 °C einfrieren.")]
    [InlineData("Bei minus 18 °C einfrieren.", MeasureSystem.Us, "Bei minus 18 °C einfrieren.")]
    [InlineData("Ofen auf 200°C/180°C vorheizen.", MeasureSystem.Us, "Ofen auf 400 °F/350 °F vorheizen.")]
    [InlineData("Bei 160 °C–180 °C backen.", MeasureSystem.Us, "Bei 325 °F–350 °F backen.")]
    [InlineData("Bake at 350 °F.", MeasureSystem.Metric, "Bake at 180 °C.")]
    [InlineData("Bake at 425°F for 20 minutes.", MeasureSystem.Metric, "Bake at 220 °C for 20 minutes.")]
    [InlineData("Bei 180 °C backen.", MeasureSystem.Metric, "Bei 180 °C backen.")]
    [InlineData("2 Eier und 30 g Zucker", MeasureSystem.Us, "2 Eier und 30 g Zucker")]
    public void Oven_temperatures_follow_the_measures(string step, MeasureSystem system, string expected) =>
        Assert.Equal(expected, Measures.ConvertTemperatures(step, system));
}
