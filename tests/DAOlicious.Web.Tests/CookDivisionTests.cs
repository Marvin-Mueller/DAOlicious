using DAOlicious.Data;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>How a recipe's steps are shared between two people (docs/features/cooking-together.md).</summary>
public sealed class CookDivisionTests
{
    private static RecipeIngredientDto Line(string name) => new(name, name.ToUpperInvariant(), null, null, "Supporting", name);

    private static CookDivision Divide(string[] steps, params string[] ingredients) =>
        CookDivision.Of(steps, [.. ingredients.Select(Line)]);

    [Theory]
    [InlineData("Zwiebel sch\u00e4len und fein w\u00fcrfeln.", StepWorkKind.Prep)]
    [InlineData("Oliven\u00f6l, Zitrone und Salz in einer Sch\u00fcssel verr\u00fchren.", StepWorkKind.Prep)]
    [InlineData("Backofen auf 180 Grad vorheizen.", StepWorkKind.Preheat)]
    [InlineData("Reichlich Wasser in einem Topf aufkochen.", StepWorkKind.Preheat)]
    [InlineData("Salzwasser aufkochen und die Pasta kochen.", StepWorkKind.SidePot)]
    [InlineData("Die Zwiebeln in \u00d6l and\u00fcnsten.", StepWorkKind.Main)]
    [InlineData("Tomaten vierteln und in die Pfanne geben.", StepWorkKind.Main)]
    [InlineData("Peel and chop the onion.", StepWorkKind.Prep)]
    [InlineData("Preheat the oven to 180 degrees.", StepWorkKind.Preheat)]
    [InlineData("Cook the rice according to package instructions.", StepWorkKind.SidePot)]
    [InlineData("Add the chicken and brown on all sides.", StepWorkKind.Main)]
    [InlineData("Pela las patatas y c\u00f3rtalas en rodajas.", StepWorkKind.Prep)]
    [InlineData("Vierte la mezcla en la sart\u00e9n.", StepWorkKind.Main)]
    [InlineData("Mit Wasser abl\u00f6schen und 20 Minuten k\u00f6cheln lassen.", StepWorkKind.Main)]
    [InlineData("500 ml Wasser angie\u00dfen, aufkochen und 90 Minuten schmoren.", StepWorkKind.Main)]
    [InlineData("Mit heissem Wasser aufgiessen und kochen.", StepWorkKind.Main)]
    [InlineData("Mit Wasser auff\u00fcllen und aufkochen.", StepWorkKind.Main)]
    [InlineData("Deglaze with a little water and simmer.", StepWorkKind.Main)]
    [InlineData("Pour in the water and simmer for 20 minutes.", StepWorkKind.Main)]
    [InlineData("A\u00f1ade el agua y cuece 20 minutos.", StepWorkKind.Main)]
    [InlineData("Desglasa con agua y cuece a fuego lento.", StepWorkKind.Main)]
    [InlineData("", StepWorkKind.Main)]
    public void Words_say_what_kind_of_work_a_step_is(string text, StepWorkKind kind) =>
        Assert.Equal(kind, StepWork.KindOf(text, cold: false));

    [Fact]
    public void One_chops_while_the_other_fries()
    {
        var division = Divide(
            [
                "Zwiebel w\u00fcrfeln.",
                "Das Hackfleisch in \u00d6l anbraten und die Zwiebel dazugeben.",
                "Mit Wein abl\u00f6schen und 45 Minuten k\u00f6cheln lassen.",
                "In der Zwischenzeit die Spaghetti in Salzwasser kochen.",
                "Parmesan reiben.",
                "Spaghetti abgiessen, mit der Sauce anrichten und mit Parmesan bestreuen.",
            ],
            "Zwiebel", "Hackfleisch", "Wein", "Spaghetti", "Parmesan");

        Assert.Equal([1, 0, 0, 1, 1, 0], division.Owners);
        Assert.Equal([1], division.WaitsFor[1]);
        Assert.Empty(division.WaitsFor[3]); // the pasta waits for nobody
        Assert.Equal([3, 4, 5], division.WaitsFor[5]);
    }

    [Fact]
    public void Cutting_and_frying_in_one_step_become_two_screens()
    {
        var division = Divide(["Zwiebel sch\u00e4len und w\u00fcrfeln. Die Zwiebel in \u00d6l and\u00fcnsten."], "Zwiebel");

        Assert.Equal(2, division.Screens.Count);
        Assert.All(division.Screens, s => Assert.Equal(1, s.Step));
        Assert.Equal([1, 0], division.Owners);
    }

