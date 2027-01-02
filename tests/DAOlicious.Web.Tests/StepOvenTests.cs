using DAOlicious.Data;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>Oven temperatures in the household's mode (docs/plans/kitchen-fit.md, A1).</summary>
public sealed class StepOvenTests
{
    [Theory]
    [InlineData("Backofen auf 200 °C Ober-/Unterhitze vorheizen.", "Backofen auf 180 °C Umluft vorheizen.")]
    [InlineData("Backofen auf 200 °C Ober-/Unterhitze (180 °C Umluft) vorheizen.", "Backofen auf 180 °C Umluft vorheizen.")]
    [InlineData("Backofen auf 200 °C (Umluft 180 °C) vorheizen.", "Backofen auf 180 °C Umluft vorheizen.")]
    [InlineData("Ofen auf 180 °C Umluft oder 200 °C Ober-/Unterhitze vorheizen.", "Ofen auf 180 °C Umluft vorheizen.")]
    [InlineData("Ober-/Unterhitze: 200 °C, Umluft: 180 °C.", "180 °C Umluft.")]
    [InlineData("Bei 220 Grad Ober- und Unterhitze 25 Minuten backen.", "Bei 200 Grad Umluft 25 Minuten backen.")]
    [InlineData("Im Ofen bei 180-200 °C O/U backen.", "Im Ofen bei 160-180 °C Umluft backen.")]
    [InlineData("Bei 160 °C Heissluft 40 Minuten backen.", "Bei 160 °C Heissluft 40 Minuten backen.")]
    [InlineData("Bei 190 °C (Ober-/Unterhitze) backen.", "Bei 170 °C Umluft backen.")]
    [InlineData("Preheat the oven to 200°C (180°C fan).", "Preheat the oven to 180°C fan.")]
    [InlineData("Bake at 200 °C conventional for 20 minutes.", "Bake at 180 °C fan for 20 minutes.")]
    [InlineData("Precalentar el horno a 180 °C con calor arriba y abajo.", "Precalentar el horno a 160 °C con ventilador.")]
    public void A_fan_household_reads_the_fan_temperature(string step, string shown) =>
        Assert.Equal(shown, StepOven.Apply(step, OvenMode.Fan).Step);

    [Theory]
    [InlineData("Backofen auf 180 °C Umluft vorheizen.", "Backofen auf 200 °C Ober-/Unterhitze vorheizen.")]
    [InlineData("Backofen auf 200 °C Ober-/Unterhitze (180 °C Umluft) vorheizen.", "Backofen auf 200 °C Ober-/Unterhitze vorheizen.")]
    [InlineData("Backofen auf 200 °C (Umluft 180 °C) vorheizen.", "Backofen auf 200 °C Ober-/Unterhitze vorheizen.")]
    [InlineData("Bei Umluft auf 160 Grad 30 Minuten backen.", "Bei 180 Grad Ober-/Unterhitze 30 Minuten backen.")]
    [InlineData("Bake at 160 °C fan.", "Bake at 180 °C top and bottom heat.")]
    [InlineData("Hornear a 160 °C con ventilador.", "Hornear a 180 °C calor arriba y abajo.")]
    public void A_household_with_top_and_bottom_heat_reads_that_temperature(string step, string shown) =>
        Assert.Equal(shown, StepOven.Apply(step, OvenMode.Conventional).Step);

    [Theory]
    [InlineData("Backofen auf 180 °C vorheizen.")]
    [InlineData("Bei 200 °C 25 Minuten backen, bis die Kerntemperatur 75 °C erreicht.")]
    [InlineData("Mit der Grillfunktion bei 250 °C überbacken.")]
    [InlineData("Im Umluftofen backen.")]
    [InlineData("In der Heissluftfritteuse bei 180 °C 12 Minuten garen.")]
    [InlineData("Bei 180 °C Umluftgrill bräunen.")]
    [InlineData("Preheat the oven to 400 °F fan.")]
    [InlineData("Backofen auf 200/180 °C vorheizen.")]
    [InlineData("Bei 200 °C backen, nach 10 Minuten auf 160 °C reduzieren.")]
    [InlineData("Bei 300 °C Umluft backen.")]
    public void What_names_no_mode_or_no_oven_stays_as_written(string step)
    {
        Assert.Equal(step, StepOven.Apply(step, OvenMode.Fan).Step);
        Assert.Equal(step, StepOven.Apply(step, OvenMode.Conventional).Step);
        Assert.Empty(StepOven.Apply(step, null).Settings);
    }

