using System.Text.RegularExpressions;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>Which picture stands for a cooking step.</summary>
public sealed partial class StepScenesTests
{
    [Theory]
    [InlineData("Kartoffeln schälen und in Scheiben schneiden.", StepScene.Cut)]
    [InlineData("Mehl und Zucker in einer Schüssel vermischen.", StepScene.Mix)]
    [InlineData("Zwiebeln schneiden und in der Pfanne dünsten.", StepScene.Pan)]
    [InlineData("In einem Topf anbraten.", StepScene.Pot)]
    [InlineData("Reichlich Salzwasser aufkochen.", StepScene.Pot)]
    [InlineData("Backofen auf 180 °C vorheizen.", StepScene.Oven)]
    [InlineData("Die Masse in die vorbereitete Form füllen.", StepScene.Dish)]
    [InlineData("Zugedeckt in den Kühlschrank stellen.", StepScene.Cool)]
    [InlineData("Mit Kräutern anrichten.", StepScene.Serve)]
    [InlineData("Fry the onions.", StepScene.Pan)]
    [InlineData("Schnitzel darin 3 bis 4 Minuten pro Seite goldbraun ausbacken und auf Küchenpapier abtropfen lassen.", StepScene.Pan)]
    [InlineData("Im Ofen fertig ausbacken.", StepScene.Oven)]
    [InlineData("Mit Käse überbacken.", StepScene.Oven)]
    [InlineData("Pelar las patatas.", StepScene.Cut)]
    [InlineData("Reis unter kaltem Wasser abspülen.", StepScene.None)]
    [InlineData("Haut entfernen und beiseitestellen.", StepScene.None)]
    [InlineData("2 EL Butter in einer grossen Pfanne schmelzen, Teig hineingeben und zugedeckt bei mittlerer Hitze 5 Minuten backen.", StepScene.Pan)]
    [InlineData("In der Pfanne anbraten, dann im Ofen fertig garen.", StepScene.Oven)]
    [InlineData("In der Pfanne anbraten, in eine Auflaufform geben und 30 Minuten bei 200 \u00b0C backen.", StepScene.Oven)]
    [InlineData("In vier ofenfeste Schalen verteilen und im Dampf 15 Minuten garen.", StepScene.Pot)]
    [InlineData("Cortar el pan en rebanadas.", StepScene.Cut)]
    [InlineData("Servir con el pan.", StepScene.Serve)]
    [InlineData("Heat the oil in a pan.", StepScene.Pan)]
    [InlineData("Pour into the cake pan and bake.", StepScene.Oven)]
    [InlineData("Ofenkartoffeln schneiden.", StepScene.Cut)]
    [InlineData("Ofenkartoffeln im Ofen backen.", StepScene.Oven)]
    [InlineData("Auf dem Grill braten.", StepScene.None)]
    [InlineData("In der Grillpfanne braten.", StepScene.Pan)]
    [InlineData("Fleisch aus dem K\u00fchlschrank nehmen.", StepScene.None)]
    [InlineData("Take the meat out of the fridge.", StepScene.None)]
    [InlineData("Refrigerate for an hour.", StepScene.Cool)]
    [InlineData("Refrigerar una hora.", StepScene.Cool)]
    [InlineData("Put the chicken back and simmer for 10 minutes.", StepScene.Pot)]
    [InlineData("Cut back the stems.", StepScene.Cut)]
    [InlineData("Backe den Kuchen 30 Minuten.", StepScene.Oven)]
    [InlineData("Vor dem Servieren 5 Minuten ruhen lassen.", StepScene.None)]
    public void Scene_FollowsTheWords(string step, StepScene expected) => Assert.Equal(expected, StepScenes.Of(step));

    [Fact]
    public void WhatGoesOnCooking_StaysInItsPan_UntilItIsElsewhere() =>
        Assert.Equal(
            [StepScene.Pan, StepScene.Pan, StepScene.Serve, StepScene.None],
            StepScenes.ForAll(["Öl in der Pfanne erhitzen.", "Bei niedriger Hitze stocken lassen.", "Anrichten.", "Bei niedriger Hitze warm halten."]));

    [Fact]
    public void DeepFrying_KeepsThePotBeforeIt() =>
        Assert.Equal([StepScene.Pot, StepScene.Pot], StepScenes.ForAll(["Öl in einem Topf erhitzen.", "Teigstücke darin goldbraun ausbacken."]));

