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

    [Theory]
    [InlineData("aroma", "Aroma")]
    [InlineData("aromen", "Aromen")]
    [InlineData("natürliches aroma", "natürliches Aroma")]
    [InlineData("natürliches vanillearoma", "Natürliches Vanillearoma")]
    [InlineData("vanille-aroma", "Vanille-Aroma")]
    [InlineData("raucharoma", "Raucharoma")]
    [InlineData("natürliches zitronenaroma mit anderen natürlichen aromen", "natürliches Zitronenaroma mit anderen natürlichen Aromen")]
    [InlineData("aroma", "Aroma (laktosefrei)")] // the ingest's mark on a lactose-free product
    public void AFlavouring_LeavesOpenOnlyWhatALabelNeedNotName(string canonical, string printed)
    {
        Assert.Equal(KnowledgeGap.Allergens, Kb.GapOf(canonical, printed));
        Assert.Equal(KnowledgeGap.Unlabelled, Label.GapOf(canonical, printed));
    }

    [Theory]
    [InlineData("hefeextrakt", "Hefeextrakt")]
    [InlineData("hefe-extrakt", "Hefe-Extrakt")]
    [InlineData("hefeextraktpulver", "Hefeextraktpulver")]
    [InlineData("bio-hefeextrakt", "Bio-Hefeextrakt")]
    [InlineData("hefeextrakt", "Hefeextrakt (laktosefrei)")]
    public void YeastExtractWithoutANamedAllergen_LeavesOpenOnlyWhatALabelNeedNotName(string canonical, string printed)
    {
        Assert.Equal(KnowledgeGap.Allergens, Kb.GapOf(canonical, printed));
        Assert.Equal(KnowledgeGap.Unlabelled, Label.GapOf(canonical, printed));
    }

    [Theory]
    [InlineData("nougataroma", "Nougataroma")] // the name says enough for a label, but the lists do not know it
    [InlineData("bratenaroma", "Bratenaroma")]
    [InlineData("aroma xy", "Aroma XY")]
    [InlineData("hefeextrakt xy", "Hefeextrakt XY")]
    [InlineData("würzmischung mit aroma", "Würzmischung mit Aroma")]
    public void AnyOtherWord_KeepsTheGapOfTheList(string canonical, string printed) =>
        Assert.Equal(Kb.GapOf(canonical, printed), Label.GapOf(canonical, printed));

    [Theory]
    [InlineData("aroma", "Aroma XY")] // a word the parser dropped may be the allergen
    [InlineData("hefeextrakt", "Hefeextrakt XY")]
    public void AWordOnlyTheLabelHas_KeepsTheAllergensOpen(string canonical, string printed) =>
        Assert.Equal(KnowledgeGap.Allergens, Label.GapOf(canonical, printed));

    [Theory]
    [InlineData("aroma enthält milch", "Aroma enthält Milch", FoodTraits.Milk)]
    [InlineData("hefeextrakt aus gerste", "Hefeextrakt aus Gerste", FoodTraits.Gluten)]
    [InlineData("haselnussaroma", "Haselnussaroma", FoodTraits.Hazelnut)]
    public void ANamedAllergen_IsRatedAsBefore(string canonical, string printed, FoodTraits trait) =>
        Assert.True(Label.LookupProfile(canonical, printed)?.Contains.HasFlag(trait));
}