    [Fact]
    public void Steps_with_the_same_two_temperatures_share_a_sheet_in_any_measures()
    {
        var first = Assert.Single(StepOven.Apply("Bei 200 °C Ober-/Unterhitze backen.", OvenMode.Fan).Settings);
        var second = Assert.Single(StepOven.Apply("Ofen auf 180 °C Umluft vorheizen.", null).Settings);

        Assert.Equal("oven-200-180", first.SheetId);
        Assert.Equal(first.SheetId, second.SheetId);
        Assert.Equal(("350 F", "oven-200-180"), (first.In(text => text.Replace("180 °C", "350 F", StringComparison.Ordinal)).Label, first.In(text => text + "!").SheetId));
    }

    [Fact]
    public void Without_a_known_oven_the_step_stays_and_still_offers_both()
    {
        const string step = "Backofen auf 200 °C Ober-/Unterhitze (180 °C Umluft) vorheizen.";

        var (shown, settings) = StepOven.Apply(step, null);

        Assert.Equal(step, shown);
        var setting = Assert.Single(settings);
        Assert.Equal(("200 °C Ober-/Unterhitze (180 °C Umluft)", "200 °C", "180 °C"), (setting.Text, setting.Conventional, setting.Fan));
        Assert.Null(setting.Mode);
        Assert.Null(setting.Named);
        Assert.False(setting.Changed);
    }

    [Fact]
    public void A_changed_temperature_says_what_the_recipe_named()
    {
        var setting = Assert.Single(StepOven.Apply("Bei 200 °C Ober-/Unterhitze backen.", OvenMode.Fan).Settings);

        Assert.Equal(new OvenSetting("180 °C Umluft", "180 °C", OvenMode.Fan, "200 °C", "180 °C", OvenMode.Conventional, true), setting);
    }

    [Fact]
    public void The_recipes_own_mode_changes_nothing()
    {
        var setting = Assert.Single(StepOven.Apply("Bei 180 °C Umluft backen.", OvenMode.Fan).Settings);

        Assert.Equal(new OvenSetting("180 °C Umluft", "180 °C", OvenMode.Fan, "200 °C", "180 °C", OvenMode.Fan, false), setting);
    }

    [Fact]
    public void Two_temperatures_in_a_step_are_each_read()
    {
        var (shown, settings) = StepOven.Apply("Bei 220 °C Ober-/Unterhitze 10 Minuten backen, dann bei 180 °C Ober-/Unterhitze fertig backen.", OvenMode.Fan);

        Assert.Equal("Bei 200 °C Umluft 10 Minuten backen, dann bei 160 °C Umluft fertig backen.", shown);
        Assert.Equal(2, settings.Count);
    }

    [Fact]
    public void An_unnamed_second_temperature_must_be_the_fan_difference()
    {
        const string step = "Bei 200 °C Ober-/Unterhitze, später 150 °C, backen.";

        Assert.Equal("Bei 180 °C Umluft, später 150 °C, backen.", StepOven.Apply(step, OvenMode.Fan).Step);
    }

    [Fact]
    public void In_US_measures_the_changed_temperature_is_still_found_in_the_step()
    {
        var device = new DeviceMeasures(MeasureSystem.Us, new("cup", "cups", "tbsp", "tsp", "oz", "lb"));

        var (step, oven) = device.Step("Backofen auf 200 °C Ober-/Unterhitze vorheizen.", new Kitchen(OvenMode.Fan));

        var setting = Assert.Single(oven);
        Assert.Equal("Backofen auf 350 °F Umluft vorheizen.", step);
        Assert.Equal(("350 °F Umluft", "350 °F", "400 °F", "350 °F", "oven-200-180"), (setting.Text, setting.Label, setting.Conventional, setting.Fan, setting.SheetId));
    }

    [Fact]
    public void A_kitchen_that_is_not_given_changes_and_offers_nothing()
    {
        const string step = "Bei 200 °C Ober-/Unterhitze backen.";

        Assert.Equal((step, 0), (StepKitchen.Apply(step, null).Step, StepKitchen.Apply(step, null).Oven.Count));
        Assert.Equal("Bei 180 °C Umluft backen.", StepKitchen.Apply(step, new Kitchen(OvenMode.Fan)).Step);
    }
}
