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
    public void An_unnamed_second_temperature_that_is_no_fan_difference_leaves_the_step()
    {
        const string step = "Bei 200 °C Ober-/Unterhitze, später 150 °C, backen.";

        Assert.Equal(step, StepOven.Apply(step, OvenMode.Fan).Step);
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

    [Theory]
    // A pair that does not add up, or a range beside a single number.
    [InlineData("Backofen auf 200 °C (Umluft 175 °C) vorheizen.")]
    [InlineData("Backofen auf 180-200 °C (Umluft 160 °C) vorheizen.")]
    // A second scale.
    [InlineData("Preheat the oven to 180°C fan (350°F).")]
    [InlineData("Preheat the oven to 180°C fan/350°F.")]
    [InlineData("Backofen auf 200 °C Ober-/Unterhitze (Gas Stufe 4) vorheizen.")]
    // A mode word without a number of its own.
    [InlineData("Bei 180 °C Ober-/Unterhitze oder Umluft backen.")]
    [InlineData("Bei 200 °C Ober-/Unterhitze (Umluft nicht empfohlen) backen.")]
    // A range that writes its unit twice.
    [InlineData("Bei 180 °C - 200 °C Ober-/Unterhitze backen.")]
    // The inside of the food, and a verb that looks like a mode.
    [InlineData("Roast until the centre reaches 75 °C and fan the slices.")]
    [InlineData("Bei Umluft garen, bis 60 °C Kerntemperatur erreicht sind.")]
    // A later number without a mode would stay on the other scale.
    [InlineData("Ofen auf 220 °C Ober-/Unterhitze vorheizen, dann auf 180 °C reduzieren.")]
    // Another device.
    [InlineData("Bei 180 °C in der Heissluft-Fritteuse garen.")]
    [InlineData("Bei 180 °C in der Heißluftfritteuse garen.")]
    // A bracket that goes on, an oven named by its mode, words behind an unnamed number.
    [InlineData("Backofen auf 200 °C (Umluft 180 °C; Gas: Stufe 3) vorheizen.")]
    [InlineData("Backofen auf 200 °C (Umluft 180 °C, mittlere Schiene) vorheizen.")]
    [InlineData("Preheat a fan oven to 180°C.")]
    [InlineData("Ofen auf 200 °C Ober-/Unterhitze oder 180 °C mit Dampf vorheizen.")]
    public void A_step_that_is_not_read_to_the_end_stays_as_written(string step)
    {
        foreach (var mode in new OvenMode?[] { null, OvenMode.Fan, OvenMode.Conventional })
        {
            var (shown, settings) = StepOven.Apply(step, mode);

            Assert.Equal(step, shown);
            Assert.Empty(settings);
        }
    }

    [Theory]
    [InlineData("Bei 200 °C Ober-/Unterhitze/170 °C Umluft backen.", "Bei 170 °C Umluft backen.")]
    [InlineData("Hornear a 200 °C calor arriba y abajo o 180 °C con aire.", "Hornear a 180 °C con aire.")]
    [InlineData("Ofe uf 200 °C Ober-/Underhitz vorheize.", "Ofe uf 180 °C Umluft vorheize.")]
    [InlineData("Bei 180-200 °C Ober-/Unterhitze (160-180 °C Umluft) backen.", "Bei 160-180 °C Umluft backen.")]
    public void More_wordings_a_fan_household_reads(string step, string shown) =>
        Assert.Equal(shown, StepOven.Apply(step, OvenMode.Fan).Step);

    [Fact]
    public void A_dialect_step_gets_its_own_word_for_top_and_bottom_heat() =>
        Assert.Equal("Ofe uf 200 °C Ober-/Underhitz (180 °C Umluft) vorheize.".Replace(" (180 °C Umluft)", "", StringComparison.Ordinal),
            StepOven.Apply("Ofe uf 200 °C Ober-/Underhitz (180 °C Umluft) vorheize.", OvenMode.Conventional).Step);
}
