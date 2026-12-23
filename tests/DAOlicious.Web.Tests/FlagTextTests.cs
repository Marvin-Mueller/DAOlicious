using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Tests;

public sealed class FlagTextTests
{
    private static readonly Texts De = Texts.For(UiLanguage.German);

    private static FlaggedIngredientDto Flag(
        string name = "Tomate",
        string role = "defining",
        string histamine = "Avoid",
        string[]? mechanisms = null,
        string lactose = "None",
        SubstitutionDto? sub = null,
        bool fresh = false) =>
        new(name, role, histamine, mechanisms ?? [], fresh, lactose, sub);

    [Fact]
    public void Reason_NamesOnlyTheAxesThatMatter()
    {
        var flag = Flag(mechanisms: ["HighHistamineContent", "HistamineLiberator"], lactose: "High");

        var histamineOnly = De.Reason(flag, new Concerns(true, false, FoodTraits.None, FoodTraits.None));

        Assert.Equal("Enthält Histamin und setzt Histamin frei.", histamineOnly);
    }

    [Fact]
    public void Reason_CombinesLactoseAndTraits_AsOneSentence()
    {
        var flag = Flag(name: "Sahne", lactose: "High");

        var text = De.Reason(flag, new Concerns(false, true, FoodTraits.Milk, FoodTraits.Gluten));

        Assert.Equal("Enthält viel Laktose und Milcheiweiß, kann Gluten enthalten.", text);
    }

    [Fact]
    public void Reason_SaysPorkNotMeatAndPork()
    {
        var text = De.Reason(Flag(), new Concerns(false, false, FoodTraits.Meat | FoodTraits.Pork, FoodTraits.None));

        Assert.Equal("Enthält Schweinefleisch.", text);
    }

    [Fact]
    public void Reason_SaysMammalMeatNotMeat_AndPorkNotMammalMeat()
    {
        var beef = De.Reason(Flag(), new Concerns(false, false, FoodTraits.Meat | FoodTraits.MammalMeat, FoodTraits.None));
        var pork = De.Reason(Flag(), new Concerns(false, false, FoodTraits.MammalMeat | FoodTraits.Pork, FoodTraits.None));

        Assert.Equal("Enthält Säugetierfleisch (Alpha-Gal).", beef);
        Assert.Equal("Enthält Schweinefleisch.", pork);
    }

    [Fact]
    public void Reason_MayBePork_StillSaysMayBeMammalMeat()
    {
        var mince = De.Reason(Flag(), new Concerns(false, false, FoodTraits.None, FoodTraits.Meat | FoodTraits.MammalMeat | FoodTraits.Pork));

        Assert.Contains("Schweinefleisch", mince, StringComparison.Ordinal);
        Assert.Contains("Säugetierfleisch", mince, StringComparison.Ordinal);
    }

    [Fact]
    public void Reason_SaysAlmondsNotNutsAndAlmonds()
    {
        var text = De.Reason(Flag(), new Concerns(false, false, FoodTraits.TreeNuts | FoodTraits.Almond, FoodTraits.None));

        Assert.Equal("Enthält Mandeln.", text);
    }

    [Fact]
    public void Reason_KeepsGlutenNextToRye()
    {
        const FoodTraits both = FoodTraits.Gluten | FoodTraits.Rye;

        var ryeBread = De.Reason(Flag(), new Concerns(false, false, both, FoodTraits.None));
        var dumplings = De.Reason(Flag(), new Concerns(false, false, FoodTraits.None, both));

        Assert.Equal("Enthält Gluten und Roggen.", ryeBread);
        Assert.Equal("Kann Gluten und Roggen enthalten.", dumplings);
    }

    [Fact]
    public void Reason_CertainNuts_DoNotListEverySingleNut()
    {
        var text = De.Reason(Flag(), new Concerns(false, false, FoodTraits.TreeNuts, FoodTraits.Hazelnut));

        Assert.Equal("Enthält Nüsse.", text);
    }

    [Fact]
    public void Reason_NamedNutAndOtherNutsUncertain_SaysBoth()
    {
        var text = De.Reason(Flag(), new Concerns(false, false, FoodTraits.TreeNuts | FoodTraits.Almond, FoodTraits.Hazelnut));

        Assert.Equal("Enthält Mandeln und kann Haselnüsse enthalten.", text);
    }

