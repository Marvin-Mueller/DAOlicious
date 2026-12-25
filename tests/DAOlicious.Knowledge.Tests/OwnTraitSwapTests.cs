using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// A swap from traits.json replaces one food of a line, so it settles only what no other food of the
/// line brings: coconut aminos for the soy sauce leave the tofu on the plate.
/// </summary>
public class OwnTraitSwapTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("sojasauce mit tofu", "2 EL Sojasauce mit Tofu", FoodTraits.Soy)]
    [InlineData("tofu und sojasauce", "Tofu und Sojasauce", FoodTraits.Soy)]
    [InlineData("hummus und tahini", "Hummus und Tahini", FoodTraits.Sesame)]
    [InlineData("butter und quark", "Butter und Quark", FoodTraits.Milk)]
    [InlineData("milch und buttermilch", "Milch und Buttermilch", FoodTraits.Milk)]
    [InlineData("butter mit parmesan", "100 g Butter mit Parmesan", FoodTraits.Milk)]
    [InlineData("butter ohne salz mit joghurt", "Butter ohne Salz plus 100 g Joghurt", FoodTraits.Milk)]
    [InlineData("rinderbrühe und rindfleisch", "Rinderbrühe und Rindfleisch", FoodTraits.Meat)]
    [InlineData("käse und gouda", "Käse und Gouda", FoodTraits.AnimalRennet)]
    // Bread may hold milk, which its label says and no plant butter changes.
    [InlineData("brot mit butter", "2 Scheiben Brot mit Butter", FoodTraits.Milk)]
    [InlineData("soba mit sojasauce", "200 g Soba mit Sojasauce", FoodTraits.Gluten)]
    [InlineData("sojasauce und soba", "Sojasauce und Soba", FoodTraits.Gluten)]
    [InlineData("brot ohne hefe mit gerste", "Brot ohne Hefe plus 100 g Gerste", FoodTraits.Gluten)]
    [InlineData("brot ohne hefe mit gerste", "Brot ohne Hefe plus 1 Dose Gerste", FoodTraits.Gluten)]
    [InlineData("brot mit salz und gerste", "Brot mit Salz plus 100 g Gerste", FoodTraits.Gluten)]
    [InlineData("brot mit nüssen und gerste", "Brot mit Nüssen plus 100 g Gerste", FoodTraits.Gluten)]
    [InlineData("butter und scheiben vom gouda", "Butter und Scheiben vom Gouda", FoodTraits.Milk)]
    [InlineData("butter und stücke von parmesan", "Butter und Stücke von Parmesan", FoodTraits.Milk)]
    [InlineData("butter und als topping käse", "Butter und als Topping Käse", FoodTraits.Milk)]
    [InlineData("sojasauce und würfel vom tofu", "Sojasauce und Würfel vom Tofu", FoodTraits.Soy)]
    [InlineData("käse und pesto", "Käse, Pesto", FoodTraits.AnimalRennet)]
    [InlineData("käse und gouda", "Käse, jung, und Gouda", FoodTraits.AnimalRennet)]
    [InlineData("fleisch und gulasch", "Fleisch und Gulasch", FoodTraits.Meat)]
    [InlineData("fleisch und rinderbrühe", "Fleisch, Rinderbrühe", FoodTraits.Meat)]
    [InlineData("wurst und salami", "200 g Wurst, 100 g Salami", FoodTraits.Meat)]
    [InlineData("wurst und salami und chorizo", "Wurst, Salami und 100 g Chorizo", FoodTraits.Meat)]
    [InlineData("fleisch und gulasch und rinderbrühe", "Fleisch, Gulasch und Rinderbrühe", FoodTraits.Meat)]
    [InlineData("brot und butter und käse", "Brot (milchfrei) und Butter und Käse", FoodTraits.Milk)]
    // An animal with an amount or a "mit" in front is a food next to the broth, and so is a cut of it next to the mince.
    [InlineData("brühe vom rind und 1 huhn", "500 ml Brühe vom Rind und 1 Huhn", FoodTraits.Meat)]
    [InlineData("brühe vom rind und hähnchen", "500 ml Brühe vom Rind und 500 g Hähnchen", FoodTraits.Meat)]
    [InlineData("brühe vom rind mit hähnchen", "500 ml Brühe vom Rind mit Hähnchen", FoodTraits.Meat)]
    [InlineData("brühe vom rind und ein ganzes huhn", "Brühe vom Rind und ein ganzes Huhn", FoodTraits.Meat)]
    [InlineData("hackfleisch vom rind und filet vom schwein", "Hackfleisch vom Rind und Filet vom Schwein", FoodTraits.MammalMeat)]
    [InlineData("hackfleisch vom rind und schweinebauch", "Hackfleisch vom Rind und Schweinebauch", FoodTraits.MammalMeat)]
    [InlineData("schwein und hackfleisch vom rind", "Schwein und Hackfleisch vom Rind", FoodTraits.MammalMeat)]
    [InlineData("rindfleisch und rinderbrühe", "Rindfleisch, Rinderbrühe", FoodTraits.Meat)]
    [InlineData("rindfleisch und rindersalami", "Rindfleisch, Rindersalami", FoodTraits.Meat)]
    [InlineData("rindfleisch und speck", "Rindfleisch, Speck", FoodTraits.Meat)]
    [InlineData("goudakäse und parmesan", "Goudakäse, Parmesan", FoodTraits.AnimalRennet)]
    // A vegan sausage may be made of soy.
    [InlineData("wurst und sojasauce", "Wurst (vegan) und Sojasauce", FoodTraits.Soy)]
    public void ASwapForOneFood_LeavesTheOther(string canonical, string raw, FoodTraits avoided) =>
        Assert.Null(ChosenFor(canonical, raw, avoided));

    /// <summary>The name keeps the meat only, but the swap is for the fat or filling the line names next to it.</summary>
    [Theory]
    [InlineData("hackfleisch", "500 g Hackfleisch, 2 EL Schmalz", FoodTraits.Meat)]
    [InlineData("rehrücken", "Rehrücken, in Entenfett gebraten", FoodTraits.Meat)]
    [InlineData("rehrücken", "Rehrücken (in Entenfett gebraten)", FoodTraits.Meat)]
    [InlineData("rehrücken", "Rehrücken (mit Schinken umwickelt)", FoodTraits.Meat)]
    [InlineData("rehrücken", "Rehrücken, mit Salami gespickt", FoodTraits.Meat)]
    [InlineData("rehrücken", "Rehrücken (in Speck angebraten)", FoodTraits.Meat)]
    [InlineData("rindsleber", "Rindsleber, in Schmalz gebraten", FoodTraits.Meat)]
    [InlineData("rindsleber", "Rindsleber (in Schmalz gebraten)", FoodTraits.Meat)]
    [InlineData("mozzarella", "Mozzarella (in Butter gebraten)", FoodTraits.Milk)]
    [InlineData("rehrücken", "Rehrücken (mit Rinder Filet gefüllt)", FoodTraits.Meat)]
    [InlineData("lammgigot", "Lammgigot, mit Salami gespickt", FoodTraits.Meat)]
    // The other way round: the name keeps the food to swap and drops the other one.
    [InlineData("schmalz", "2 EL Schmalz, 500 g Rindsleber", FoodTraits.Meat)]
    [InlineData("rindsleber", "500 g Rindsleber, 2 EL Schmalz", FoodTraits.Meat)]
    [InlineData("schinken", "100 g Schinken, 500 g Rindsleber", FoodTraits.Meat)]
    [InlineData("rindsleber und schinken", "500 g Rindsleber, 100 g Schinken", FoodTraits.Meat)]
    [InlineData("schinken", "Schinken (mit Leber gefüllt)", FoodTraits.Meat)]
    [InlineData("schinken", "Schinken, Coppa", FoodTraits.Meat)]
    [InlineData("coppa und schinken", "Coppa, Schinken", FoodTraits.Meat)]
    [InlineData("salami", "Salami, Landjäger", FoodTraits.Meat)]
    [InlineData("landjäger und salami", "Landjäger, Salami", FoodTraits.Meat)]
    [InlineData("salami", "Salami, Coppa", FoodTraits.Meat)]
    [InlineData("rindsfilet", "Rindsfilet, Entenleber", FoodTraits.Meat)]
    [InlineData("entenleber und rindsfilet", "Entenleber, Rindsfilet", FoodTraits.Meat)]
    [InlineData("rindsfilet", "Rindsfilet (mit Gänseleber)", FoodTraits.Meat)]
    [InlineData("lammfleisch", "Lammfleisch, Lammleber", FoodTraits.Meat)]
    [InlineData("lammleber und lammfleisch", "Lammleber, Lammfleisch", FoodTraits.Meat)]
    [InlineData("schweinsragout", "Schweinsragout (mit Leber)", FoodTraits.Meat)]
    [InlineData("speck", "Speck, Rindsleber", FoodTraits.Meat)]
    // The name keeps both foods as one.
    [InlineData("rehrücken - schmalz", "Rehrücken - Schmalz", FoodTraits.Meat)]
    [InlineData("schmalz - rehrücken", "Schmalz - Rehrücken", FoodTraits.Meat)]
    [InlineData("rehrücken – schmalz", "Rehrücken – Schmalz zum Anbraten", FoodTraits.Meat)]
    [InlineData("rindsleber auf schinken", "Rindsleber auf Schinken", FoodTraits.Meat)]
    [InlineData("schinken auf rindsleber", "Schinken auf Rindsleber", FoodTraits.Meat)]
    [InlineData("salami | coppa", "Salami | Coppa", FoodTraits.Meat)]
    [InlineData("schinken. 500 g leber", "Schinken. 500 g Leber", FoodTraits.Meat)]
    // A purpose or something left out in front of the second food.
    [InlineData("rindsfilet", "1 Rindsfilet, für die Füllung 100 g Entenleber", FoodTraits.Meat)]
    [InlineData("rindsfilet", "1 Rindsfilet, für die Füllung: 100 g Kalbsleber", FoodTraits.Meat)]
    [InlineData("rindsfilet", "1 rindsfilet, für die füllung entenleber", FoodTraits.Meat)]
    [InlineData("entenleber", "100 g Entenleber für die Füllung, 1 Rindsfilet", FoodTraits.Meat)]
    [InlineData("schinken", "Schinken, für die Sauce 200 g Rindsleber", FoodTraits.Meat)]
    [InlineData("rindsleber", "200 g Rindsleber, für die Sauce 100 g Schinken", FoodTraits.Meat)]
    [InlineData("rindsleber", "500 g Rindsleber, für die Pfanne 2 EL Schmalz", FoodTraits.Meat)]
    [InlineData("schmalz", "2 EL Schmalz für die Pfanne, 500 g Rindsleber", FoodTraits.Meat)]
    [InlineData("lammgigot", "1 Lammgigot, ohne Knochen mit Lammleber gefüllt", FoodTraits.Meat)]
    [InlineData("lammleber", "Lammleber, ohne Haut mit Lammgigot", FoodTraits.Meat)]
    [InlineData("rindsfilet", "Rindsfilet, zum Servieren Entenleber", FoodTraits.Meat)]
    [InlineData("entenleber", "Entenleber, zum Servieren Rindsfilet", FoodTraits.Meat)]
    [InlineData("rindsfilet", "Rindsfilet, zum Garnieren Entenleber", FoodTraits.Meat)]
    [InlineData("schinken", "Schinken, zum Servieren Ente", FoodTraits.Meat)]
    [InlineData("salami", "Salami zum Kochen und Ente zum Garnieren", FoodTraits.Meat)]
    [InlineData("rindfleisch für 4 personen 200 g entenleber", "Rindfleisch für 4 Personen 200 g Entenleber", FoodTraits.Meat)]
    [InlineData("rindsfilet", "Rindsfilet, Füllung (z. B. Kalbsleber)", FoodTraits.Meat)]
    [InlineData("coppa", "Coppa, mit Füllung von Rindfleisch", FoodTraits.Meat)]
    // The swap is for the note only, and the named food has none.
    [InlineData("coppa", "Coppa (Rindfleisch)", FoodTraits.Meat)]
    [InlineData("rindsleber", "Rindsleber (Schweinefleisch, Rindfleisch)", FoodTraits.Meat)]
    // Bones next to something that is no meat, or bought on their own.
    [InlineData("kartoffel", "Kartoffeln mit Knochen, in Schmalz gebraten", FoodTraits.Meat)]
    [InlineData("rindfleisch", "Rindfleisch, Markknochen", FoodTraits.Meat)]
    // A note in front of the second food does not hide it.
    [InlineData("schinken", "Schinken (Schweinefleisch), Rindsleber", FoodTraits.Meat)]
    [InlineData("schinken", "Schinken (100 % Schweinefleisch, Leber)", FoodTraits.Meat)]
    [InlineData("rindsfilet", "Rindsfilet, Knochen auslösen und mit Entenleber füllen", FoodTraits.Meat)]
    [InlineData("rindsfilet", "Rindsfilet, in Steaks geschnitten, Entenleber", FoodTraits.Meat)]
    [InlineData("lammgigot", "Lammgigot, Innereien entfernt, mit Lammleber gefüllt", FoodTraits.Meat)]
    [InlineData("lammgigot", "Lammgigot (Rehrücken)", FoodTraits.Meat)]
    [InlineData("hackfleisch", "Hackfleisch (100 % Rindfleisch), 100 g Rindsleber", FoodTraits.Meat)]
    [InlineData("joghurt", "200 g Joghurt (3,5 % Fett), 100 g Quark", FoodTraits.Milk)]
    [InlineData("rindsfilet umhüllt von coppa", "Rindsfilet umhüllt von Coppa", FoodTraits.Meat)]
    [InlineData("rindsfilet umgeben von coppa", "Rindsfilet umgeben von Coppa", FoodTraits.Meat)]
    [InlineData("rindsfilet in coppa gewickelt", "Rindsfilet in Coppa gewickelt", FoodTraits.Meat)]
    public void ASwapForAFoodTheNameLeavesOut_KeepsTheNamedOne(string canonical, string raw, FoodTraits avoided) =>
        Assert.Null(ChosenFor(canonical, raw, avoided));

    [Theory]
    [InlineData("schweinefleisch", "500 g Schweinefleisch, 2 EL Schmalz zum Anbraten", "Fester Tofu")]
    [InlineData("rindfleisch", "Rindfleisch (in Schmalz angebraten)", "Fester Tofu")]
    [InlineData("rindfleisch", "500 g Rindfleisch, in Schmalz angebraten", "Fester Tofu")]
    [InlineData("lammgigot", "Lammgigot (in Schmalz angebraten)", "Fester Tofu")]
    [InlineData("kartoffel", "Kartoffeln, in Schmalz gebraten", "Kokosfett")]
    [InlineData("kohl", "Kohl (in Entenfett geschmort)", "Kokosfett")]
    public void AFoodTheNameLeavesOut_KeepsTheSwapOfTheMeat(string canonical, string raw, string expected) =>
        Assert.Equal(expected, ChosenFor(canonical, raw, FoodTraits.Meat)?.ToDisplay);

    /// <summary>The bracket or the comma names the kind of the food in front, so one swap replaces both.</summary>
    [Theory]
    [InlineData("fett", "200 g Fett (Butter)", FoodTraits.Milk)]
    [InlineData("fett", "Fett, z. B. Schmalz", FoodTraits.Meat)]
    [InlineData("schinken", "Schinken (Kochschinken)", FoodTraits.Meat)]
    [InlineData("käse", "Käse (Gouda)", FoodTraits.AnimalRennet)]
    [InlineData("schinken", "Schinken (Prosciutto)", FoodTraits.Meat)]
    [InlineData("schinken", "Schinken (vom Schwein)", FoodTraits.Meat)]
    [InlineData("fett", "Fett (Schmalz)", FoodTraits.Meat)]
    [InlineData("wurst", "Wurst (Salami)", FoodTraits.Meat)]
    [InlineData("ente", "Ente (Entenbrust)", FoodTraits.Meat)]
    [InlineData("gulasch", "Gulasch (z. B. vom Rind)", FoodTraits.Meat)]
    // Words in the line that name no second food.
    [InlineData("frischkäse", "Frischkäse (Doppelrahmstufe)", FoodTraits.Milk)]
    [InlineData("frischkäse", "Frischkäse (enthält Milch)", FoodTraits.Milk)]
    [InlineData("rinderbrühe", "Rinderbrühe, zum Braten von Fleisch", FoodTraits.Meat)]
    [InlineData("kartoffel", "Kartoffeln (z. B. Kroketten)", FoodTraits.Nightshades)]
    [InlineData("teig: 100 g butter", "Teig: 100 g Butter für den Kuchen", FoodTraits.Milk)]
    [InlineData("butter für 1 kuchen", "100 g Butter für 1 Kuchen", FoodTraits.Milk)]
    [InlineData("hähnchenbrust für chicken nuggets", "Hähnchenbrust für Chicken Nuggets", FoodTraits.Meat)]
    [InlineData("wurst", "Wurst, zum Braten des Fleisches", FoodTraits.Meat)]
    // Which part of the food is meant.
    [InlineData("hähnchenschenkel", "4 Hähnchenschenkel, mit Haut und Knochen", FoodTraits.Meat)]
    [InlineData("pouletschenkel", "4 Pouletschenkel (mit Knochen)", FoodTraits.Meat)]
    [InlineData("rindfleisch", "1 kg Rindfleisch, mit Knochen", FoodTraits.Meat)]
    [InlineData("lammkeule", "1,5 kg Lammkeule, mit Knochen", FoodTraits.Meat)]
    [InlineData("lammgigot", "1 Lammgigot (mit Knochen)", FoodTraits.Meat)]
    [InlineData("lammkeule", "1 Lammkeule (vom Knochen gelöst)", FoodTraits.Meat)]
    [InlineData("lammkeule", "1 Lammkeule, Haut und Knochen entfernt", FoodTraits.Meat)]
    [InlineData("rindfleisch", "1 kg Rindfleisch, ohne Haut und Knochen", FoodTraits.Meat)]
    [InlineData("schweinefleisch", "600 g Schweinefleisch (Filet)", FoodTraits.Meat)]
    [InlineData("rindfleisch", "600 g Rindfleisch (z. B. Filet)", FoodTraits.Meat)]
    [InlineData("hähnchenbrust", "400 g Hähnchenbrust, Filet", FoodTraits.Meat)]
    [InlineData("putenbrust", "400 g Putenbrust (Filet)", FoodTraits.Meat)]
    // What the food is made of.
    [InlineData("mozzarella", "200 g Mozzarella (aus Kuhmilch)", FoodTraits.Milk)]
    [InlineData("joghurt", "200 g Joghurt (aus Kuhmilch)", FoodTraits.Milk)]
    [InlineData("joghurt", "500 g Joghurt (Vollmilch)", FoodTraits.Milk)]
    [InlineData("frischkäse", "200 g Frischkäse (aus Kuhmilch und Rahm)", FoodTraits.Milk)]
    [InlineData("butter", "250 g Butter (aus Rahm)", FoodTraits.Milk)]
    [InlineData("speck", "200 g Speck (Schweinefleisch)", FoodTraits.Meat)]
    [InlineData("wurst", "200 g Wurst (Schweinefleisch)", FoodTraits.Meat)]
    [InlineData("schinken", "Schinken (Schweinefleisch)", FoodTraits.Meat)]
    [InlineData("bratwurst", "200 g Bratwurst (vom Schwein)", FoodTraits.Meat)]
    [InlineData("bratwurst", "Bratwurst (80 % Schweinefleisch)", FoodTraits.Meat)]
    [InlineData("cervelats", "2 Cervelats (Poulet)", FoodTraits.Meat)]
    // The share or mix of the meat in mince.
    [InlineData("hackfleisch", "500 g Hackfleisch (100 % Rindfleisch)", FoodTraits.Meat)]
    [InlineData("hackfleisch", "500 g Hackfleisch (60 % Rindfleisch, 40 % Schweinefleisch)", FoodTraits.Meat)]
    [InlineData("hackfleisch", "500 g Hackfleisch (70 % mageres Rindfleisch)", FoodTraits.Meat)]
    [InlineData("hackfleisch", "500 g Hackfleisch (Rind- und Schweinefleisch)", FoodTraits.Meat)]
    [InlineData("rinderhackfleisch", "500 g Rinderhackfleisch (100 % Rindfleisch)", FoodTraits.Meat)]
    [InlineData("rindfleisch", "500 g Rindfleisch, durch den Fleischwolf gedreht", FoodTraits.Meat)]
    [InlineData("schweineschnitzel", "4 Schweineschnitzel, mit dem Fleischklopfer flach geklopft", FoodTraits.Meat)]
    [InlineData("pouletbrüstchen", "4 Pouletbrüstchen, Fleisch in Würfel geschnitten", FoodTraits.Meat)]
    [InlineData("pouletbrüstchen", "4 Pouletbrüstchen, das Fleisch in Streifen geschnitten", FoodTraits.Meat)]
    // What happens to the bones, the skin or the innards.
    [InlineData("lammkeule", "1 Lammkeule, Knochen vom Metzger auslösen lassen", FoodTraits.Meat)]
    [InlineData("lammkeule", "1 Lammkeule, Knochen herausgelöst", FoodTraits.Meat)]
    [InlineData("pouletschenkel", "4 Pouletschenkel, Haut und Knochen entfernen", FoodTraits.Meat)]
    [InlineData("hähnchenschenkel", "4 Hähnchenschenkel, Knochen auslösen", FoodTraits.Meat)]
    [InlineData("poulet", "1 Poulet, Knochen und Haut entfernt", FoodTraits.Meat)]
    [InlineData("rindfleisch", "1,2 kg Rindfleisch (Knochen mitgeben lassen)", FoodTraits.Meat)]
    [InlineData("hähnchen", "1 Hähnchen, Innereien entfernt", FoodTraits.Meat)]
    // The cut with its animal, or how the meat is cut.
    [InlineData("speck", "150 g Speck (Schweinebauch)", FoodTraits.Meat)]
    [InlineData("speck", "150 g Speck, durchwachsen, Schweinebauch", FoodTraits.Meat)]
    [InlineData("schnitzel", "4 Schnitzel (Schweinerücken)", FoodTraits.Meat)]
    [InlineData("geschnetzeltes", "600 g Geschnetzeltes (Pouletbrust)", FoodTraits.Meat)]
    [InlineData("rindfleisch", "600 g Rindfleisch, in Steaks geschnitten", FoodTraits.Meat)]
    [InlineData("rindfleisch", "600 g Rindfleisch (in Stücken, Filet)", FoodTraits.Meat)]
    // The milk behind a fat content, or in chocolate.
    [InlineData("halloumi", "200 g Halloumi (aus Schafmilch)", FoodTraits.Milk)]
    [InlineData("joghurt", "200 g Joghurt (3,5 % Fett, aus Vollmilch)", FoodTraits.Milk)]
    [InlineData("schokolade", "200 g Schokolade (Vollmilch)", FoodTraits.Milk)]
    [InlineData("kuvertüre", "200 g Kuvertüre (Vollmilch)", FoodTraits.Milk)]
    // What soy sauce and broth are made of.
    [InlineData("sojasauce", "2 EL Sojasauce (aus Sojabohnen)", FoodTraits.Soy)]
    [InlineData("sojasauce", "2 EL Sojasauce (Soja, Weizen)", FoodTraits.Soy)]
    [InlineData("sojasauce", "2 EL Sojasauce (Wasser, Sojabohnen, Weizen, Salz)", FoodTraits.Soy)]
    [InlineData("rinderbrühe", "500 ml Rinderbrühe, aus Rindsknochen", FoodTraits.Meat)]
    [InlineData("hühnerbrühe", "500 ml Hühnerbrühe (aus Suppenhuhn)", FoodTraits.Meat)]
    public void AKindTheNameLeavesOut_KeepsItsSwap(string canonical, string raw, FoodTraits avoided) =>
        Assert.NotNull(ChosenFor(canonical, raw, avoided));

    /// <summary>The milk a cheese is made of changes none of its swaps, and brings none of its own: oat drink replaces no feta.</summary>
    [Theory]
    [InlineData("feta", "200 g Feta (aus Schafmilch)")]
    [InlineData("feta", "200 g Feta (Schafmilch)")]
    [InlineData("mozzarella", "200 g Mozzarella (45 % Fett, aus Kuhmilch)")]
    [InlineData("mozzarella", "200 g Mozzarella (aus Milch, Rahm und Salz)")]
    [InlineData("halloumi", "200 g Halloumi (Kuhmilch)")]
    [InlineData("halloumi", "200 g Halloumi (aus Kuhmilch und Rahm)")]
    [InlineData("frischkäse", "200 g Frischkäse (Bio, aus Heumilch)")]
    [InlineData("frischkäse", "200 g Frischkäse für ein halbes Blech Käsekuchen")]
    public void TheMilkACheeseIsMadeOf_LeavesItsSwapsAsTheyAre(string canonical, string raw)
    {
        var plain = AllSwaps(canonical, canonical);

        Assert.Contains(plain, s => s.Traits.HasFlag(FoodTraits.Milk));
        Assert.Equal(plain, AllSwaps(canonical, raw));
    }

    [Theory]
    [InlineData("feta", "200 g Feta (aus Schafmilch) und 100 ml Schafmilch")]
    [InlineData("halloumi", "200 g Halloumi (aus Kuhmilch), 100 ml Kuhmilch")]
    [InlineData("halloumi", "200 g Halloumi (in Milch eingelegt)")]
    public void MilkBesideACheese_StaysInTheDish(string canonical, string raw) =>
        Assert.DoesNotContain(AllSwaps(canonical, raw), s => s.Traits.HasFlag(FoodTraits.Milk));

    private static List<(CookingContext Context, string Name, FoodTraits Traits)> AllSwaps(string canonical, string raw) =>
        [.. Enum.GetValues<CookingContext>().SelectMany(c => Kb.FindAll(canonical, raw, c)
            .Where(s => !s.LabelCheck)
            .Select(s => (c, s.ToDisplay, s.Fixes?.Traits ?? FoodTraits.None)))];

    [Theory]
    [InlineData("sojasauce mit tofu", "2 EL Sojasauce mit Tofu", FoodTraits.Gluten)]
    [InlineData("soba mit sojasauce", "200 g Soba mit Sojasauce", FoodTraits.Soy)]
    [InlineData("nudeln mit butter", "200 g Nudeln mit Butter", FoodTraits.Milk)]
    [InlineData("kartoffeln und butter", "Kartoffeln und Butter", FoodTraits.Milk)]
    public void ASwap_SettlesWhatOnlyItsFoodBrings(string canonical, string raw, FoodTraits avoided) =>
        Assert.NotNull(ChosenFor(canonical, raw, avoided));

    [Theory]
    [InlineData("käse und gouda", "200 g Käse, Gouda", FoodTraits.AnimalRennet)]
    [InlineData("nuss und walnuss", "100 g Nüsse, Walnüsse", FoodTraits.Walnut)]
    [InlineData("wurst und salami", "200 g Wurst, Salami", FoodTraits.Meat)]
    [InlineData("wein und weißwein", "250 ml Wein, Weißwein", FoodTraits.Alcohol)]
    [InlineData("wein und weißwein", "Wein, Weißwein, mit Säure", FoodTraits.Alcohol)]
    [InlineData("wurst und salami", "200 g Wurst, Salami, in Scheiben", FoodTraits.Meat)]
    [InlineData("wurst und salami", "Wurst, Salami, in dünnen Scheiben", FoodTraits.Meat)]
    [InlineData("wurst und chorizo", "200 g Wurst, Chorizo", FoodTraits.Meat)]
    [InlineData("wurst ca. 500 g und salami", "Wurst ca. 500 g, Salami", FoodTraits.Meat)]
    [InlineData("käse und gouda", "Käse in Scheiben, Gouda", FoodTraits.AnimalRennet)]
    [InlineData("käse und gouda", "Käse, Gouda, in Scheiben", FoodTraits.AnimalRennet)]
    [InlineData("käse und gouda", "Käse, Gouda, mit 48 % Fett", FoodTraits.AnimalRennet)]
    [InlineData("käse und emmentaler", "Käse, Emmentaler, in Würfeln", FoodTraits.AnimalRennet)]
    [InlineData("käse und parmesan", "Käse, Parmesan, in Spänen", FoodTraits.AnimalRennet)]
    [InlineData("fleisch und gulasch", "500 g Fleisch, Gulasch", FoodTraits.Meat)]
    [InlineData("fleisch und schweineschnitzel", "500 g Fleisch, Schweineschnitzel", FoodTraits.Meat)]
    [InlineData("hackfleisch vom rind und schwein", "500 g Hackfleisch vom Rind und Schwein", FoodTraits.MammalMeat)]
    [InlineData("hackfleisch vom rind und schwein", "500 g Hackfleisch vom Rind und Schwein", FoodTraits.Pork)]
    [InlineData("hackfleisch vom rind und vom schwein", "500 g Hackfleisch vom Rind und vom Schwein", FoodTraits.MammalMeat)]
    [InlineData("fleisch vom rind und schwein", "500 g Fleisch vom Rind und Schwein", FoodTraits.Meat)]
    [InlineData("gulasch vom rind und schwein", "500 g Gulasch vom Rind und Schwein", FoodTraits.Meat)]
    [InlineData("brühe vom rind und schwein", "500 ml Brühe vom Rind und Schwein", FoodTraits.Meat)]
    [InlineData("wurst und salami und chorizo", "200 g Wurst, Salami und Chorizo", FoodTraits.Meat)]
    [InlineData("käse und gouda und emmentaler", "200 g Käse, Gouda und Emmentaler", FoodTraits.AnimalRennet)]
    [InlineData("reibekäse und gouda", "200 g Reibekäse, Gouda", FoodTraits.AnimalRennet)]
    [InlineData("hackfleisch vom weiderind und schwein vom bauern", "Hackfleisch vom Weiderind und Schwein vom Bauern", FoodTraits.MammalMeat)]
    [InlineData("hackfleisch vom rind und mageren schwein ohne knochen", "Hackfleisch vom Rind und mageren Schwein ohne Knochen", FoodTraits.MammalMeat)]
    [InlineData("hackfleisch teils vom kalb und teils vom lamm", "Hackfleisch teils vom Kalb und teils vom Lamm", FoodTraits.MammalMeat)]
    [InlineData("hackfleisch 60 % vom rind und 40 % vom schwein", "Hackfleisch 60 % vom Rind und 40 % vom Schwein", FoodTraits.MammalMeat)]
    [InlineData("hackfleisch vom rind und schwein für frikadellen", "Hackfleisch vom Rind und Schwein für Frikadellen", FoodTraits.MammalMeat)]
    [InlineData("hackfleisch aus rindfleisch und schweinefleisch", "Hackfleisch aus Rind- und Schweinefleisch", FoodTraits.MammalMeat)]
    [InlineData("brühe vom angusrind und freilandschwein", "Brühe vom Angusrind und Freilandschwein", FoodTraits.Meat)]
    [InlineData("rindfleisch und roastbeef", "Rindfleisch, Roastbeef", FoodTraits.Meat)]
    [InlineData("rindfleisch und rinderfilet und rinderhüfte", "Rindfleisch, Rinderfilet und Rinderhüfte", FoodTraits.Meat)]
    [InlineData("hähnchenfleisch und hühnerbrust", "Hähnchenfleisch, Hühnerbrust", FoodTraits.Meat)]
    [InlineData("geflügelfleisch und putenschnitzel", "Geflügelfleisch, Putenschnitzel", FoodTraits.Meat)]
    [InlineData("rohwurst und salami", "Rohwurst, Salami", FoodTraits.Meat)]
    [InlineData("wurst: salami und chorizo", "Wurst: Salami und Chorizo", FoodTraits.Meat)]
    [InlineData("schnittkäse und gouda", "Schnittkäse, Gouda", FoodTraits.AnimalRennet)]
    [InlineData("sojasauce und tamari", "2 EL Sojasauce, Tamari", FoodTraits.Gluten)]
    [InlineData("rindfleisch in streifen vom rind", "Rindfleisch in Streifen vom Rind", FoodTraits.Meat)]
    [InlineData("milch und für den cremigen milchreis", "Milch, für den cremigen Milchreis", FoodTraits.Milk)]
    [InlineData("blätterteig mit butter", "1 Rolle Blätterteig mit Butter", FoodTraits.Milk)]
    [InlineData("milch und für den milchreis", "250 ml Milch, für den Milchreis", FoodTraits.Milk)]
    [InlineData("mehl für den hefeteig mit milch", "Mehl für den Hefeteig mit Milch", FoodTraits.Milk)]
    [InlineData("parmesansauce und joghurt-sauce", "Parmesan- und Joghurt-Sauce", FoodTraits.AnimalRennet)]
    [InlineData("butter und butter", "Butter und Butter", FoodTraits.Milk)]
    [InlineData("sojasauce mit weizen", "2 EL Sojasauce mit Weizen", FoodTraits.Gluten)]
    [InlineData("brot mit gerste", "Brot mit Gerste", FoodTraits.Gluten)]
    [InlineData("brot mit salz und gerste", "Brot mit Salz und Gerste", FoodTraits.Gluten)]
    public void OneFoodNamedTwice_KeepsItsSwap(string canonical, string raw, FoodTraits avoided) =>
        Assert.NotNull(ChosenFor(canonical, raw, avoided));

    [Theory]
    [InlineData("brot mit butter", "2 Scheiben Brot (milchfrei) mit Butter")]
    [InlineData("brot mit butter", "Brot (vegan) mit Butter")]
    [InlineData("milchfreies brot mit butter", "milchfreies Brot mit Butter")]
    [InlineData("schokolade und butter", "Schokolade (vegan) und Butter")]
    [InlineData("milchfreie schokolade und butter", "milchfreie Schokolade und Butter")]
    public void AFoodTheLineFreesOfTheTrait_BringsNothing(string canonical, string raw) =>
        Assert.Equal("Pflanzenbutter (Block)", ChosenFor(canonical, raw, FoodTraits.Milk)?.ToDisplay);

    /// <summary>The word tells the bread from the butter beside it, and takes the milk out of no line.</summary>
    [Theory]
    [InlineData("milchfreie butter", "milchfreie (oder normale) Butter")]
    [InlineData("butter", "Butter, milchfrei oder normal")]
    [InlineData("butter", "Butter, möglichst milchfrei")]
    [InlineData("vegane oder normale butter", "vegane oder normale Butter")]
    public void ALineThatAllowsThePlainFood_KeepsItsMilk(string canonical, string raw) =>
        Assert.Equal(FoodTraits.Milk, TraitsOf(canonical, raw) & FoodTraits.Milk);

    [Theory]
    [InlineData("brot mit butter", "Brot (möglichst milchfrei) mit Butter")]
    [InlineData("milchfreies brot mit butter", "fast milchfreies Brot mit Butter")]
    [InlineData("brot mit butter", "Brot (milchfrei oder normal) mit Butter")]
    [InlineData("milchfreies brot und butter und quark", "milchfreies Brot, Butter und Quark")]
    public void AFoodThatMayStillHoldMilk_KeepsItOnTheLine(string canonical, string raw) =>
        Assert.Null(ChosenFor(canonical, raw, FoodTraits.Milk));

    /// <summary>The muesli may hold walnuts too, so no nut settles the walnut of the line.</summary>
    [Fact]
    public void AMixtureThatMayHoldTheNut_KeepsItOnTheLine() =>
        Assert.All(
            Kb.FindAll("müsli und walnuss", "Müsli, Walnüsse", CookingContext.Any).Where(s => !s.LabelCheck),
            s => Assert.False(s.Fixes?.Traits.HasFlag(FoodTraits.Walnut) ?? false));

    private static FoodTraits TraitsOf(string canonical, string raw) =>
        Kb.LookupProfile(canonical, raw) is { } profile ? profile.Contains : FoodTraits.None;

    /// <summary>The swap for the person; "check the label" is none.</summary>
    private static Substitution? ChosenFor(string canonical, string raw, FoodTraits avoided)
    {
        var settings = new IntoleranceSettings(false, false, true) with { Avoid = avoided };
        var line = new RecipeIngredient(raw, canonical, null, StructuralRole.Supporting, CookingContext.Any);
        var flag = new RecipeScorer(Kb, Kb).Score([line], settings).Flags.Single();
        return VerdictRule.ChooseSubstitution(flag, [settings]) is { LabelCheck: false } swap ? swap : null;
    }
}