    [Theory]
    [InlineData("Kartoffeln in Salzwasser weich kochen.", "Fleischb\u00e4llchen in der restlichen Butter bei mittlerer Hitze braten.", StepScene.Pan)]
    [InlineData("Boil the potatoes.", "Fry the meatballs in the remaining butter over medium heat.", StepScene.Pan)]
    [InlineData("Zwiebel im \u00d6l d\u00fcnsten.", "Wasser mit restlichem Salz aufkochen.", StepScene.Pot)]
    [InlineData("Zwiebel im \u00d6l d\u00fcnsten.", "Restliche Sahne zugeben und aufkochen.", StepScene.Pan)]
    [InlineData("Zwiebel im \u00d6l d\u00fcnsten.", "Alles aufkochen.", StepScene.Pan)]
    public void AVerbThatNeedsAnotherVessel_LeavesTheOneBefore(string first, string second, StepScene expected) =>
        Assert.Equal(expected, StepScenes.ForAll([first, second])[1]);

    [Theory]
    [InlineData("Öl in einem schweren Topf erhitzen, Fleisch anbraten.", "Rüebli zugeben und 8 Minuten mitbraten.")]
    [InlineData("In einem trockenen Topf rösten.", "Gewürze kurz mitrösten.")]
    [InlineData("Öl in einem Topf erhitzen.", "Zwiebeln und Knoblauch darin andünsten.")]
    [InlineData("Öl in einem Topf erhitzen.", "Hackfleisch zugeben und krümelig braten.")]
    [InlineData("Öl in einem Topf erhitzen.", "Fleisch anbraten, herausnehmen und auf einen Teller legen.")]
    [InlineData("Butter im Topf schmelzen.", "Reis zugeben und glasig dünsten.")]
    [InlineData("Butter im Topf schmelzen.", "Reis glasig dünsten.")]
    [InlineData("Heat the oil in a pot.", "Add the onions and fry until soft.")]
    [InlineData("Calentar el aceite en una olla.", "Añadir la cebolla y sofreír.")]
    [InlineData("Zwiebeln im Topf andünsten und mit Brühe ablöschen.", "Rüebli zugeben und mitdünsten.")]
    public void FryingAfterANamedPot_StaysInIt(string first, string second) =>
        Assert.Equal([StepScene.Pot, StepScene.Pot], StepScenes.ForAll([first, second]));

    [Theory]
    [InlineData("Kartoffeln in einem Topf mit Salzwasser kochen.", "Zwiebeln in Butter braten.")]
    [InlineData("Die Brühe in einem Topf erhitzen.", "Zwiebeln in Butter andünsten.")]
    [InlineData("Die Suppe im Topf köcheln lassen.", "Speck braten und zugeben.")]
    [InlineData("Butter in einem Topf schmelzen.", "Inzwischen die Pilze braten.")]
    [InlineData("Kartoffeln in Salzwasser kochen.", "Zwiebeln in Butter braten.")]
    [InlineData("Die Eier 10 Minuten kochen.", "Zwiebeln im Öl dünsten. Hackfleisch zugeben, mit restlichem Salz würzen.")]
    public void FryingBesideAPotWithSomethingElseInIt_IsAPan(string first, string second) =>
        Assert.Equal([StepScene.Pot, StepScene.Pan], StepScenes.ForAll([first, second]));

    [Fact]
    public void AnotherPot_IsFreeForFrying() =>
        Assert.Equal(StepScene.Pot, StepScenes.ForAll(["Kartoffeln in Salzwasser kochen.", "Öl in einem zweiten Topf erhitzen.", "Zwiebeln andünsten."])[2]);

