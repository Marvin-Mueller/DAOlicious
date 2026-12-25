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