    [Theory]
    [InlineData("Zwiebel in \u00d6l and\u00fcnsten.", "Mit Wasser abl\u00f6schen und 20 Minuten k\u00f6cheln lassen.")]
    [InlineData("Zwiebel in \u00d6l and\u00fcnsten.", "Mit 500 ml Wasser 20 Minuten k\u00f6cheln lassen.")]
    [InlineData("Das Fleisch rundum anbraten.", "500 ml Wasser angie\u00dfen, aufkochen und 90 Minuten schmoren.")]
    [InlineData("Das Fleisch rundum anbraten.", "Das Fleisch in Wasser 90 Minuten kochen.")]
    [InlineData("Brown the meat on all sides.", "Simmer in boiling water for 90 minutes.")]
    [InlineData("Dora la carne.", "Desglasa con agua y cuece 90 minutos.")]
    public void Water_for_the_pan_waits_for_the_pan(string pan, string water) =>
        Assert.Equal([1], Divide([pan, water], "Zwiebel", "Fleisch", "Wasser", "meat", "carne").WaitsFor[1]);

    [Fact]
    public void A_food_of_its_own_in_water_waits_for_nobody()
    {
        var division = Divide(["Zwiebel in \u00d6l and\u00fcnsten.", "Die Linsen mit 500 ml Wasser 20 Minuten kochen."], "Zwiebel", "Linsen", "Wasser");

        Assert.Equal([0, 1], division.Owners);
        Assert.Empty(division.WaitsFor[1]);
    }

    [Fact]
    public void The_oven_step_waits_for_the_preheating()
    {
        var division = Divide(["Backofen vorheizen.", "Kartoffeln hobeln.", "Die Kartoffeln in die Form geben.", "Im Ofen 45 Minuten backen."], "Kartoffeln");

        Assert.DoesNotContain(1, division.WaitsFor[2]);
        Assert.Contains(1, division.WaitsFor[3]);
    }

    [Theory]
    [InlineData("Backofen auf 180 Grad vorheizen.", "Mehl und Backpulver mischen und unterheben.", "Den Teig in die Form f\u00fcllen und 45 Minuten backen.")]
    [InlineData("Preheat the oven to 180 degrees.", "Mix the flour with the baking powder and fold it in.", "Pour into a baking dish and bake for 45 minutes.")]
    public void A_cake_waits_for_the_oven_only_when_it_goes_in(string preheat, string flour, string bake)
    {
        var division = Divide([preheat, flour, bake], "Mehl", "flour");

        Assert.DoesNotContain(1, division.WaitsFor[1]);
        Assert.Contains(1, division.WaitsFor[2]);
    }

    [Theory]
    [InlineData("Preheat the oven.", "Cut the potatoes into wedges.", "Spread the potatoes on a baking tray and cook for 30 minutes.")]
    [InlineData("Backofen vorheizen.", "Kartoffeln schneiden.", "Die Kartoffeln auf ein Backblech legen und 30 Minuten garen.")]
    [InlineData("Backofen vorheizen.", "Kartoffeln schneiden.", "Die Kartoffeln in eine ofenfeste Form geben und bei 200 Grad goldbraun werden lassen.")]
    public void Cooking_on_a_tray_waits_for_the_oven_too(string preheat, string cut, string cook) =>
        Assert.Equal([1, 2], Divide([preheat, cut, cook], "potatoes", "Kartoffeln").WaitsFor[2]);

    [Theory]
    [InlineData("Cut the dough into rounds, place on a baking sheet and chill for 30 minutes.")]
    [InlineData("Teig zu Kugeln formen, auf ein Backblech legen und 30 Minuten ruhen lassen.")]
    [InlineData("Teig auf ein Blech legen und zugedeckt ruhen lassen, ca. 30 Min.")]
    [InlineData("Place the dough on a baking tray and leave to rise, covered, for 1 hour and 30 minutes.")]
    [InlineData("Teig auf dem Blech bei 30 Grad eine Stunde gehen lassen.")]
    [InlineData("Pon la masa en la bandeja y deja reposar 30 minutos.")]
    [InlineData("Cut out the cookies and place them on a baking sheet.")]
    [InlineData("Grease a baking dish with cooking spray.")]
    [InlineData("Forra la bandeja con papel de cocina.")]
    [InlineData("Peel the potatoes, mix with 2 minced garlic cloves and place on a baking tray.")]
    [InlineData("Cook the pasta for 10 minutes, drain, tip into a baking dish.")]
    [InlineData("Die Zwiebeln braten und in eine ofenfeste Form geben.")]
    [InlineData("Den Braten in eine ofenfeste Form legen.")]
    [InlineData("K\u00e4se zum \u00dcberbacken reiben und das Blech einfetten.")]
    [InlineData("Auberginen auf ein Blech legen, salzen und 15 Minuten warten.")]
    [InlineData("Teig auf ein Blech legen und zugedeckt ruhen lassen. Nach 30 Minuten wenden.")]
    [InlineData("Braten auf ein Blech legen.")]
    [InlineData("Teig auf ein Blech legen. Die Zwiebeln in der Pfanne 10 Minuten braten.")]
    public void Getting_a_tray_ready_leaves_the_oven_to_the_baking_step(string tray)
    {
        var division = Divide(["Backofen vorheizen.", tray, "Im Ofen 20 Minuten backen."]);

        Assert.DoesNotContain(1, division.WaitsFor[1]);
        Assert.Contains(1, division.WaitsFor[^1]);
    }