    [Theory]
    [InlineData("Öl in einer Pfanne erhitzen.", "Rahm zugeben und aufkochen.", StepScene.Pan)]
    [InlineData("Zwiebeln in der Pfanne andünsten.", "Tomaten zugeben und 15 Minuten köcheln lassen.", StepScene.Pan)]
    [InlineData("Zwiebeln in der Pfanne andünsten.", "Mit 1 dl Wasser ablöschen und aufkochen.", StepScene.Pan)]
    [InlineData("Zwiebeln in der Pfanne andünsten.", "20 Minuten köcheln lassen.", StepScene.Pan)]
    [InlineData("Zwiebeln in der Pfanne andünsten.", "Zugedeckt 10 Minuten kochen.", StepScene.Pan)]
    [InlineData("Zwiebeln in der Pfanne andünsten.", "Die Sauce aufkochen.", StepScene.Pan)]
    [InlineData("Heat the oil in a pan.", "Add the tomatoes and simmer for 10 minutes.", StepScene.Pan)]
    [InlineData("Zwiebeln in der Pfanne andünsten.", "Wasser mit restlichem Salz aufkochen.", StepScene.Pot)]
    [InlineData("Zwiebeln in der Pfanne andünsten.", "Wasser aufkochen, Salz zugeben.", StepScene.Pot)]
    [InlineData("Zwiebeln in der Pfanne andünsten.", "Nudeln in Salzwasser kochen.", StepScene.Pot)]
    [InlineData("Zwiebeln in der Pfanne andünsten.", "Reis 15 Minuten köcheln lassen.", StepScene.Pot)]
    [InlineData("Zwiebeln in der Pfanne andünsten.", "Die Eier 10 Minuten kochen.", StepScene.Pot)]
    [InlineData("Zwiebeln in der Pfanne andünsten.", "Inzwischen die Brühe aufkochen.", StepScene.Pot)]
    [InlineData("Heat the oil in a pan.", "Bring a pot of water to a boil.", StepScene.Pot)]
    [InlineData("Heat the oil in a pan.", "Bring the salted water to a boil.", StepScene.Pot)]
    public void SimmeringAfterANamedPan_StaysInIt_UnlessItHasWaterOfItsOwn(string first, string second, StepScene expected) =>
        Assert.Equal([StepScene.Pan, expected], StepScenes.ForAll([first, second]));

    [Theory]
    [InlineData("Kartoffeln in eine Form schichten, dann die restlichen Auberginen.", StepScene.Dish)]
    [InlineData("Die H\u00e4lfte mit Kartoffeln, Quark, restlichem Salz und Pfeffer mischen.", StepScene.Mix)]
    [InlineData("Reis waschen und mit Kurkuma, Piment und restlichem Salz mischen.", StepScene.Mix)]
    [InlineData("Reis nach Packungsangabe garen.", StepScene.None)]
    [InlineData("Alles vermischen.", StepScene.None)]
    [InlineData("Das Gem\u00fcse zugeben.", StepScene.Pan)]
    [InlineData("30 Minuten backen.", StepScene.Oven)]
    public void AfterAPan_WhatIsDoneElsewhere_LeavesIt(string step, StepScene expected) => Assert.Equal(expected, StepScenes.Of(step, new StepHeat(StepScene.Pan)));

    [Fact]
    public void BakingInAPan_StaysInIt() =>
        Assert.Equal([StepScene.Pan, StepScene.Pan], StepScenes.ForAll(["Teig in die Pfanne geben und 5 Minuten backen.", "Vierteln, wenden und 3 Minuten fertig backen."]));

    [Theory]
    [InlineData("Eine Kelle Teig hineingeben und auf beiden Seiten goldbraun backen.", StepScene.Pan)]
    [InlineData("Pfannkuchen darin goldgelb backen.", StepScene.Pan)]
    [InlineData("Aus dem Teig dünne Omeletten backen.", StepScene.Pan)]
    [InlineData("Den Teig portionsweise darin backen.", StepScene.Pan)]
    [InlineData("Nacheinander dünne Fladen backen.", StepScene.Pan)]
    [InlineData("Pro Seite 2 Minuten backen, auf einen Teller legen.", StepScene.Pan)]
    [InlineData("Goldbraun backen.", StepScene.None)]
    [InlineData("Wenden und 25 Minuten backen.", StepScene.None)]
    [InlineData("Alles in die Form geben und 20 Minuten backen.", StepScene.Oven)]
    [InlineData("Pfannkuchen füllen, in die Form legen und backen.", StepScene.Oven)]
    [InlineData("Darauf verteilen und bei 200 \u00b0C backen.", StepScene.Oven)]
    [InlineData("Auf den Pizzateig geben, die Pizza 12 Minuten backen.", StepScene.Oven)]
    [InlineData("Die Bleche nacheinander 12 Minuten backen.", StepScene.Oven)]
    public void BakingAfterAPanWasHeated_StaysThere_WhenItCanOnlyBeThePan(string step, StepScene expected) =>
        Assert.Equal(expected, StepScenes.ForAll(["Butter in einer Pfanne erhitzen.", step])[1]);

