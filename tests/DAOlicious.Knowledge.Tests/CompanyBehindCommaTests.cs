using DAOlicious.Domain;
using Xunit;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// "Reis, gekocht, mit Tomaten": the name ends at the first comma or bracket, but the food behind the "mit" is in the
/// line and rated like in "Reis mit Tomaten".
/// </summary>
public sealed class CompanyBehindCommaTests
{
    private static readonly KnowledgeBase Knowledge = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("Reis, mit Tomaten")]
    [InlineData("Reis, gekocht, mit Tomaten")]
    [InlineData("reis, gekocht, mit tomaten")]
    [InlineData("Reis, gekocht, abgekühlt, mit Tomaten, gehackt")]
    [InlineData("200 g Reis, gekocht, mit 100 g Tomaten")]
    [InlineData("Reis, gekocht, mit etwas Tomaten vermischt")]
    [InlineData("Reis, gekocht, mit Butter und Tomaten")]
    [InlineData("Reis, gekocht, mit Butter, mit Tomaten")]
    [InlineData("Reis (mit Tomaten)")]
    [InlineData("Reis (gekocht, mit Tomaten)")]
    public void FoodBehindACommaOrBracket_WarnsLikeInTheName(string line)
    {
        Assert.Equal(ToleranceClass.Avoid, Knowledge.LookupProfile("reis mit tomaten", "Reis mit Tomaten")?.Histamine.Class);
        Assert.Equal(ToleranceClass.Avoid, Knowledge.LookupProfile("reis", line)?.Histamine.Class);
    }

    [Theory]
    [InlineData("reis oder kartoffeln", "Reis oder Kartoffeln, gekocht, mit Tomaten")]
    [InlineData("reis und kartoffeln", "Reis und Kartoffeln, gekocht, mit Tomaten")]
    public void FoodBehindSeveral_IsInTheLineWhicheverIsTaken(string name, string line) =>
        Assert.Equal(ToleranceClass.Avoid, Knowledge.LookupProfile(name, line)?.Histamine.Class);

    [Theory]
    [InlineData("kartoffel", "Kartoffeln, gekocht, mit Butter")]
    [InlineData("kartoffel", "Kartoffeln, gewaschen, mit Schale")]
    [InlineData("kartoffel", "Kartoffeln, gekocht, mit der Gabel zerdrückt")]
    [InlineData("kartoffel", "Kartoffeln, mitgekocht")]
    [InlineData("sahne", "Sahne (mit 30 % Fett)")]
    [InlineData("sahne", "Sahne, mit mind. 30 % Fettgehalt")]
    [InlineData("sahne", "Sahne (mit hohem Fettanteil)")]
    [InlineData("butter", "Butter (mit 82% Milchfett)")]
    [InlineData("sahne", "Sahne (mit 30–35 % Fett)")]
    [InlineData("sahne", "Sahne (mit über 30 % Fett)")]
    [InlineData("sahne", "Sahne, kalt, mit 30 Prozent Fett")]
    [InlineData("sahne", "Sahne (mit wenig Fett)")]
    [InlineData("mehl", "Mehl (mit mind. 12 % Eiweiß)")]
    [InlineData("mehl", "Mehl (mit 13 % Eiweiß)")]
    [InlineData("mehl", "Mehl (mit mind. 12 g Eiweiß)")]
    [InlineData("mehl", "Mehl (mit 12 g Protein pro 100 g)")]
    [InlineData("mehl", "Mehl (mit min. 12 g Eiweiß)")]
    [InlineData("mehl", "Mehl (mit viel Eiweiß)")]
    [InlineData("quark", "Quark (mit 20 % Fett in der Trockenmasse)")]
    [InlineData("quark", "Quark (mit 20 % Fett in Trockenmasse)")]
    public void WhatNamesNoLoad_LeavesTheLineAsItIs(string name, string line)
    {
        Assert.Equal(ToleranceClass.WellTolerated, Knowledge.LookupProfile(name, line)?.Histamine.Class);
        Assert.Equal(Knowledge.GapOf(name, name), Knowledge.GapOf(name, line));
    }

    /// <summary>The names are those the parser really makes: it drops some preparations behind a "mit".</summary>
    [Theory]
    [InlineData("kartoffel", "Kartoffeln, mit Butter gestampft")]
    [InlineData("kartoffel", "Kartoffeln (mit Butter gestampft)")]
    [InlineData("kartoffel", "Kartoffeln, mit Butter weich gekocht")]
    [InlineData("kartoffel", "Kartoffeln, mit Butter zu einem glatten Püree gestampft")]
    [InlineData("kartoffel", "Kartoffeln, mit Butter in der Pfanne gebraten")]
    [InlineData("kartoffel", "Kartoffeln, mit Butter 10 Minuten gekocht")]
    [InlineData("kartoffel", "Kartoffeln, mit Butter über Nacht eingeweicht")]
    [InlineData("kartoffel", "Kartoffeln, mit Butter bei 180 Grad gebacken")]
    [InlineData("kartoffel", "Kartoffeln, mit Butter bei 200 °C im Ofen gebacken")]
    [InlineData("kartoffel", "Kartoffeln, mit Butter bei schwacher Hitze ca. 10 Min. gegart")]
    [InlineData("kartoffel", "Kartoffeln, mit etwas Butter in einer beschichteten Pfanne 10 Minuten gebraten")]
    [InlineData("kartoffel", "Kartoffeln, mit Butter zu Kartoffelbrei gestampft")]
    [InlineData("kartoffel", "Kartoffeln, mit Butter glasig gedünstet")]
    [InlineData("kartoffel", "Kartoffeln, mit Butter großzügig bestrichen")]
    [InlineData("kartoffel", "Kartoffeln, mit Butter in einer großen beschichteten Pfanne gebraten")]
    [InlineData("kartoffel", "Kartoffeln, mit Butter eine halbe Stunde gekocht")]
    [InlineData("kartoffel", "Kartoffeln, mit Butter mehrere Stunden gekocht")]
    [InlineData("kartoffel", "Kartoffeln, mit Butter in Wasser gekocht")]
    [InlineData("kartoffel", "Kartoffeln, mit Butter zu gleichen Teilen vermischt")]
    [InlineData("kartoffel", "Kartoffeln, mit Butter zu einer Mehlschwitze verrührt")]
    [InlineData("kartoffel", "Kartoffeln, mit Butter zu einer glatten Sauce verrührt")]
    [InlineData("kartoffel", "Kartoffeln, mit Butter zu Hefeteig verknetet")]
    [InlineData("kartoffel", "Kartoffeln, mit Butter zu einer dickflüssigen Creme verrührt")]
    [InlineData("kartoffel", "Kartoffeln, mit Butter bei kleiner Flamme gekocht")]
    [InlineData("kartoffel", "Kartoffeln, mit Butter auf mittlerer Flamme gekocht")]
    [InlineData("kartoffel", "Kartoffeln, mit Butter in ca. 2 cm große Würfel geschnitten")]
    [InlineData("kartoffel", "Kartoffeln, mit Butter im vorgeheizten Ofen gebacken")]
    [InlineData("kartoffel", "Kartoffeln, mit Butter unter ständigem Rühren erhitzt")]
    [InlineData("kartoffel", "Kartoffeln, mit Butter in einer Schüssel zu einem weichen Teig verknetet")]
    [InlineData("sahne", "Sahne, mit Butter steif geschlagen")]
    [InlineData("kartoffel mit butter", "Kartoffeln mit 2 EL Butter verquirlt")]
    public void PreparationBehindARatedFood_OpensNoGap(string name, string line) =>
        Assert.False(Knowledge.GapOf(name, line).HasFlag(KnowledgeGap.Histamine));

    [Theory]
    [InlineData("Kartoffeln, mit der Kartoffelpresse gepresst")]
    [InlineData("Kartoffeln, mit dem Kartoffelstampfer gestampft")]
    [InlineData("Kartoffeln, mit dem Kartoffelschäler geschält")]
    [InlineData("Kartoffeln, mit Käsereibe gerieben")]
    [InlineData("Kartoffeln, mit Hilfe einer groben Käsereibe gerieben")]
    [InlineData("Kartoffeln, mit dem Fleischwolf zerkleinert")]
    [InlineData("Kartoffeln, mit der Küchenschere geschnitten")]
    [InlineData("Kartoffeln, mit dem Eierschneider in Scheiben geschnitten")]
    [InlineData("Kartoffeln, mit dem Kartoffelstampfer zu Püree gestampft")]
    [InlineData("Kartoffeln, mit der Kartoffelpresse zu Brei gepresst")]
    [InlineData("Kartoffeln, mit einer Käsereibe in Streifen gerieben")]
    [InlineData("Kartoffeln, mit der Kartoffelpresse in die Schüssel gepresst")]
    public void ToolNamedAfterAFood_IsNoFood(string line) =>
        Assert.False(Knowledge.GapOf("kartoffel", line).HasFlag(KnowledgeGap.Histamine));

    [Theory]
    [InlineData("Reis, mit Tomaten fermentiert")]
    [InlineData("Reis, mit Milch fermentiert")]
    [InlineData("Reis, mit veganem Käse im Ofen überbacken")]
    public void StateThatChangesTheFoodOrUnratedFood_IsNotForgiven(string line) =>
        Assert.True(Knowledge.GapOf("reis", line).HasFlag(KnowledgeGap.Histamine)
            || Knowledge.LookupProfile("reis", line)?.Histamine.Class == ToleranceClass.Avoid);

    [Fact]
    public void FoodAroundThePreparation_StillWarns() =>
        Assert.Equal(ToleranceClass.Avoid, Knowledge.LookupProfile("reis", "Reis, mit Butter in Tomaten gekocht")?.Histamine.Class);

    /// <summary>"zu" also joins two foods, and a tool in front of a food hides only itself.</summary>
    [Theory]
    [InlineData("reis", "Reis, mit Butter zu Tomaten gegeben")]
    [InlineData("reis", "Reis, mit Tomaten zu Butter gegeben")]
    [InlineData("reis", "Reis, mit Butter zu den gehackten Tomaten gegeben")]
    [InlineData("reis", "Reis, mit der Gabel unter Tomaten gehoben")]
    [InlineData("reis", "Reis, mit dem Löffel zu Tomaten gegeben")]
    [InlineData("reis ohne salz", "Reis ohne Salz, mit Butter zu Tomaten gegeben")]
    [InlineData("reis ohne salz", "Reis ohne Salz, mit Butter zu Tomaten püriert")]
    [InlineData("reis ohne salz", "Reis ohne Salz, mit Butter zu Tomaten im Ofen gegeben")]
    [InlineData("reis ohne salz", "Reis ohne Salz, mit Tomaten zu Blubber verkocht")]
    [InlineData("reis ohne salz", "Reis ohne Salz, mit Butter zu Tomaten Creme verkocht")]
    [InlineData("reis ohne salz", "Reis ohne Salz, mit Butter zu Tomaten in Blubber gegeben")]
    public void FoodThePreparationNames_Warns(string name, string line) =>
        Assert.Equal(ToleranceClass.Avoid, Knowledge.LookupProfile(name, line)?.Histamine.Class);

    [Theory]
    [InlineData("Reis ohne Salz, mit Butter im Rauch gegart")]
    [InlineData("Reis ohne Salz, mit Butter in Salz eingelegt")]
    [InlineData("Reis ohne Salz, mit Butter zu Rotweinjus verkocht")]
    [InlineData("Reis ohne Salz, mit Butter in Weinreduktion gekocht")]
    [InlineData("Reis ohne Salz, mit Butter über Buchenspänen gegart")]
    [InlineData("Reis ohne Salz, mit Butter in der Dose gekocht")]
    [InlineData("Reis ohne Salz, mit Butter in Gemüsepfanne gewendet")]
    [InlineData("Reis ohne Salz, mit Butter zu Blubber verkocht")]
    [InlineData("Reis ohne Salz, mit Butter in feinem Blubber gekocht")]
    [InlineData("Reis ohne Salz, mit Butter in geräucherten Streifen serviert")]
    [InlineData("Reis ohne Salz, mit Butter in geräucherte Streifen geschnitten")]
    [InlineData("Reis ohne Salz, mit Butter in fermentierter Form serviert")]
    [InlineData("Reis ohne Salz, mit Butter in Bolognese Sauce gekocht")]
    [InlineData("Reis ohne Salz, mit Butter in blubberigen Streifen serviert")]
    [InlineData("Reis ohne Salz, mit Butter im Topf Blubber gekocht")]
    [InlineData("Reis ohne Salz, mit Butter zu geräucherten Bällchen verarbeitet")]
    [InlineData("Reis ohne Salz, mit Butter zu einer fermentierten Paste verarbeitet")]
    [InlineData("Reis ohne Salz, mit Butter zu Bolognese Sauce verkocht")]
    [InlineData("Reis ohne Salz, mit Butter zu einer Bolognese Sauce 10 Minuten verkocht")]
    [InlineData("Reis ohne Salz, mit Butter zu weinhaltiger Sauce verkocht")]
    [InlineData("Reis ohne Salz, mit Butter zu Blubber Masse verkocht")]
    [InlineData("Reis ohne Salz, mit Butter zu Rotweinjus im Topf zu einer Sauce verkocht")]
    [InlineData("Reis ohne Salz, mit Butter zu Rotweinjus zu Brei verkocht")]
    [InlineData("Reis ohne Salz, mit Butter zu Rotweinjus Butter Creme verkocht")]
    [InlineData("Reis ohne Salz, mit Butter über offener Flamme gegart")]
    [InlineData("Reis ohne Salz, mit Butter an der Flamme gegart")]
    [InlineData("Reis ohne Salz, mit Butter 4 Wochen gelagert")]
    [InlineData("Reis ohne Salz, mit Butter im Keller gelagert")]
    [InlineData("Reis ohne Salz, mit Butter geselcht")]
    public void SmokeCuringOrUnknownWord_LeavesTheHistamineOpen(string line) =>
        Assert.True(Knowledge.GapOf("reis ohne salz", line).HasFlag(KnowledgeGap.Histamine));

    /// <summary>The wine of the sauce has the worst class, which settles the line; a list without alcohol leaves it open.</summary>
    [Theory]
    [InlineData("Reis ohne Salz, mit Butter zu Rotweinsauce verkocht")]
    [InlineData("Reis ohne Salz, mit Butter in Rotweinsauce gekocht")]
    [InlineData("Reis ohne Salz, mit Butter zu Rotweinsauce 20 Minuten verkocht")]
    [InlineData("Reis ohne Salz, mit Butter zu Rotweinsauce im Ofen verkocht")]
    [InlineData("Reis ohne Salz, mit Butter zu Rotweinsauce unter Rühren verkocht")]
    [InlineData("Reis ohne Salz, mit Butter zu Rotweinsauce bei schwacher Hitze verkocht")]
    public void WineSauceThePreparationNames_WarnsOrLeavesTheHistamineOpen(string line) =>
        Assert.True(Knowledge.GapOf("reis ohne salz", line).HasFlag(KnowledgeGap.Histamine)
            || Knowledge.LookupProfile("reis ohne salz", line)?.Histamine.Class == ToleranceClass.Avoid);

    /// <summary>A state in front of the form ("in geräucherten Scheiben") belongs to the food, which has a rating of its own with it.</summary>
    [Theory]
    [InlineData("lachs in geräucherten Scheiben serviert")]
    [InlineData("lachs in dünne geräucherte Scheiben geschnitten")]
    [InlineData("lachs zu geräucherten Streuseln verarbeitet")]
    [InlineData("lachs zu einer feinen geräucherten Paste verarbeitet")]
    public void StateInFrontOfAForm_IsSaidOfTheFood(string food)
    {
        var smoked = Knowledge.LookupProfile("reis", "Reis, mit geräuchertem Lachs");

        Assert.Equal(smoked?.Histamine.Class, Knowledge.LookupProfile("reis", $"Reis, gekocht, mit {food}")?.Histamine.Class);
    }

    [Theory]
    [InlineData("Seewolf")]
    [InlineData("Hummerschere")]
    [InlineData("Krebsschere")]
    [InlineData("Krebszange")]
    [InlineData("Rinderroller")]
    public void FoodThatEndsLikeATool_IsNoTool(string food) =>
        Assert.True(Knowledge.GapOf("reis ohne salz", $"Reis ohne Salz, mit {food}").HasFlag(KnowledgeGap.Histamine)
            || Knowledge.LookupProfile("reis ohne salz", $"Reis ohne Salz, mit {food}")?.Histamine.Class != ToleranceClass.WellTolerated);

    [Fact]
    public void FoodThatIsNotRated_LeavesTheHistamineOpen() =>
        Assert.True(Knowledge.GapOf("reis", "Reis, gekocht, mit veganem Käse").HasFlag(KnowledgeGap.Histamine));

    [Fact]
    public void SwapForTheFoodInFront_KeepsTheHistamineBehindIt()
    {
        var swaps = Knowledge.FindAll("crème fraîche", "Crème fraîche, verrührt, mit Tomaten", CookingContext.Any);

        Assert.NotEmpty(swaps);
        Assert.DoesNotContain(swaps, s => s.Fixes is { Histamine: true });
    }
}