    [Theory]
    [InlineData("Kartoffeln in eine ofenfeste Form geben und \u00fcberbacken.")]
    [InlineData("Kartoffeln in eine ofenfeste Form legen und mit K\u00e4se gratinieren.")]
    [InlineData("Kartoffeln in eine ofenfeste Form geben und eine Stunde goldbraun werden lassen.")]
    [InlineData("Kartoffeln in eine ofenfeste Form geben und eine Stunde schmoren.")]
    [InlineData("Kartoffeln in eine ofenfeste Form geben und eine halbe Stunde fertig werden lassen.")]
    [InlineData("Kartoffeln in eine Auflaufform geben und 30 Minuten garen.")]
    [InlineData("Put the potatoes in a casserole dish and cook for 30 minutes at 200C.")]
    [InlineData("Mix the potatoes with oil, spread on a baking tray for 30 minutes.")]
    [InlineData("Das Fleisch aus der Pfanne auf ein Blech legen, 20 Minuten garen.")]
    [InlineData("Bei 200 Grad 30 Minuten garen, am besten auf dem Blech.")]
    [InlineData("Ein Blech einfetten. Die Kartoffeln auf das Blech legen. 30 Minuten garen.")]
    [InlineData("Ein Blech einfetten, die Kartoffeln darauf verteilen und 30 Minuten garen.")]
    [InlineData("Kartoffeln auf dem Blech verteilen und 30 Minuten garen.")]
    [InlineData("Teig auf ein Blech legen, 30 Minuten ruhen lassen und 20 Minuten goldbraun werden lassen.")]
    [InlineData("Put the potatoes in a baking dish for an hour.")]
    [InlineData("Put the potatoes in a baking dish and braise.")]
    [InlineData("Spread the potatoes on a baking tray, gas mark 6, until crisp.")]
    [InlineData("Spread the potatoes on a baking tray at 200C.")]
    [InlineData("Pon las patatas en la bandeja a 200\u00baC.")]
    [InlineData("Pon las patatas en la bandeja una hora.")]
    [InlineData("Pon las patatas en la bandeja y gratina.")]
    public void Every_wording_of_cooking_on_a_tray_waits_for_the_oven(string cook) =>
        Assert.Contains(1, Divide(["Backofen vorheizen.", cook]).WaitsFor[1]);

    [Theory]
    [InlineData("Preheat the oven.", "Grease a baking dish. Cook the pasta in salted water for 10 minutes.", "Tip the pasta into the dish and bake for 25 minutes.")]
    [InlineData("Preheat the oven.", "Grease a baking dish. Simmer the sauce for 10 minutes.", "Bake the pasta for 20 minutes.")]
    [InlineData("Backofen vorheizen.", "Ein Backblech einfetten. Die Kartoffeln 15 Minuten kochen.", "Kartoffeln im Ofen 20 Minuten backen.")]
    [InlineData("Backofen vorheizen.", "Eine Backform einfetten. Eier und Zucker 5 Minuten schaumig r\u00fchren.", "Mehl unterheben und 40 Minuten backen.")]
    [InlineData("Precalienta el horno.", "Engrasa una bandeja. Cocina la pasta 10 minutos.", "Hornea la pasta 20 minutos.")]
    public void Greasing_a_tray_first_does_not_make_the_next_sentence_oven_work(string preheat, string ready, string bake)
    {
        var division = Divide([preheat, ready, bake], "pasta", "Kartoffeln", "Eier", "Mehl");

        Assert.All(division.Screens.Index().Where(s => s.Item.Step == 2), s => Assert.DoesNotContain(1, division.WaitsFor[s.Index]));
        Assert.Contains(1, division.WaitsFor[^1]);
    }

