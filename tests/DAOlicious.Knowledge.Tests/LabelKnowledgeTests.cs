using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>What the full ingredient list of a product answers that a recipe line does not (<see cref="LabelKnowledge"/>).</summary>
public class LabelKnowledgeTests
{
    /// <summary>Rates the histamine of flavourings and yeast extract, as the full list does.</summary>
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(
        $"[{string.Join(',', new[] { "aroma", "aromen", "natürliches aroma", "hefeextrakt" }.Select(Entry))}]", "[]"));

    private static readonly LabelKnowledge Label = new(Kb);

    private static string Entry(string name) =>
        $$"""{ "name": "{{name}}", "canonical_name": "{{name}}", "category": "Other", "class": "Uncertain", "mechanisms": [], "freshness_dependent": false }""";

    private static KnowledgeGap OnLabel(string printed) => Label.GapOf(NameOf(printed), printed);

    /// <summary>The parser names the line before the ingest writes its lactose-free mark behind it.</summary>
    private static string NameOf(string printed) => printed.Replace(" (laktosefrei)", string.Empty, StringComparison.Ordinal).ToLowerInvariant();

    [Theory]
    [InlineData("Aroma")]
    [InlineData("Aromen")]
    [InlineData("natürliches Aroma")]
    [InlineData("Natürliches Vanillearoma")]
    [InlineData("Vanille-Aroma")]
    [InlineData("Raucharoma")]
    [InlineData("natürliches Zitronenaroma mit anderen natürlichen Aromen")]
    [InlineData("Aroma (laktosefrei)")] // the ingest's mark on a lactose-free product
    public void AFlavouring_LeavesOpenOnlyWhatALabelNeedNotName(string printed)
    {
        Assert.Equal(KnowledgeGap.Allergens, Kb.GapOf(NameOf(printed), printed));
        Assert.Equal(KnowledgeGap.Unlabelled, OnLabel(printed));
    }

    [Theory]
    [InlineData("Hefeextrakt")]
    [InlineData("Hefe-Extrakt")]
    [InlineData("Hefeextraktpulver")]
    [InlineData("Bio-Hefeextrakt")]
    [InlineData("Hefeextrakt (laktosefrei)")]
    public void YeastExtractWithoutANamedAllergen_IsChecked(string printed)
    {
        Assert.Equal(KnowledgeGap.Allergens, Kb.GapOf(NameOf(printed), printed));
        Assert.Equal(KnowledgeGap.None, OnLabel(printed));
    }

    [Theory]
    [InlineData("Nougataroma")] // the name says enough for a label, but the lists do not know it
    [InlineData("Bratenaroma")]
    [InlineData("Aroma XY")]
    [InlineData("Hefeextrakt XY")]
    [InlineData("Würzmischung mit Aroma")]
    public void AnyOtherWord_KeepsTheGapOfTheList(string printed) =>
        Assert.Equal(Kb.GapOf(NameOf(printed), printed), OnLabel(printed));

    [Theory]
    [InlineData("aroma", "Aroma XY")] // a word the parser dropped may be the allergen
    [InlineData("hefeextrakt", "Hefeextrakt XY")]
    public void AWordOnlyTheLabelHas_KeepsTheAllergensOpen(string canonical, string printed) =>
        Assert.Equal(KnowledgeGap.Allergens, Label.GapOf(canonical, printed));

    [Theory]
    [InlineData("Aroma enthält Milch", FoodTraits.Milk)]
    [InlineData("Hefeextrakt aus Gerste", FoodTraits.Gluten)]
    [InlineData("Haselnussaroma", FoodTraits.Hazelnut)]
    public void ANamedAllergen_IsRatedAsBefore(string printed, FoodTraits trait) =>
        Assert.True(Label.LookupProfile(printed.ToLowerInvariant(), printed)?.Contains.HasFlag(trait));
}