    [Theory]
    [InlineData("Omeletten in Butter backen.", StepScene.Pan)]
    [InlineData("Puffer in heissem Öl knusprig backen.", StepScene.Pan)]
    [InlineData("Öl auf 170 \u00b0C erhitzen und die Krapfen im heissen Öl 4 Minuten backen.", StepScene.Pan)]
    [InlineData("Backe die Blüten in Butterschmalz.", StepScene.Pan)]
    [InlineData("Waffeln im Waffeleisen backen.", StepScene.None)]
    [InlineData("Bake in the waffle iron.", StepScene.None)]
    [InlineData("Waffeln goldgelb backen.", StepScene.None)]
    [InlineData("Auf beiden Seiten goldbraun backen.", StepScene.None)]
    [InlineData("Kartoffeln in Öl wenden und 40 Minuten backen.", StepScene.Oven)]
    [InlineData("Mit heisser Butter bestreichen und backen.", StepScene.Oven)]
    [InlineData("Den Apfelkuchen backen.", StepScene.Oven)]
    [InlineData("Plätzchen goldgelb backen.", StepScene.Oven)]
    [InlineData("Omeletten im Ofen backen.", StepScene.Oven)]
    public void BakingWithoutAVessel_IsReadFromTheFood(string step, StepScene expected) => Assert.Equal(expected, StepScenes.Of(step));

    [Fact]
    public void BakingInHotFat_StaysInThePotThatHeatedIt_ButNotAmongBoilingPotatoes()
    {
        Assert.Equal([StepScene.Pot, StepScene.Pot], StepScenes.ForAll(["Öl in einem Topf erhitzen.", "Krapfen darin goldbraun backen."]));
        Assert.Equal([StepScene.Pot, StepScene.Pan], StepScenes.ForAll(["Kartoffeln in Salzwasser kochen.", "Puffer in Butter backen."]));
    }

    [Fact]
    public void WhatWasBakedInAPan_BakesLongOnlyInTheOven() =>
        Assert.Equal(
            [StepScene.Pan, StepScene.Pan, StepScene.Pan, StepScene.Oven],
            StepScenes.ForAll(["Butter in einer Pfanne erhitzen.", "Pfannkuchen backen.", "Wenden und fertig backen.", "Füllen, aufrollen und 20 Minuten backen."]));

    [Theory]
    [InlineData("Bis 65 \u00b0C Kerntemperatur im Ofen garen.", null)]
    [InlineData("Wasser auf 40 \u00b0C erw\u00e4rmen, Ofen auf 200 \u00b0C heizen.", "200\u00b0")]
    [InlineData("Ofen auf 180-200 \u00b0C heizen.", null)]
    [InlineData("Backofen auf 180 \u00b0C (Umluft 160 \u00b0C) vorheizen.", null)]
    [InlineData("Ofen auf 180 °C vorheizen", "180°")]
    [InlineData("Heat the oven to 350°F", "350°")]
    [InlineData("40 Minuten backen", null)]
    public void Temperature_IsReadAsTheOvenShowsIt(string step, string? expected) => Assert.Equal(expected, StepScenes.Temperature(step));

    [Fact]
    public void EveryScene_AndEveryIngredientIcon_IsDrawn()
    {
        var img = Path.Combine(DataFilesTests.RepoRoot(), "src", "DAOlicious.Web", "wwwroot", "img");
        var scenes = Ids(Path.Combine(img, "cook-scenes.svg"));
        foreach (var scene in Enum.GetValues<StepScene>().Where(s => s != StepScene.None))
        {
            Assert.Contains($"{scene.Id()}-back", scenes);
            Assert.Equal(scene != StepScene.Serve, scenes.Contains($"{scene.Id()}-front"));
        }

        Assert.Equal(Ids(Path.Combine(img, "ingredients.svg")), Ids(Path.Combine(img, "foods.svg")));
    }

    private static List<string> Ids(string file) => [.. SymbolId().Matches(File.ReadAllText(file)).Select(m => m.Groups[1].Value)];

    [GeneratedRegex("<symbol id=\"([^\"]+)\"")]
    private static partial Regex SymbolId();
}