    [Fact]
    public void A_wrong_guess_never_takes_the_oven_from_the_step_that_names_it()
    {
        var division = Divide(["Backofen vorheizen.", "Kartoffeln auf dem Blech 30 Minuten garen.", "Im Ofen 20 Minuten backen."], "Kartoffeln");

        Assert.Contains(1, division.WaitsFor[1]);
        Assert.Contains(1, division.WaitsFor[2]);
    }

    [Theory]
    [InlineData("Slice the potatoes and spread them on a baking tray. Cook for 30 minutes until golden.")]
    [InlineData("Kartoffeln in eine ofenfeste Form legen.", "30 Minuten garen.")]
    [InlineData("Kartoffeln in eine ofenfeste Form legen.", "Zwiebeln in der Pfanne braten.", "Die Kartoffeln 30 Minuten garen.")]
    public void Food_put_on_a_tray_is_still_there_on_the_next_screen(params string[] steps)
    {
        var division = Divide(["Backofen vorheizen.", .. steps], "potatoes", "Kartoffeln", "Zwiebeln");

        Assert.Contains(1, division.WaitsFor[^1]);
        Assert.All(division.WaitsFor.Take(division.WaitsFor.Count - 1), w => Assert.DoesNotContain(1, w));
    }

    [Fact]
    public void Another_food_after_the_tray_is_not_on_it()
    {
        var division = Divide(["Backofen vorheizen.", "Kartoffeln in eine ofenfeste Form legen.", "Zwiebeln 10 Minuten garen.", "Alles im Ofen backen."], "Kartoffeln", "Zwiebeln");

        Assert.DoesNotContain(1, division.WaitsFor[2]);
        Assert.Contains(1, division.WaitsFor[3]);
    }

    [Theory]
    [InlineData("Kartoffeln schneiden, in eine ofenfeste Form geben und \u00fcberbacken.", StepWorkKind.Main)]
    [InlineData("Kartoffeln schneiden, in eine ofenfeste Form geben und eine Stunde goldbraun werden lassen.", StepWorkKind.Main)]
    [InlineData("Corta las patatas y ponlas en la bandeja a 200\u00baC.", StepWorkKind.Main)]
    [InlineData("Peel the potatoes, mix with 2 minced garlic cloves and place on a baking tray.", StepWorkKind.Prep)]
    [InlineData("Kartoffeln schneiden, in eine ofenfeste Form geben und bei 200 Grad goldbraun werden lassen.", StepWorkKind.Main)]
    [InlineData("Kartoffeln schneiden und auf ein Backblech legen.", StepWorkKind.Prep)]
    public void A_tray_counts_as_heat_only_when_something_cooks_on_it(string text, StepWorkKind kind) =>
        Assert.Equal(kind, StepWork.KindOf(text, cold: true));

    [Fact]
    public void Lining_a_tray_does_not_wait_for_the_oven()
    {
        var division = Divide(["Precalienta el horno.", "Forra la bandeja con papel de horno.", "Hornea las patatas 40 minutos."], "patatas");

        Assert.DoesNotContain(1, division.WaitsFor[1]);
        Assert.Contains(1, division.WaitsFor[2]);
    }

    [Fact]
    public void Baking_powder_in_a_bowl_is_preparation() =>
        Assert.Equal(StepWorkKind.Prep, StepWork.KindOf("Mehl und Backpulver in einer Sch\u00fcssel mischen.", cold: false));

    [Fact]
    public void Steps_that_all_build_on_each_other_are_taken_in_turns()
    {
        var division = Divide(["Die Milch erhitzen.", "Den Griess dazugeben.", "Unter R\u00fchren k\u00f6cheln.", "Anrichten."], "Milch", "Griess");

        Assert.Equal([0, 1, 0, 1], division.Owners);
    }

    [Fact]
    public void Nothing_waits_for_a_later_screen()
    {
        var division = Divide(["Gurke schneiden.", "Tomaten vierteln.", "Feta w\u00fcrfeln.", "Alles vermengen und servieren."], "Gurke", "Tomaten", "Feta");

        Assert.All(division.WaitsFor.Index(), w => Assert.All(w.Item, n => Assert.InRange(n, 1, w.Index)));
        Assert.Equal([1, 2, 3], division.WaitsFor[3]);
        Assert.Contains(CookDivision.Stove, division.Owners.Take(3));
    }

    [Fact]
    public void A_recipe_without_steps_has_nothing_to_share() => Assert.Empty(Divide([]).Screens);
}
