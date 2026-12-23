using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// "Pilz-/Kräuterschmandsauce" is written out as two sauces with sour cream
/// (ingest/daolicious_ingest/suspended_compounds.py, which has the same names in its test). Each is
/// offered as a pick, so each has to carry the dairy.
/// </summary>
public class SharedDairyTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    public static TheoryData<string> Dairy() =>
    [
        "milch", "sahne", "rahm", "sauerrahm", "schmand", "quark", "frischkäse", "ricotta", "mascarpone",
        "mozzarella", "hüttenkäse", "joghurt", "kefir", "buttermilch", "kondensmilch", "molke", "butter",
        "käse", "hartkäse", "parmesan", "gouda", "emmentaler", "gruyère", "edamer", "manchego", "cheddar",
        "ghee", "obers", "topfen", "skyr", "burrata", "feta", "halloumi", "pecorino", "sbrinz", "greyerzer",
        "vacherin", "camembert", "raclette", "appenzeller", "tilsiter", "fontina", "taleggio", "provolone",
        "scamorza", "reblochon", "gorgonzola", "roquefort", "paneer", "bechamel", "hollandaise", "bearnaise",
    ];

    [Theory]
    [MemberData(nameof(Dairy))]
    public void NoPick_IsFreeOfTheSharedDairy(string dairy)
    {
        string[] names =
        [
            $"pilz{dairy}sauce", $"kräuter{dairy}sauce", $"pilz{dairy}suppe",
            $"pilz{dairy}cremesauce", $"pilz{dairy}cremesoße", $"pilz{dairy}cremesuppe",
        ];
        foreach (var name in names)
        {
            var profile = Kb.LookupProfile(name, name);
            Assert.NotNull(profile);
            Assert.True(profile.Contains.HasFlag(FoodTraits.Milk), name);
            Assert.NotEqual(LactoseLoad.None, profile.Lactose.Load);
        }
    }

    [Theory]
    [InlineData("soja")]
    [InlineData("reis")]
    [InlineData("hafer")]
    [InlineData("kokos")]
    public void APlantCream_StaysOne_InASauceOrSoup(string plant)
    {
        foreach (var dish in (string[])["", "sauce", "soße", "suppe", "cremesauce", "cremesoße", "cremesuppe"])
        {
            var name = $"{plant}obers{dish}";
            var profile = Kb.LookupProfile(name, name);
            Assert.False(profile?.Contains.HasFlag(FoodTraits.Milk) ?? false, name);
            Assert.Equal(LactoseLoad.None, profile?.Lactose.Load ?? LactoseLoad.None);
        }
    }
}