    [Theory]
    [InlineData(FoodTraits.Legumes | FoodTraits.Lentil, FoodTraits.None, "Enthält Linsen.")]
    [InlineData(FoodTraits.Legumes, LegumeKinds.Pulses, "Enthält Hülsenfrüchte.")]
    [InlineData(FoodTraits.None, FoodTraits.Legumes | LegumeKinds.Pulses, "Kann Hülsenfrüchte enthalten.")]
    [InlineData(FoodTraits.None, FoodTraits.Legumes | FoodTraits.Fenugreek, "Kann Bockshornklee enthalten.")]
    [InlineData(FoodTraits.Legumes | FoodTraits.Chickpea, FoodTraits.Bean, "Enthält Kichererbsen und kann Bohnen enthalten.")]
    [InlineData(FoodTraits.None, FoodTraits.Pea, "Kann Erbsen enthalten.")]
    public void Reason_NamesThePulse_OnlyWhereItIsKnown(FoodTraits certain, FoodTraits uncertain, string expected) =>
        Assert.Equal(expected, De.Reason(Flag(), new Concerns(false, false, certain, uncertain)));

    [Fact]
    public void Reason_PineNuts_AreNamedOnTheirOwn_NextToNuts()
    {
        var text = De.Reason(Flag(), new Concerns(false, false, FoodTraits.TreeNuts | FoodTraits.PineNuts, FoodTraits.Hazelnut));

        Assert.Equal("Enthält Nüsse und Pinienkerne.", text);
    }

    [Fact]
    public void Reason_OnlyOneNutAvoided_GenericNutsMayContainIt()
    {
        var text = De.Reason(Flag(), new Concerns(false, false, FoodTraits.None, FoodTraits.Hazelnut));

        Assert.Equal("Kann Haselnüsse enthalten.", text);
    }

    [Fact]
    public void Reason_UncertainFreshOnly_SaysSo()
    {
        var flag = Flag(name: "Lachs", histamine: "Uncertain", fresh: true);

        var text = De.Reason(flag, new Concerns(true, false, FoodTraits.None, FoodTraits.None));

        Assert.Equal("Ist laut Liste unsicher, nur ganz frisch verträglich.", text);
    }

    [Fact]
    public void Reason_MixedAxes_ReadsAsOneProperSentence()
    {
        var flag = Flag(mechanisms: ["HighHistamineContent", "HistamineLiberator"], lactose: "High");

        Assert.Equal(
            "Enthält Histamin und viel Laktose, setzt Histamin frei.",
            De.Reason(flag, new Concerns(true, true, FoodTraits.None, FoodTraits.None)));
        Assert.Equal(
            "Enthält Histamin und Gluten, setzt Histamin frei.",
            De.Reason(flag, new Concerns(true, false, FoodTraits.Gluten, FoodTraits.None)));
        Assert.Equal(
            "Enthält viel Laktose und setzt Histamin frei.",
            De.Reason(Flag(mechanisms: ["HistamineLiberator"], lactose: "High"), new Concerns(true, true, FoodTraits.None, FoodTraits.None)));
    }

    [Fact]
    public void Reason_Salicylates_SaysTheDataIsLessCertain()
    {
        var certain = De.Reason(Flag(name: "Zimt"), new Concerns(false, false, FoodTraits.Salicylates, FoodTraits.None));
        var uncertain = De.Reason(Flag(name: "Thymian"), new Concerns(false, false, FoodTraits.None, FoodTraits.Salicylates));
        var other = De.Reason(Flag(name: "Senf"), new Concerns(false, false, FoodTraits.Mustard, FoodTraits.None));
        var both = De.Reason(Flag(name: "Curry"), new Concerns(false, false, FoodTraits.Salicylates | FoodTraits.Celery, FoodTraits.Mustard));

        Assert.Equal("Enthält Salicylate. Salicylatwerte schwanken je nach Sorte und Reife.", certain);
        Assert.Equal("Kann Salicylate enthalten. Salicylatwerte schwanken je nach Sorte und Reife.", uncertain);
        Assert.DoesNotContain("Salicylat", other, StringComparison.Ordinal);
        Assert.Equal("Enthält Sellerie und Salicylate, kann Senf enthalten. Salicylatwerte schwanken je nach Sorte und Reife.", both);
    }

