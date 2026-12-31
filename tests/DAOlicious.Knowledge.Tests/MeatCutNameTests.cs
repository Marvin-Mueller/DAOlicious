using System.Globalization;
using DAOlicious.Domain;
using DAOlicious.Knowledge;

namespace DAOlicious.Knowledge.Tests;

/// <summary>Everyday names of fresh cuts take the entry of their animal, and what the line says about keeping them still counts.</summary>
public sealed class MeatCutNameTests
{
    /// <summary>Made-up classes, only different where a test has to tell the entries apart.</summary>
    private const string SighiFixture = """
        [
          { "name": "Rindfleisch", "canonical_name": "rindfleisch frisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Schweinefleisch", "canonical_name": "schweinefleisch frisch", "category": "MeatEggs", "class": "Uncertain", "mechanisms": [], "freshness_dependent": true },
          { "name": "Kalbfleisch", "canonical_name": "kalbfleisch frisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Schaffleisch", "canonical_name": "schaffleisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Geflügel", "canonical_name": "geflügelfleisch frisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Kotelett", "canonical_name": "kotelette", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Reh", "canonical_name": "rehfleisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Butter", "canonical_name": "butter", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Kochschinken", "canonical_name": "kochschinken", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Speck", "canonical_name": "speck", "category": "MeatEggs", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Dry aged", "canonical_name": "dry aged fleisch", "category": "MeatEggs", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Geräuchert", "canonical_name": "geräuchertes fleisch", "category": "MeatEggs", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Mariniert", "canonical_name": "mariniertes fleisch", "category": "MeatEggs", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Konserve", "canonical_name": "fleischkonserven", "category": "MeatEggs", "class": "Avoid", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(SighiFixture, "[]"));

    [Theory]
    [InlineData("tafelspitz", ToleranceClass.WellTolerated)]
    [InlineData("ribeye", ToleranceClass.WellTolerated)]
    [InlineData("rib-eye-steak", ToleranceClass.WellTolerated)]
    [InlineData("rib eye steak", ToleranceClass.WellTolerated)]
    [InlineData("t-bone-steak", ToleranceClass.WellTolerated)]
    [InlineData("flank steak", ToleranceClass.WellTolerated)]
    [InlineData("t-bone steak", ToleranceClass.WellTolerated)]
    [InlineData("frisches rib-eye steak", ToleranceClass.WellTolerated)]
    [InlineData("hüftsteak", ToleranceClass.WellTolerated)]
    [InlineData("rinderlende", ToleranceClass.WellTolerated)]
    [InlineData("rindsnierstück", ToleranceClass.WellTolerated)]
    [InlineData("lammrücken", ToleranceClass.WellTolerated)]
    [InlineData("lammkarrees", ToleranceClass.WellTolerated)]
    [InlineData("kalbskotelett", ToleranceClass.WellTolerated)]
    [InlineData("schweinekotelett", ToleranceClass.Uncertain)]
    [InlineData("schweinskotelett", ToleranceClass.Uncertain)]
    [InlineData("schweine-ribeye", ToleranceClass.Uncertain)]
    [InlineData("schweinelende", ToleranceClass.Uncertain)]
    public void Cut_TakesTheEntryOfItsAnimal(string canonical, ToleranceClass expected)
    {
        Assert.Equal(expected, Kb.LookupProfile(canonical, canonical)?.Histamine.Class);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, canonical));
    }

    [Theory]
    [InlineData("ribeye", "Ribeye, dry-aged")]
    [InlineData("rib-eye-steak", "Rib-Eye-Steak (28 Tage gereift)")]
    [InlineData("flank steak", "Flank Steak, dry aged")]
    [InlineData("flank steak", "Flank Steak (geräuchert)")]
    [InlineData("t-bone steak", "T-Bone Steak, dry aged")]
    [InlineData("t-bone steak", "T-Bone Steak (geräuchert)")]
    [InlineData("dry aged t-bone steak", "Dry Aged T-Bone Steak")]
    [InlineData("rib-eye steak", "Rib-Eye Steak, mariniert")]
    [InlineData("rib-eye steak", "Rib-Eye Steak (dry aged)")]
    [InlineData("dry aged rib-eye steak", "Dry Aged Rib-Eye Steak")]
    [InlineData("flat-iron steak", "Flat-Iron Steak, 28 Tage gereift")]
    [InlineData("flat-iron steak", "Flat-Iron Steak (mariniert)")]
    [InlineData("geräuchertes flat-iron steak", "geräuchertes Flat-Iron Steak")]
    [InlineData("hüftsteak vom schwein", "Hüftsteak vom Schwein, dry aged")]
    [InlineData("tafelspitz", "Tafelspitz, gut abgehangen")]
    [InlineData("rinderlende", "Rinderlende, wet aged")]
    [InlineData("rinderlende", "Rinderlende, trockengereift")]
    [InlineData("rinderlende", "Rinderlende, trocken-gereift")]
    [InlineData("lammrücken", "Lammrücken, geräuchert")]
    [InlineData("schweinekotelett", "Schweinekotelett, mariniert")]
    [InlineData("dry aged ribeye", "Dry Aged Ribeye")]
    [InlineData("dry aged beef", "Dry Aged Beef")]
    [InlineData("trockengereiftes hüftsteak", "trockengereiftes Hüftsteak")]
    [InlineData("t-bone steak", "1 Dose T-Bone Steak")]
    [InlineData("dose kotelett", "1 dose kotelett, abgetropft")]
    [InlineData("t\u2011bone steak", "T\u2011Bone Steak, dry aged")]
    [InlineData("t\u2011bone steak", "T\u2011Bone Steak (geräuchert)")]
    [InlineData("rib\u2011eye", "Rib\u2011Eye, dry aged")]
    [InlineData("t\u2013bone steak", "T\u2013Bone Steak (mariniert)")]
    [InlineData("rinder\u2011steak", "Rinder\u2011Steak, dry aged")]
    [InlineData("bio\u2011rindersteak", "Bio\u2011Rindersteak, dry aged")]
    public void KeptCut_IsNotRatedAsFresh(string canonical, string raw) =>
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(canonical, raw)?.Histamine.Class);

    [Theory]
    [InlineData("rinderlende", "Rinderlende, nicht trockengereift")]
    [InlineData("flank steak", "Flank Steak, zimmerwarm")]
    public void CutThatWasNotKept_StaysFresh(string canonical, string raw)
    {
        Assert.Equal(ToleranceClass.WellTolerated, Kb.LookupProfile(canonical, raw)?.Histamine.Class);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, raw));
    }

    [Theory]
    [InlineData("steak")]
    [InlineData("beefsteak")]
    [InlineData("tomahawk-steak")]
    [InlineData("corned beef")]
    [InlineData("gestriges ribeye")]
    public void NameThatLeavesAnimalOrKeepingOpen_StaysNotChecked(string canonical) =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(canonical, canonical));

    [Theory]
    [InlineData("hüftsteak vom schwein", ToleranceClass.Uncertain)]
    [InlineData("tafelspitz vom schwein", ToleranceClass.Uncertain)]
    [InlineData("ribeye-steak vom schwein", ToleranceClass.Uncertain)]
    [InlineData("flank steak vom schwein", ToleranceClass.Uncertain)]
    [InlineData("hüftsteak vom lamm", ToleranceClass.WellTolerated)]
    public void AnimalBehindTheCut_DecidesTheRating(string canonical, ToleranceClass expected)
    {
        Assert.Equal(expected, Kb.LookupProfile(canonical, canonical)?.Histamine.Class);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, canonical));
    }

    [Theory]
    [InlineData("hüftsteak", "Hüftsteak (Schwein)")]
    [InlineData("hüftsteak", "Hüftsteak, vom Schwein")]
    [InlineData("hüftsteak", "Hüftsteak (Lamm)")]
    [InlineData("hüftsteak", "Hüftsteak (Schweinehüfte)")]
    [InlineData("flank steak", "Flank Steak, Schwein")]
    [InlineData("flank steak", "Flank Steak (pork)")]
    [InlineData("t-bone-steak", "T-Bone-Steak (Schwein)")]
    [InlineData("rumpsteak", "Rumpsteak (Schwein)")]
    [InlineData("flank steak", "Flank Steak, Rind, dry aged")]
    [InlineData("rumpsteak", "Rumpsteak, Rind, dry aged")]
    [InlineData("schweinerücken", "Schweinerücken (Kasseler)")]
    [InlineData("schweinenacken", "Schweinenacken (Kasseler)")]
    [InlineData("schweinekotelett", "Schweinekotelett (Rippli)")]
    [InlineData("schweinelende", "Schweinelende (Lachsschinken)")]
    [InlineData("rinderschulter", "Rinderschulter (Sauerbraten)")]
    [InlineData("t\u2011bone steak", "T\u2011Bone Steak (Schwein)")]
    [InlineData("hüftsteak", "Hüftsteak (Rind oder Schwein)")]
    [InlineData("hüftsteak", "Hüftsteak, 200 g (Schweinehüfte)")]
    [InlineData("hüftsteak", "Hüftsteak (vom Strauß)")]
    [InlineData("hüftsteak", "Hüftsteak (Straußenfleisch)")]
    [InlineData("hüftsteak", "Hüftsteak (Elch)")]
    [InlineData("hüftsteak", "Hüftsteak (Kitz)")]
    [InlineData("flank steak", "Flank Steak (turkey)")]
    [InlineData("hüftsteak", "Hüftsteak, Schwein, Lamm")]
    [InlineData("hüftsteak", "Hüftsteak (Lachsschinken)")]
    [InlineData("schweinerücken", "Schweinerücken (Kasseler mit Knochen)")]
    [InlineData("schweinekotelett ohne knochen", "Schweinekotelett ohne Knochen (Kasseler)")]
    [InlineData("schweinekotelett mit knochen", "Schweinekotelett mit Knochen (Kasseler)")]
    [InlineData("schweinerücken", "Schweinerücken, geschnitten (Kasseler)")]
    [InlineData("schweinerücken", "Schweinerücken, z.B. Kasseler")]
    [InlineData("schweinerücken", "Schweinerücken, am besten Kasseler")]
    [InlineData("schweinerücken", "Schweinerücken (frisch oder Kasseler)")]
    [InlineData("schweinenacken", "Schweinenacken (Kasseler, mit Schwarte)")]
    [InlineData("schweinerücken", "Schweinerücken (ohne Knochen, Kasseler)")]
    [InlineData("schweinerücken", "Schweinerücken (500 g, Kasseler)")]
    [InlineData("schweinekoteletts", "4 Schweinekoteletts (à 200 g, Kasseler)")]
    [InlineData("schweinelende", "Schweinelende (Bio, Lachsschinken)")]
    [InlineData("rinderschulter", "Rinderschulter (1 kg, Sauerbraten)")]
    [InlineData("schweinerücken", "Schweinerücken (zart (ohne Fett), Kasseler)")]
    [InlineData("hüftsteak", "Hüftsteak (200 g, Schweinehüfte)")]
    [InlineData("hüftsteak", "Hüftsteak (zart, Lammhüfte)")]
    [InlineData("hüftsteak", "Hüftsteak, in Streifen vom Schwein")]
    [InlineData("hüftsteak", "Hüftsteak (in Scheiben vom Schwein)")]
    [InlineData("hüftsteak", "Hüftsteak, im Ganzen vom Schwein")]
    [InlineData("hüftsteak", "Hüftsteak, in Streifen von der Schweinehüfte")]
    [InlineData("schweinerücken", "Schweinerücken (in Scheiben geschnittener Kasseler)")]
    [InlineData("schweinerücken", "schweinerücken (in scheiben geschnittener kasseler)")]
    [InlineData("schweinerücken", "Schweinerücken, in Scheiben geschnittener Kasseler")]
    [InlineData("schweinerücken", "Schweinerücken, in Scheiben vom Kasseler")]
    [InlineData("schweinerücken", "Schweinerücken (mit Schwarte Kasseler)")]
    [InlineData("schweinerücken", "Schweinerücken, vom Kasseler")]
    [InlineData("schweinerücken", "Schweinerücken, als Kasseler")]
    [InlineData("schweinerücken", "Schweinerücken, wie Kasseler")]
    [InlineData("schweinerücken", "Schweinerücken, Typ Kasseler")]
    [InlineData("schweinerücken", "Schweinerücken, nach Kasseler Art")]
    [InlineData("schweinerücken", "Schweinerücken, Kasseler Art")]
    [InlineData("schweinerücken", "Schweinerücken, Salz (Kasseler)")]
    [InlineData("schweinerücken", "Schweinerücken, Kräuter (Kasseler)")]
    [InlineData("hüftsteak", "Hüftsteak, Butter (Schwein)")]
    [InlineData("rinderschulter", "Rinderschulter, Jerky")]
    [InlineData("rinderschulter", "Rinderschulter, roh oder Biltong")]
    [InlineData("rinderschulter", "Rinderschulter (Beef Jerky)")]
    [InlineData("hüftsteak", "Hüftsteak (Biltong)")]
    [InlineData("lammschulter", "Lammschulter (Lammschinken)")]
    [InlineData("kalbsrücken", "Kalbsrücken (Kalbsschinken)")]
    [InlineData("entenrücken", "Entenrücken (Entenschinken)")]
    [InlineData("lammschulter", "Lammschulter (Merguez)")]
    [InlineData("hüftsteak", "Hüftsteak (Thunfisch)")]
    public void LineThatNamesAnotherMeatOrProduct_StaysNotChecked(string canonical, string raw) =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(canonical, raw));

    /// <summary>One row per word of the list, so that none of them is there without an effect.</summary>
    [Theory]
    [InlineData("schweinerücken", "Kasseler")]
    [InlineData("schweinerücken", "Kassler")]
    [InlineData("schweinerücken", "Kaßler")]
    [InlineData("schweinerücken", "Kaßeler")]
    [InlineData("schweinerücken", "Cassler")]
    [InlineData("schweinerücken", "Casseler")]
    [InlineData("schweinerücken", "Rippli")]
    [InlineData("schweinerücken", "Schäufeli")]
    [InlineData("schweinerücken", "Schüfeli")]
    [InlineData("schweinerücken", "Schäufele")]
    [InlineData("schweinerücken", "Schäuferl")]
    [InlineData("schweinerücken", "Lachsschinken")]
    [InlineData("schweinerücken", "Rohschinken")]
    [InlineData("schweinerücken", "Coppa")]
    [InlineData("schweinerücken", "Pancetta")]
    [InlineData("schweinerücken", "Guanciale")]
    [InlineData("schweinerücken", "Prosciutto")]
    [InlineData("schweinerücken", "Speck")]
    [InlineData("schweinerücken", "Bacon")]
    [InlineData("schweinerücken", "Geselchtes")]
    [InlineData("schweinerücken", "Surfleisch")]
    [InlineData("schweinerücken", "Pökelfleisch")]
    [InlineData("schweinerücken", "Rauchfleisch")]
    [InlineData("schweinerücken", "Räucherfleisch")]
    [InlineData("schweinerücken", "Salami")]
    [InlineData("schweinerücken", "Mettwurst")]
    [InlineData("rinderschulter", "Sauerbraten")]
    [InlineData("rinderschulter", "Surbraten")]
    [InlineData("rinderschulter", "Pastrami")]
    [InlineData("rinderschulter", "Bresaola")]
    [InlineData("rinderschulter", "Jerky")]
    [InlineData("rinderschulter", "Biltong")]
    [InlineData("rinderschulter", "Bündnerfleisch")]
    [InlineData("rinderschulter", "Trockenfleisch")]
    [InlineData("rinderschulter", "Dörrfleisch")]
    [InlineData("rinderschulter", "Corned Beef")]
    [InlineData("rinderschulter", "Mostbröckli")]
    [InlineData("rinderschulter", "Rindersalami")]
    [InlineData("rinderschulter", "Rindswurst")]
    [InlineData("schweinekarree", "Selchkarree")]
    [InlineData("schweinekarree", "Selchroller")]
    [InlineData("schweinekarree", "Selchripperl")]
    [InlineData("schweinekarree", "Surkarree")]
    [InlineData("schweinekarree", "Surkotelett")]
    [InlineData("schweinekarree", "Surschnitzel")]
    [InlineData("schweinekarree", "Surhaxe")]
    [InlineData("schweinekarree", "Teilsames")]
    [InlineData("schweinekarree", "Lomo")]
    [InlineData("schweinekarree", "Lomo Embuchado")]
    [InlineData("schweinekarree", "Serrano")]
    [InlineData("schweinekarree", "Lardo")]
    [InlineData("schweinekarree", "Frühstücksfleisch")]
    [InlineData("schweinekarree", "Aufschnitt")]
    [InlineData("schweinekarree", "Lyoner")]
    [InlineData("schweinekarree", "Wiener")]
    [InlineData("schweinekarree", "Leberkäse")]
    [InlineData("schweinekarree", "Mett")]
    [InlineData("schweinekarree", "Hackepeter")]
    [InlineData("schweinekarree", "Presskopf")]
    [InlineData("rinderschulter", "Carne Salada")]
    [InlineData("rinderschulter", "Sucuk")]
    [InlineData("rinderschulter", "Pastirma")]
    [InlineData("rinderschulter", "Basturma")]
    [InlineData("rinderschulter", "Salzfleisch")]
    [InlineData("rinderschulter", "Roastbeef-Aufschnitt")]
    [InlineData("rinderschulter", "Beef Bacon")]
    public void EveryKeptProduct_InABracket_LeavesTheCutOpen(string canonical, string product)
    {
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(canonical, $"{canonical} ({product})"));
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(canonical, $"{canonical} (ohne Knochen, {product})"));
    }

    /// <summary>The list also counts at a cut that is no other product by its name.</summary>
    [Theory]
    [InlineData("Selchkarree")]
    [InlineData("Surkarree")]
    [InlineData("Teilsames")]
    [InlineData("Lomo Embuchado")]
    [InlineData("Serrano")]
    [InlineData("Lardo")]
    [InlineData("Frühstücksfleisch")]
    [InlineData("Aufschnitt")]
    [InlineData("Lyoner")]
    [InlineData("Leberkäse")]
    [InlineData("Sucuk")]
    [InlineData("Pastirma")]
    [InlineData("Basturma")]
    [InlineData("Salzfleisch")]
    [InlineData("Carne Salada")]
    public void KeptProduct_LeavesASettledCutOpenToo(string product) =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf("schweinefilet", $"Schweinefilet ({product})"));

    [Theory]
    [InlineData("Damwild")]
    [InlineData("vom Damwild")]
    [InlineData("Rotwild")]
    [InlineData("Schwarzwild")]
    [InlineData("Muffelwild")]
    [InlineData("Frischling")]
    [InlineData("Keiler")]
    [InlineData("Hammel")]
    [InlineData("Hammelfleisch")]
    [InlineData("Widder")]
    [InlineData("Heidschnucke")]
    [InlineData("Weidelamm")]
    [InlineData("Salzwiesenlamm")]
    [InlineData("Spanferkel")]
    [InlineData("Sau")]
    [InlineData("Sauenfleisch")]
    [InlineData("Pata Negra")]
    [InlineData("Bentheimer")]
    [InlineData("Schwäbisch-Hällisches")]
    [InlineData("Fohlen")]
    [InlineData("Fohlenfleisch")]
    [InlineData("Yak")]
    public void EveryOtherAnimal_AtABeefCut_LeavesItOpen(string animal)
    {
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf("rumpsteak", $"Rumpsteak ({animal})"));
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf("hüftsteak", $"Hüftsteak (200 g, {animal})"));
    }

    /// <summary>No list can name every product, so a cut that is also sold cured or of another animal waits for a line it understands.</summary>
    [Theory]
    [InlineData("schweinelende", "Schweinelende (Wollwurzler)")]
    [InlineData("schweinelende", "Schweinelende, Wollwurzler")]
    [InlineData("schweinelende", "schweinelende (wollwurzler)")]
    [InlineData("hüftsteak", "Hüftsteak, vom Wapiti")]
    [InlineData("t-bone steak", "T-Bone Steak (am Stück, Wapiti)")]
    public void CutThatIsAlsoSoldAsSomethingElse_StaysOpenForAnUnknownWord(string canonical, string raw) =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(canonical, raw));

    /// <summary>A word for keeping meat has the same form as "gewürfelt", so none of them may pass as harmless.</summary>
    [Theory]
    [InlineData("gealtert")]
    [InlineData("trocken gealtert")]
    [InlineData("gehangen")]
    [InlineData("gut gehangen")]
    [InlineData("gehängt")]
    [InlineData("abgelegen")]
    [InlineData("gut abgelegen")]
    [InlineData("gepöckelt")]
    [InlineData("leicht gepöckelt")]
    [InlineData("eingesalzen")]
    [InlineData("trocken gesalzen")]
    [InlineData("trockengesalzen")]
    [InlineData("stark gesalzen")]
    [InlineData("vergoren")]
    [InlineData("gegoren")]
    [InlineData("gesäuert")]
    [InlineData("eingesäuert")]
    [InlineData("gesülzt")]
    [InlineData("eingedost")]
    [InlineData("geräucht")]
    [InlineData("konfiert")]
    [InlineData("sterilisiert")]
    [InlineData("nitriert")]
    [InlineData("umgerötet")]
    [InlineData("im Reifebeutel")]
    [InlineData("im Trockenreifebeutel")]
    [InlineData("mit Edelschimmel")]
    [InlineData("mit Schimmelrinde")]
    [InlineData("in Sülze")]
    [InlineData("in klarer Sülze")]
    [InlineData("in Aspik")]
    [InlineData("in Gelee")]
    [InlineData("in Salzlauge")]
    [InlineData("in Essigsud")]
    public void WordForKeeping_LeavesEveryCutOpen(string state)
    {
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf("schweinelende", $"Schweinelende ({state})"));
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf("hüftsteak", $"Hüftsteak, {state}"));
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf("rindersteak", $"Rindersteak, {state}"));
    }

    /// <summary>"zum" excuses the purpose, not what the cut is said to be behind it.</summary>
    [Theory]
    [InlineData("schweinerücken", "Schweinerücken (zum Kochen Kasseler)")]
    [InlineData("schweinelende", "Schweinelende, zum Braten Kasseler")]
    [InlineData("schweinelende", "schweinelende (zum kurzbraten kasseler)")]
    [InlineData("schweinelende", "Schweinelende (zum Räuchern Kasseler)")]
    [InlineData("schweinelende", "schweinelende, ohne knochen kasseler")]
    [InlineData("schweinelende", "schweinelende, für die pfanne kasseler")]
    [InlineData("hüftsteak", "Hüftsteak (zum Grillen Schwein)")]
    [InlineData("hüftsteak", "Hüftsteak, zum Grillen Schwein")]
    [InlineData("hüftsteak", "Hüftsteak, zum Braten oder Grillen Schwein")]
    [InlineData("schweinelende", "Schweinelende (Salz, Kasseler)")]
    [InlineData("schweinelende", "Schweinelende, mehrwöchig")]
    [InlineData("schweinekotelett", "Schweinekotelett (Wollwurzler)")]
    [InlineData("schweinefilet", "Schweinefilet (Schweinssurbraten)")]
    public void ProductBehindHarmlessWords_LeavesTheCutOpen(string canonical, string raw) =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(canonical, raw));

    /// <summary>Bone and fat behind "ohne" and "am" are those of the cut, so what follows says what the cut is.</summary>
    [Theory]
    [InlineData("hüftsteak", "Hüftsteak ohne Knochen vom Schwein")]
    [InlineData("hüftsteak", "Hüftsteak, ohne Knochen vom Schwein")]
    [InlineData("hüftsteak", "Hüftsteak (ohne Knochen vom Schwein)")]
    [InlineData("hüftsteak", "Hüftsteak, ohne Fett vom Lamm")]
    [InlineData("hüftsteak", "Hüftsteak, am Knochen vom Schwein")]
    [InlineData("schweinelende", "Schweinelende, ohne Knochen vom Kasseler")]
    [InlineData("schweinelende", "Schweinelende (ohne Knochen vom Kasseler)")]
    [InlineData("schweinelende", "Schweinelende ohne Fett vom Kasseler")]
    public void AnimalOrProductBehindItsBoneOrFat_LeavesTheCutOpen(string canonical, string raw) =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(canonical, raw));

    /// <summary>The parser drops the phrase with the product, so nothing else rates it.</summary>
    [Theory]
    [InlineData("ohne Knochen")]
    [InlineData("ohne Haut")]
    [InlineData("am Stück")]
    [InlineData("am Knochen")]
    [InlineData("für den Grill")]
    [InlineData("für die Pfanne")]
    [InlineData("für Suppe")]
    [InlineData("aus der Region")]
    [InlineData("bis 1 kg")]
    [InlineData("nach Belieben")]
    [InlineData("am Stück oder in Scheiben")]
    public void ProductBehindAnyPhrase_LeavesTheCutOpen(string phrase)
    {
        foreach (var product in new[] { "Kasseler", "Sauerbraten", "Rauchfleisch" })
        {
            Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf("schweinelende", $"Schweinelende, {phrase} {product}"));
            Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf("rindersteak", $"Rindersteak, {phrase} {product}"));
        }
    }

    /// <summary>"mit", "in", "zum" and "für" excuse a food the lists know, but no unknown word.</summary>
    [Theory]
    [InlineData("in Asche")]
    [InlineData("mit Teilsames")]
    [InlineData("mit Embuchado")]
    [InlineData("in Wollwurzler")]
    [InlineData("zum Wollwurzler")]
    [InlineData("für Wollwurzler")]
    [InlineData("mit zartem Wollwurzler")]
    [InlineData("gut durchgezogen")]
    [InlineData("vorgesalzen")]
    public void UnknownWordBehindAPreposition_LeavesTheCutOpen(string words)
    {
        foreach (var (name, cut) in new[] { ("schweinelende", "Schweinelende"), ("schweinerücken", "Schweinerücken"), ("rinderschulter", "Rinderschulter"), ("hüftsteak", "Hüftsteak") })
        {
            Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(name, $"{cut}, {words}"));
            Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(name, $"{cut} ({words})"));
        }
    }

    [Theory]
    [InlineData("schweinelende")]
    [InlineData("rinderschulter")]
    [InlineData("lammrücken")]
    [InlineData("kalbskotelett")]
    [InlineData("rindersteak")]
    [InlineData("hüftsteak")]
    public void CanOrJarBehindADash_CountsAsKeptMeat(string cut)
    {
        foreach (var pack in new[] { "– aus der dose", "— aus dem glas", "- im glas" })
        {
            Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile($"{cut} {pack}", $"{cut} {pack}")?.Histamine.Class);
        }
    }

    [Theory]
    [InlineData("rindersteak", "Rindersteak (Wollwurzler)")]
    [InlineData("rumpsteak", "Rumpsteak, Wollwurzler")]
    [InlineData("rehrücken", "Rehrücken (Wollwurzler)")]
    [InlineData("schweinskotelett", "Schweinskotelett (Wollwurzler)")]
    [InlineData("schweinskoteletts", "Schweinskoteletts (Wollwurzler)")]
    [InlineData("schweinenacken", "Schweinenacken (Wollwurzler)")]
    [InlineData("schweinelende", "Schweinelende (vom Metzger, küchenfertig)")]
    [InlineData("schweinelende", "Schweinelende, in 2 cm große Würfel geschnitten")]
    [InlineData("schweinelende", "schweinelende (ohne knochen, ohne schwarte)")]
    [InlineData("schweinekotelett", "4 Schweinekotelett (à 200 g, ca. 3 cm dick)")]
    [InlineData("hüftsteak", "Hüftsteak (Black Angus)")]
    [InlineData("hüftsteak", "Hüftsteak, bei Zimmertemperatur")]
    [InlineData("hüftsteak", "Hüftsteak, trocken getupft")]
    [InlineData("hüftsteak", "Hüftsteak, scharf angebraten")]
    [InlineData("hüftsteak", "Hüftsteak, medium")]
    [InlineData("hüftsteak", "Hüftsteak, ersatzweise Filet")]
    [InlineData("hüftsteak", "Hüftsteak, 30 Minuten vorher aus dem Kühlschrank nehmen")]
    [InlineData("hüftsteak", "Hüftsteak, zum Braten oder Grillen")]
    [InlineData("schweinelende", "Schweinelende (zum langsamen Schmoren)")]
    [InlineData("schweinelende", "Schweinelende (Salz, Pfeffer)")]
    [InlineData("schweinelende", "Schweinelende (Mittelstück)")]
    [InlineData("schweinelende", "Schweinelende, pariert und gesalzen")]
    [InlineData("hüftsteak", "Hüftsteak (quer zur Faser geschnitten)")]
    [InlineData("schweinelende", "Schweinelende, leicht geklopft")]
    [InlineData("schweinelende", "Schweinelende (etwas flach geklopft)")]
    [InlineData("schweinelende", "Schweinelende, eingefroren")]
    [InlineData("schweinelende", "Schweinelende (ungeräuchert)")]
    [InlineData("schweinelende", "Schweinelende (ungepökelt)")]
    [InlineData("schweinelende", "Schweinelende (zum scharfen Anbraten)")]
    [InlineData("schweinelende", "Schweinelende, in mundgerechte Stücke geschnitten")]
    [InlineData("schweinelende", "Schweinelende, mit Butter")]
    [InlineData("schweinelende", "Schweinelende, mit Fettdeckel")]
    [InlineData("hüftsteak", "Hüftsteak, leicht gesalzen")]
    [InlineData("hüftsteak", "Hüftsteak, etwas dicker geschnitten")]
    [InlineData("hüftsteak", "Hüftsteak, zum kurzen Anbraten")]
    [InlineData("hüftsteak", "Hüftsteak, für Gäste")]
    [InlineData("rumpsteak", "Rumpsteak zum Braten und etwas Lamm")]
    [InlineData("rumpsteak", "Rumpsteak zum Grillen oder mageres Lamm")]
    [InlineData("schweinefilet", "Schweinefilet zum Braten und etwas Speck")]
    [InlineData("schweinefilet", "Schweinefilet, 2 Scheiben geräucherter Speck")]
    [InlineData("schweinefilet", "Schweinefilet, dünn geschnittener Speck")]
    [InlineData("rumpsteak", "Rumpsteak, 200 g Knochen vom Kalb")]
    [InlineData("rinderschulter", "Rinderschulter (zum Sauerbraten)")]
    [InlineData("rinderschulter", "Rinderschulter (Pastrami-Gewürz)")]
    [InlineData("rindfleisch", "Rindfleisch (zum Sauerbraten)")]
    [InlineData("rindfleisch", "Rindfleisch (Sauerbratengewürz)")]
    public void WordThatSaysNothingAboutKeeping_LeavesNothingOpen(string canonical, string raw) =>
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, raw));

    [Theory]
    [InlineData("paniertes schweinskotelett")]
    [InlineData("doppelte schweinskoteletts")]
    public void SchweinskotelettBehindAnotherWord_StaysRated(string canonical) =>
        Assert.Equal(ToleranceClass.Uncertain, Kb.LookupProfile(canonical, canonical)?.Histamine.Class);

    [Theory]
    [InlineData("hüftsteak", "Hüftsteak (Rind)")]
    [InlineData("tafelspitz", "Tafelspitz (Rindfleisch)")]
    [InlineData("rinderschulter", "Rinderschulter (Schmorbraten)")]
    [InlineData("rindersteak", "Rindersteak (Räucherspeck)")]
    [InlineData("rinderschulter", "Rinderschulter (für Sauerbraten)")]
    [InlineData("schweinelende", "Schweinelende (Schweinefilet)")]
    public void BracketThatRepeatsTheMeat_LeavesNothingOpen(string canonical, string raw) =>
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, raw));

    /// <summary>A part of the animal, a food next to the cut or one that is ruled out does not contradict it.</summary>
    [Theory]
    [InlineData("hähnchenfleisch", "Hähnchenfleisch (Brust)")]
    [InlineData("hähnchenschenkel", "Hähnchenschenkel (Unterschenkel)")]
    [InlineData("rindfleisch", "Rindfleisch (Brustkern)")]
    [InlineData("rindfleisch", "Rindfleisch (Hack)")]
    [InlineData("schweinefleisch", "Schweinefleisch (Rippchen)")]
    [InlineData("schweinebraten", "Schweinebraten (Schinkenbraten)")]
    [InlineData("rindersteak", "Rindersteak (Beef)")]
    [InlineData("rindersteak", "Rindersteak (Rinderfond)")]
    [InlineData("rumpsteak", "Rumpsteak (Black Angus Beef)")]
    [InlineData("rumpsteak oder lamm", "Rumpsteak oder Lamm")]
    [InlineData("lamm oder rumpsteak", "Lamm oder Rumpsteak")]
    [InlineData("lamm und rumpsteak", "Lamm, Rumpsteak")]
    [InlineData("rumpsteak und huhn", "Rumpsteak und Huhn")]
    [InlineData("rumpsteak oder hähnchenbrust", "Rumpsteak (oder Hähnchenbrust)")]
    [InlineData("entrecôte oder schweinefilet", "Entrecôte (oder Schweinefilet)")]
    [InlineData("entrecôte oder lamm", "Entrecôte, alternativ Lamm")]
    [InlineData("roastbeef und huhn", "Roastbeef, Lamm, Huhn")]
    [InlineData("rumpsteak", "Rumpsteak (Rind, kein Schwein)")]
    [InlineData("schweinefilet", "Schweinefilet (in Speck gewickelt)")]
    [InlineData("schweinefilet und speck", "Schweinefilet, Speck")]
    [InlineData("kochschinken", "Kochschinken (Beinschinken)")]
    [InlineData("schweinefleisch", "Schweinefleisch (Schulter oder Schinken)")]
    [InlineData("schweinebraten", "Schweinebraten (Schinken oder Schulter)")]
    [InlineData("schweinefleisch", "Schweinefleisch (aus dem Schinken)")]
    [InlineData("schweinefleisch", "Schweinefleisch (frischer Schinken)")]
    [InlineData("schweinefleisch", "Schweinefleisch (Schinkengulasch)")]
    [InlineData("schweinefleisch", "Schweinefleisch (zum sofortigen Verbrauch)")]
    [InlineData("schweinefilet", "Schweinefilet (mit Kräutern und Speck)")]
    [InlineData("schweinefilet", "Schweinefilet (mit Butter, Speck)")]
    [InlineData("schweinefilet", "Schweinefilet (mit 2 Scheiben Speck)")]
    [InlineData("schweinefilet", "Schweinefilet (in dünne Scheiben Speck gewickelt)")]
    [InlineData("schweinefilet", "Schweinefilet, dazu Speck")]
    [InlineData("rindfleisch", "Rindfleisch, für Beef Jerky")]
    [InlineData("rumpsteak", "Rumpsteak, 200 ml Fond vom Kalb")]
    [InlineData("flank steak oder schweinesteak", "Flank Steak oder Schweinesteak")]
    [InlineData("t-bone steak", "T-Bone Steak oder Lammsteak")]
    public void LineThatContradictsNothing_LeavesNothingOpen(string canonical, string raw) =>
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, raw));

    [Theory]
    [InlineData("Rumpsteak, wilder Thymian")]
    [InlineData("Rumpsteak, 1 Strauß Petersilie")]
    [InlineData("Rumpsteak, 1 Strauss Petersilie")]
    [InlineData("Rumpsteak, Strauß Rosmarin")]
    [InlineData("Rumpsteak, kl. Strauß Petersilie")]
    [InlineData("Rumpsteak, einen Strauß Petersilie")]
    [InlineData("Rumpsteak, frischer Strauß glatte Petersilie")]
    [InlineData("Rumpsteak, auf offener Flamme gegrillt")]
    [InlineData("Rumpsteak (über offener Flamme gegrillt)")]
    [InlineData("Rumpsteak, al dente")]
    public void WordThatOnlyLooksLikeAnAnimal_IsNone(string raw) =>
        Assert.Equal(KnowledgeGap.None, Kb.GapOf("rumpsteak", raw));

    /// <summary>"und" and "oder" join two descriptions of the cut here, so the animal behind them is not a second food.</summary>
    [Theory]
    [InlineData("ohne Knochen und Schwarte")]
    [InlineData("ohne Haut und Knochen")]
    [InlineData("ohne Schwarte und Fett")]
    [InlineData("mit Knochen und Fettrand")]
    [InlineData("mit oder ohne Knochen")]
    [InlineData("frisch und mager")]
    [InlineData("gewürfelt und entsehnt")]
    [InlineData("in Scheiben oder Würfeln")]
    [InlineData("am Stück oder in Scheiben")]
    [InlineData("für Grill und Pfanne")]
    [InlineData("vom Metzger oder Markt")]
    [InlineData("aus Bio- und Weidehaltung")]
    [InlineData("200 g und mehr")]
    public void AnimalOrProductBehindTwoJoinedDescriptions_LeavesTheCutOpen(string words)
    {
        foreach (var animal in new[] { "vom Schwein", "vom Lamm", "Schwein" })
        {
            AssertOpen("hüftsteak", $"Hüftsteak, {words} {animal}");
            AssertOpen("hüftsteak", $"Hüftsteak {words} {animal}");
        }

        foreach (var product in new[] { "vom Kasseler", "Kasseler" })
        {
            AssertOpen("schweinelende", $"Schweinelende, {words} {product}");
            AssertOpen("schweinelende", $"Schweinelende {words} {product}");
        }
    }

    private static string InSmallLetters(string text) => string.Create(text.Length, text, (to, from) => from.AsSpan().ToLowerInvariant(to));

    private static void AssertOpen(string canonical, string raw)
    {
        Assert.True(Kb.GapOf(canonical, raw) == KnowledgeGap.Histamine, raw);
        // In small letters "pfanne" passes for an adjective.
        var small = InSmallLetters(raw);
        Assert.True(Kb.GapOf(canonical, small) == KnowledgeGap.Histamine, small);
    }

    /// <summary>The parser drops "in Speck gewickelt" behind a comma and in a bracket, so nothing else rates the bacon.</summary>
    [Theory]
    [InlineData("im Speckmantel")]
    [InlineData("in Speck gewickelt")]
    [InlineData("im Baconmantel")]
    [InlineData("in Bacon")]
    [InlineData("in Speckhülle")]
    [InlineData("im Schinkenmantel")]
    [InlineData("in Schinken")]
    [InlineData("in dünne Scheiben Speck gewickelt")]
    [InlineData("auf Speck")]
    public void CutWrappedInBacon_StaysOpen(string words)
    {
        foreach (var (name, cut) in new[] { ("hüftsteak", "Hüftsteak"), ("schweinelende", "Schweinelende"), ("lammrücken", "Lammrücken") })
        {
            AssertOpen(name, $"{cut}, {words}");
            AssertOpen(name, $"{cut} ({words})");
        }
    }

    [Theory]
    [InlineData("schweinelende", "schweinelende, ohne knochen wollwurzler")]
    [InlineData("schweinelende", "schweinelende ohne schwarte wollwurzler")]
    [InlineData("schweinelende", "Schweinelende, in Essig")]
    [InlineData("hüftsteak", "Hüftsteak (in Buttermilch)")]
    public void UnknownWordBehindANounInSmallLetters_AndASteepedCut_StayOpen(string canonical, string raw) =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(canonical, raw));

    [Theory]
    [InlineData("rumpsteak", "Rumpsteak, 4 Scheiben Parma Schinken")]
    [InlineData("schweinefilet", "Schweinefilet, 200 g Parma Schinken")]
    [InlineData("rumpsteak", "Rumpsteak (angebraten in Fett vom Schwein)")]
    [InlineData("rumpsteak", "Rumpsteak und 200 g mageres Lamm")]
    [InlineData("rumpsteak", "Rumpsteak oder ein Stück Lamm")]
    [InlineData("rumpsteak", "Rumpsteak, oder auch Lamm")]
    [InlineData("rumpsteak", "Rumpsteak oder Haxe vom Kalb")]
    [InlineData("rumpsteak", "rumpsteak oder haxe vom kalb")]
    [InlineData("rumpsteak", "Rumpsteak, oder Filet vom Lamm")]
    [InlineData("schweinefilet", "Schweinefilet und dünne Scheiben Speck")]
    [InlineData("hüftsteak", "Hüftsteak, in der Mitte halbiert")]
    [InlineData("hüftsteak", "Hüftsteak, in Mehl gewendet")]
    [InlineData("hüftsteak", "Hüftsteak, in Salz gewendet")]
    [InlineData("schweinelende", "Schweinelende, ohne Haut und Knochen")]
    [InlineData("schweinelende", "Schweinelende, kalt abgespült und trocken getupft")]
    [InlineData("schweinelende", "Schweinelende (vorgeputzt)")]
    public void FoodOfItsOwnOrHarmlessWords_LeaveNothingOpen(string canonical, string raw) =>
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, raw));

    /// <summary>What is left out cannot be what lies in the can or was marinated.</summary>
    [Theory]
    [InlineData("ohne Knochen")]
    [InlineData("ohne Haut")]
    [InlineData("ohne Fett")]
    [InlineData("ohne Schwarte")]
    [InlineData("ohne Butter")]
    [InlineData("ohne Gewürze")]
    [InlineData("ohne Haut und Butter")]
    [InlineData("kein Fett")]
    [InlineData("ohne Zusatzstoffe")]
    [InlineData("ohne Konservierungsstoffe")]
    [InlineData("ohne Panade")]
    [InlineData("ohne Flüssigkeit")]
    [InlineData("ohne alles")]
    public void StateBehindWhatIsLeftOut_IsSaidOfTheCut(string leftOut)
    {
        foreach (var (canonical, cut) in new[] { ("hüftsteak", "Hüftsteak"), ("schweinelende", "Schweinelende"), ("rindersteak", "Rindersteak") })
        {
            foreach (var state in new[] { "aus der Dose", "aus der Konserve", "Konserve", "Dosenware", "und Konserve", "mariniert", "geräuchert", "gepökelt", "gereift", "luftgetrocknet", "fermentiert" })
            {
                // Lines in small letters carry no capital that would mark the noun.
                foreach (var line in new[] { $"{cut}, {leftOut} {state}", Small($"{cut}, {leftOut} {state}"), $"{cut} ({leftOut} {state})", Small($"{cut} {leftOut} {state}") })
                {
                    Assert.True(Kb.GapOf(canonical, line) == KnowledgeGap.Histamine || Kb.LookupProfile(canonical, line)?.Histamine.Class == ToleranceClass.Avoid, line);
                }
            }
        }
    }

    private static string Small(string text) => CultureInfo.InvariantCulture.TextInfo.ToLower(text);

    [Theory]
    [InlineData("rindersteak", "Rindersteak, nicht aus der Dose")]
    [InlineData("rindersteak", "Rindersteak, kein Fleisch aus der Dose")]
    [InlineData("rindersteak", "Rindersteak, ohne lange Reifung")]
    [InlineData("rindersteak", "Rindersteak, ohne Marinade")]
    [InlineData("hüftsteak", "Hüftsteak, nicht mariniert")]
    [InlineData("hüftsteak", "hüftsteak, ohne lange reifung")]
    [InlineData("hüftsteak", "Hüftsteak, ohne Reifung")]
    [InlineData("hüftsteak", "hüftsteak, ohne räuchern")]
    [InlineData("hüftsteak", "hüftsteak, ohne künstliche reifung")]
    [InlineData("rindersteak", "rindersteak, ohne dry aging")]
    [InlineData("hüftsteak", "Hüftsteak (mit Butter, Salz)")]
    [InlineData("hüftsteak", "Hüftsteak, ohne Knochen")]
    public void NegatedState_LeavesNothingOpen(string canonical, string raw) =>
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, raw));

    [Theory]
    [InlineData("Hüftsteak (mit Butter, sous vide gegart)")]
    [InlineData("Hüftsteak (in Butter, im eigenen Saft)")]
    [InlineData("Hüftsteak (in Butter, Wollwurzler)")]
    public void UnknownWordInAListOfAdditions_LeavesTheCutOpen(string raw) =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf("hüftsteak", raw));

    /// <summary>The offline ingest has no time limit of its own, so an odd line must not hang it.</summary>
    [Theory]
    [InlineData("feiner ")]
    [InlineData("1 cm ")]
    [InlineData("je ")]
    [InlineData("etwa ")]
    [InlineData("und feiner ")]
    [InlineData("in feiner ")]
    public async Task LongRunOfSmallWords_IsReadInTime(string word)
    {
        var words = string.Concat(Enumerable.Repeat(word, 60));
        var read = Task.Run(
            () =>
            {
                _ = Kb.GapOf("schweinefilet", $"Schweinefilet, mit {words}und am Kasseler");
                _ = Kb.GapOf("rindersteak", $"Rindersteak, mit {words}und am Kasseler");
                _ = Kb.GapOf("hüftsteak", $"Hüftsteak, mit {words}und am Kasseler");
            });
        await read.WaitAsync(TimeSpan.FromSeconds(30));
    }

    [Theory]
    [InlineData("beef bacon", "Beef Bacon")]
    [InlineData("ribeye bacon", "Ribeye Bacon")]
    [InlineData("ribeye-bacon", "Ribeye-Bacon")]
    [InlineData("tafelspitz bacon", "Tafelspitz Bacon")]
    public void Beef_DoesNotHideTheBaconBehindIt(string canonical, string raw) =>
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(canonical, raw)?.Histamine.Class);
}