    [Fact]
    public void Reason_Fodmaps_SaysTheTablesDisagree()
    {
        const string caveat = "FODMAP-Werte weichen zwischen den Tabellen ab und schwanken mit Sorte und Reife.";
        var fructans = De.Reason(Flag(name: "Zwiebel"), new Concerns(false, false, FoodTraits.Fructans, FoodTraits.None));
        var mayGos = De.Reason(Flag(name: "Bohnen"), new Concerns(false, false, FoodTraits.None, FoodTraits.Gos));
        var fructose = De.Reason(Flag(name: "Honig"), new Concerns(false, false, FoodTraits.Fructose, FoodTraits.None));
        var both = De.Reason(Flag(name: "Apfel"), new Concerns(false, false, FoodTraits.Salicylates | FoodTraits.Sorbitol, FoodTraits.None));

        Assert.Equal($"Enthält Fruktane. {caveat}", fructans);
        Assert.EndsWith($" {caveat}", mayGos, StringComparison.Ordinal);
        Assert.DoesNotContain("FODMAP", fructose, StringComparison.Ordinal);
        Assert.Equal(1, both.Split("Salicylatwerte").Length - 1);
        Assert.EndsWith($"Salicylatwerte schwanken je nach Sorte und Reife. {caveat}", both, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("defining", "Kein Ersatz")]
    [InlineData("garnish", "Weglassen")]
    [InlineData("supporting", "Weglassen oder sparsam")]
    public void ShortAction_WithoutSwap_MatchesThePanel(string role, string expected) =>
        Assert.Equal(expected, De.ShortAction(Flag(role: role)));

    [Fact]
    public void ShortAction_LabelCheck_IsNotShownAsASwap()
    {
        var label = new SubstitutionDto("Senf", "Any", "Equivalent", "Etikett", LabelCheck: true);
        var real = new SubstitutionDto("laktosefreie Sahne", "Any", "Equivalent", "");

        Assert.Equal("Etikett prüfen", De.ShortAction(Flag(sub: label)));
        Assert.False(FlagText.HasSwap(Flag(sub: label)));
        Assert.Equal("laktosefreie Sahne", De.ShortAction(Flag(sub: real)));
        Assert.True(FlagText.HasSwap(Flag(sub: real)));
    }

    [Theory]
    [InlineData("defining", "Trägt das Gericht, kein Ersatz bekannt.")]
    [InlineData("garnish", "Nur Deko: einfach weglassen.")]
    [InlineData("supporting", "Weglassen oder sparsam verwenden.")]
    public void WithoutSwap_DependsOnRole(string role, string expected) =>
        Assert.Equal(expected, De.WithoutSwap(Flag(role: role)));

    [Fact]
    public void WithoutSwap_IsNull_WhenASubstitutionIsShown()
    {
        var sub = new SubstitutionDto("laktosefreie Sahne", "Any", "Equivalent", "");

        Assert.Null(De.WithoutSwap(Flag(sub: sub)));
        Assert.False(FlagText.Blocks(Flag(sub: sub)));
        Assert.True(FlagText.Blocks(Flag()));
    }

    [Fact]
    public void SwapDetail_OnlyContextAndTasteWarning()
    {
        Assert.Null(De.SwapDetail(new SubstitutionDto("x", "Any", "Equivalent", "")));
        Assert.Equal("zum Anbraten, schmeckt anders", De.SwapDetail(new SubstitutionDto("x", "Searing", "Noticeable", "")));
    }

    [Fact]
    public void IngredientMarks_MatchDisplayNameToCanonicalLine()
    {
        RecipeIngredientDto[] lines =
        [
            new("400 g Kartoffeln", "kartoffel", 400, "g", "defining"),
            new("200 ml Sahne", "sahne", 200, "ml", "supporting"),
        ];
        var cream = Flag(name: "Sahne (Rahm)");

        var marks = IngredientMarks.Match(lines, [cream]);

        Assert.Null(marks[0]);
        Assert.Same(cream, marks[1]);
    }

    [Fact]
    public void IngredientMarks_MarksNothing_WhenAFlagFindsNoLine()
    {
        RecipeIngredientDto[] lines =
        [
            new("2 Eier", "ei", 2, null, "defining"),
            new("200 ml Sahne", "sahne", 200, "ml", "supporting"),
        ];

        var marks = IngredientMarks.Match(lines, [Flag(name: "Eier (Huhn)"), Flag(name: "Sahne (Rahm)")]);

        Assert.Equal(2, marks.Count);
        Assert.All(marks, Assert.Null);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(0.0, null)]
    [InlineData(0.4, 0)]
    [InlineData(7.6, 8)]
    [InlineData(49.4, 49)]
    [InlineData(62.0, 60)]
    [InlineData(63.0, 65)]
    public void RoundedGrams_ReadsAsAnEstimate(double? grams, int? expected) =>
        Assert.Equal(expected, FlagText.RoundedGrams((decimal?)grams));

    [Fact]
    public void Amount_NamesGramsPerServing_OnlyWhenKnown()
    {
        var en = Texts.For(UiLanguage.English);

        Assert.Equal("etwa 8 g pro Portion", De.Amount(Flag() with { Grams = 7.6m }));
        Assert.Equal("under 1 g per serving", en.Amount(Flag() with { Grams = 0.3m }));
        Assert.Null(De.Amount(Flag()));
    }
}
