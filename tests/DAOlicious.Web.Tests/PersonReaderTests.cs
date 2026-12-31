using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles.Words;

namespace DAOlicious.Web.Tests;

/// <summary>What the app understands about a person without asking anyone (docs/features/person-in-own-words.md).</summary>
public sealed class PersonReaderTests
{
    private static readonly string[] Kitchen = ["Erdbeeren", "Pilze", "Rote Bete"];

    /// <summary>Notation: "!" = to be looked at, "?" = something stayed open.</summary>
    private static string Read(string text, UiLanguage? language = null)
    {
        var reading = new PersonReader(Texts.For(language ?? UiLanguage.German), Kitchen).Read(text);
        var settings = reading.Proposals.Select(p => p.Key + (p.Check ? "!" : "")).Order(StringComparer.Ordinal);
        return string.Join(' ', settings) + (reading.Open.Count > 0 ? " ?" : "");
    }

    [Theory]
    [InlineData("Robin hat eine Laktoseintoleranz, vertr\u00E4gt keine N\u00FCsse und isst vegetarisch.", "diet:Vegetarian lactose trait:TreeNuts")]
    [InlineData("N\u00FCsse, Milch, Histamin", "histamine lactose! trait:Milk! trait:TreeNuts")]
    [InlineData("Milchallergie", "trait:Milk")]
    [InlineData("vegan", "diet:Vegan")]
    [InlineData("glutenfrei", "trait:Gluten")]
    [InlineData("Z\u00F6liakie", "trait:Gluten")]
    [InlineData("Allergisch gegen Haseln\u00FCsse und Erdn\u00FCsse", "trait:Hazelnut trait:Peanut")]
    [InlineData("vertr\u00E4gt keine Erdbeeren", "own:Erdbeeren")]
    [InlineData("Erdbeerallergie", "own:Erdbeere")]
    [InlineData("mag keine Pilze", "taste:Pilze")]
    [InlineData("Sellerieallergie, auch Spuren", "traces:Celery trait:Celery")]
    public void PlainWords_BecomeSettings(string text, string expected) => Assert.Equal(expected, Read(text));

    /// <summary>A joining word in front says nothing once the statement stands alone; the "E" of an additive is none.</summary>
    [Theory]
    [InlineData("Z\u00F6liakie und Laktoseintoleranz seit 2019", "Laktoseintoleranz seit 2019")]
    [InlineData("E 120 vertr\u00E4gt er nicht", "E 120 vertr\u00E4gt er nicht")]
    [InlineData("E-Nummern vertr\u00E4gt er nicht", "E-Nummern vertr\u00E4gt er nicht")]
    [InlineData("E Nummern vertr\u00E4gt er nicht", "E Nummern vertr\u00E4gt er nicht")]
    [InlineData("Tiene celiaqu\u00EDa e intolerancia desde 2019", "intolerancia desde 2019")]
    public void OpenStatements_StartWithoutAnd(string text, string open) =>
        Assert.Equal([open], new PersonReader(Texts.For(UiLanguage.German), Kitchen).Read(text).Open);

    /// <summary>Every name of a food is saved with it, so two of them are one switch.</summary>
    [Theory]
    [InlineData("Vertr\u00E4gt keine M\u00F6hren und keine Karotten", "own:M\u00F6hren")]
    [InlineData("Vertr\u00E4gt keine Tomaten. Tomatenallergie", "own:Tomaten")]
    [InlineData("Mag keine Karotten. Mag kein R\u00FCebli", "taste:Karotten")]
    [InlineData("Mag keine Karotten. Vertr\u00E4gt keine Pilze", "own:Pilze taste:Karotten")]
    public void NamesOfOneFood_AreOneSetting(string text, string expected) => Assert.Equal(expected, Read(text));

    [Theory]
    [InlineData("vertr\u00E4gt Milch, aber keine N\u00FCsse", "lactose! trait:Milk! trait:TreeNuts")]
    [InlineData("keine N\u00FCsse, nur Erdn\u00FCsse gehen", "trait:Peanut! trait:TreeNuts! ?")]
    [InlineData("Keine Nussallergie", "trait:TreeNuts! ?")]
    [InlineData("nicht vegan", "diet:Vegan!")]
    [InlineData("Eier nur gekocht", "trait:Egg! ?")]
    [InlineData("vertr\u00E4gt kiene Erdn\u00FCsse", "trait:Peanut! ?")]
    [InlineData("Blubberallergie", " ?")]
    public void AnythingUnclear_IsToBeLookedAt(string text, string expected) => Assert.Equal(expected, Read(text));

    /// <summary>A "not" at the end counts for the whole list, and where it may not, the food asks to be looked at.</summary>
    [Theory]
    [InlineData("Vertr\u00E4gt N\u00FCsse, Milch und Eier nicht", "lactose! trait:Egg trait:Milk! trait:TreeNuts")]
    [InlineData("Robin isst N\u00FCsse, Fisch und Eier nicht", "trait:Egg trait:Fish trait:TreeNuts")]
    [InlineData("Kann Erdn\u00FCsse, N\u00FCsse und Sesam nicht essen", "trait:Peanut trait:Sesame trait:TreeNuts")]
    [InlineData("Vertr\u00E4gt Weizen und Roggen schlecht", "trait:Rye trait:Wheat")]
    [InlineData("Vertr\u00E4gt Weizen und Roggen nicht gut", "trait:Rye trait:Wheat")]
    [InlineData("Vertr\u00E4gt Weizen und Roggen nicht, Sesam", "trait:Rye trait:Sesame trait:Wheat")]
    [InlineData("Mag Pilze und Fisch nicht", "taste:Pilze trait:Fish")]
    [InlineData("isst vegetarisch und N\u00FCsse nicht", "diet:Vegetarian trait:TreeNuts")]
    [InlineData("Tolerates milk and eggs badly", "lactose! trait:Egg trait:Milk!")]
    [InlineData("Come nueces, huevos y leche nunca", "lactose! trait:Egg trait:Milk! trait:TreeNuts")]
    [InlineData("vertr\u00E4gt N\u00FCsse, aber Fisch nicht", "trait:Fish trait:TreeNuts!")]
    [InlineData("Vertr\u00E4gt Fisch, N\u00FCsse aber nicht", "trait:Fish! trait:TreeNuts!")]
    [InlineData("vertr\u00E4gt N\u00FCsse, isst sie aber nicht", "trait:TreeNuts!")]
    [InlineData("Kann N\u00FCsse essen und Fisch nicht", "trait:Fish trait:TreeNuts!")]
    [InlineData("Kann N\u00FCsse essen, Sesam vertragen und Fisch nicht", "trait:Fish trait:Sesame! trait:TreeNuts!")]
    [InlineData("Vertr\u00E4gt N\u00FCsse und Fisch nicht so gut", "trait:Fish! trait:TreeNuts! ?")]
    [InlineData("Darf keinen Fisch essen und N\u00FCsse essen", "trait:Fish trait:TreeNuts!")]
    [InlineData("Vertr\u00E4gt N\u00FCsse, aber nicht roh", "trait:TreeNuts! ?")]
    [InlineData("Vertr\u00E4gt Eier, isst sie nur gekocht", "trait:Egg! ?")]
    [InlineData("Can't eat fish and eat nuts", "trait:Fish trait:TreeNuts!")]
    public void NotOfTheWholeList_CountsForAllOfIt(string text, string expected) => Assert.Equal(expected, Read(text));

    [Theory]
    [InlineData("vertr\u00E4gt Fisch, aber keine N\u00FCsse", "trait:Fish! trait:TreeNuts")]
    [InlineData("Can eat eggs but not nuts", "trait:Egg! trait:TreeNuts")]
    [InlineData("isst Fisch und vertr\u00E4gt N\u00FCsse nicht", "trait:Fish! trait:TreeNuts")]
    [InlineData("vertr\u00E4gt keine N\u00FCsse, isst Fisch", "trait:Fish! trait:TreeNuts")]
    public void NotOfOneFood_StaysThere(string text, string expected) => Assert.Equal(expected, Read(text));

    [Theory]
    [InlineData("Does not eat nuts, eggs or milk", "lactose! trait:Egg trait:Milk! trait:TreeNuts")]
    [InlineData("They do not eat nuts", "trait:TreeNuts")]
    [InlineData("N\u00FCsse und Fisch vermeiden", "trait:Fish trait:TreeNuts")]
    public void PlainNegatives_AreUnderstood(string text, string expected) => Assert.Equal(expected, Read(text));

    /// <summary>Words for eating, being able to or a limit leave open what holds.</summary>
    [Theory]
    [InlineData("Kann Z\u00F6liakie haben", "trait:Gluten!", "de")]
    [InlineData("Kann Anaphylaxie haben bei N\u00FCssen", "trait:TreeNuts!", "de")]
    [InlineData("Kaum vertr\u00E4gt er N\u00FCsse", "trait:TreeNuts! ?", "de")]
    [InlineData("Wenig vertr\u00E4gt sie Milch", "lactose! trait:Milk! ?", "de")]
    [InlineData("Niemand vertr\u00E4gt N\u00FCsse", "trait:TreeNuts! ?", "de")]
    [InlineData("Vertr\u00E4gt Gluten schwer", "trait:Gluten!", "de")]
    [InlineData("Vertr\u00E4gt Milch sehr schwer", "lactose! trait:Milk!", "de")]
    [InlineData("Robin hat eine Laktoseintoleranz. Vertr\u00E4gt Gluten schwer", "lactose trait:Gluten!", "de")]
    [InlineData("Zeitweise vertr\u00E4gt er N\u00FCsse", "trait:TreeNuts! ?", "de")]
    [InlineData("Zeitweise vertr\u00E4gt er N\u00FCsse und isst Fisch", "trait:Fish! trait:TreeNuts! ?", "de")]
    [InlineData("Selten isst sie N\u00FCsse und vertr\u00E4gt Fisch", "trait:Fish! trait:TreeNuts! ?", "de")]
    [InlineData("Vertr\u00E4gt N\u00FCsse, reagiert aber stark", "trait:TreeNuts!", "de")]
    [InlineData("Vertr\u00E4gt N\u00FCsse, ist aber allergisch", "trait:TreeNuts!", "de")]
    [InlineData("Vertr\u00E4gt N\u00FCsse, reagiert stark und isst keinen Fisch", "trait:Fish trait:TreeNuts!", "de")]
    [InlineData("N\u00FCsse, isst Fisch", "trait:Fish! trait:TreeNuts!", "de")]
    [InlineData("N\u00FCsse, Sesam vertr\u00E4gt sie", "trait:Sesame! trait:TreeNuts!", "de")]
    [InlineData("Darf Fisch", "trait:Fish!", "de")]
    [InlineData("Keine Z\u00F6liakie", "trait:Gluten! ?", "de")]
    [InlineData("May react severely to peanuts", "trait:Peanut!", "en")]
    [InlineData("Can react to nuts", "trait:TreeNuts!", "en")]
    [InlineData("May have coeliac disease", "trait:Gluten!", "en")]
    [InlineData("May have anaphylaxis with nuts", "trait:TreeNuts!", "en")]
    [InlineData("Eating nuts is severe", "trait:TreeNuts!", "en")]
    [InlineData("Hardly tolerates nuts", "trait:TreeNuts! ?", "en")]
    [InlineData("Barely tolerates milk", "lactose! trait:Milk! ?", "en")]
    [InlineData("Apenas tolera la leche", "lactose! trait:Milk! ?", "es")]
    public void WordsThatMayMeanEither_AskToBeLookedAt(string text, string expected, string language) =>
        Assert.Equal(expected, Read(text, UiLanguage.Find(language)));

    /// <summary>
    /// Sentences that say, or seem to say, that a food is tolerated. The app never decides that: each one once
    /// lost an allergy or would have, so whatever they name has to be proposed and looked at.
    /// </summary>
    [Theory]
    [InlineData("Vertr\u00E4gt Milch mit Laktase", "lactose! trait:Milk!", "de")]
    [InlineData("Trinkt Milch mit Laktase", "lactose! trait:Milk!", "de")]
    [InlineData("Tolerates milk with lactase", "lactose! trait:Milk!", "en")]
    [InlineData("Can drink milk with lactase", "lactose! trait:Milk!", "en")]
    [InlineData("Tolera la leche con lactasa", "lactose! trait:Milk!", "es")]
    [InlineData("Vertr\u00E4gt N\u00FCsse mit DAO", "histamine! trait:TreeNuts!", "de")]
    [InlineData("Isst Low FODMAP", "fodmap!", "de")]
    [InlineData("Eats a low FODMAP diet", "fodmap!", "en")]
    [InlineData("Eats all but nuts", "trait:TreeNuts!", "en")]
    [InlineData("Tolerates all but milk", "lactose! trait:Milk!", "en")]
    [InlineData("Can eat everything but nuts", "trait:TreeNuts! ?", "en")]
    [InlineData("Vertr\u00E4gt alles ausser N\u00FCsse", "trait:TreeNuts! ?", "de")]
    [InlineData("Come todo menos nueces", "trait:TreeNuts! ?", "es")]
    [InlineData("Problem: Milch trinken", "lactose! trait:Milk!", "de")]
    [InlineData("Vorsicht: isst N\u00FCsse", "trait:TreeNuts!", "de")]
    [InlineData("Danger: eating nuts", "trait:TreeNuts!", "en")]
    [InlineData("Robin: vertr\u00E4gt N\u00FCsse", "trait:TreeNuts! ?", "de")]
    [InlineData("Never eats nuts and drinks milk", "lactose! trait:Milk! trait:TreeNuts", "en")]
    [InlineData("Vertr\u00E4gt N\u00FCsse? Nein", "trait:TreeNuts!", "de")]
    public void ATolerableSoundingFood_IsProposedAllTheSame(string text, string expected, string language) =>
        Assert.Equal(expected, Read(text, UiLanguage.Find(language)));

    [Theory]
    [InlineData("Verboten: N\u00FCsse essen", "trait:TreeNuts", "de")]
    [InlineData("Tabu: Milch trinken", "lactose! trait:Milk!", "de")]
    [InlineData("Forbidden: eating nuts", "trait:TreeNuts", "en")]
    [InlineData("Prohibido: comer nueces", "trait:TreeNuts", "es")]
    public void AHeadingThatForbids_IsNoName(string text, string expected, string language)
    {
        Assert.Equal(expected, Read(text, UiLanguage.Find(language)));
        Assert.All(new PersonReader(Texts.For(UiLanguage.Find(language)!), Kitchen).Statements(text), s => Assert.Null(s.Name));
    }

    /// <summary>A dislike never counts for a verdict, so it must not stand where a reaction is meant.</summary>
    [Theory]
    [InlineData("Mag keine N\u00FCsse und vertr\u00E4gt sie auch nicht", "trait:TreeNuts!", "de")]
    [InlineData("Mag keine N\u00FCsse, ist allergisch", "trait:TreeNuts!", "de")]
    [InlineData("Mag keine N\u00FCsse, reagiert darauf", "trait:TreeNuts!", "de")]
    [InlineData("Mag keine N\u00FCsse. Reagiert darauf", "trait:TreeNuts!", "de")]
    [InlineData("Mag keine N\u00FCsse. Davon bekommt er Ausschlag", "trait:TreeNuts!", "de")]
    [InlineData("Mag keine N\u00FCsse, reagiert komisch", "trait:TreeNuts! ?", "de")]
    [InlineData("Mag keine N\u00FCsse. Muss davon erbrechen", "trait:TreeNuts! ?", "de")]
    [InlineData("Mag keine Erdn\u00FCsse. Hat einen Epipen", "trait:Peanut!", "de")]
    [InlineData("Mag keine Erdn\u00FCsse und keine Pilze. Muss davon erbrechen", "own:Pilze trait:Peanut! ?", "de")]
    [InlineData("Doesn't like peanuts. They make her throat swell", "trait:Peanut! ?", "en")]
    [InlineData("No le gusta el marisco. Le sienta mal", "trait:Crustaceans! trait:Molluscs! ?", "es")]
    [InlineData("Mag keine Pilze, aber nur roh", "own:Pilze! ?", "de")]
    [InlineData("Doesn't like nuts and is allergic", "trait:TreeNuts!", "en")]
    [InlineData("Mag keine Pilze und isst gern", "taste:Pilze", "de")]
    [InlineData("Mag keine N\u00FCsse und keinen Fisch, ist allergisch", "trait:Fish trait:TreeNuts!", "de")]
    [InlineData("Mag N\u00FCsse und Fisch nicht, ist allergisch", "trait:Fish trait:TreeNuts!", "de")]
    [InlineData("Mag keine N\u00FCsse, keinen Fisch und keine Eier. Reagiert mit Ausschlag", "trait:Egg trait:Fish trait:TreeNuts!", "de")]
    [InlineData("Mag keine N\u00FCsse und keinen Fisch, reagiert allergisch darauf", "trait:Fish trait:TreeNuts!", "de")]
    [InlineData("Luca mag keine N\u00FCsse und mag keinen Fisch, ist allergisch", "trait:Fish! trait:TreeNuts!", "de")]
    [InlineData("Mag keine N\u00FCsse und keinen Fisch wegen einer Allergie", "trait:Fish! trait:TreeNuts! ?", "de")]
    [InlineData("Mag keine N\u00FCsse. Mag keinen Fisch. Ist allergisch", "trait:Fish! trait:TreeNuts!", "de")]
    [InlineData("Mag keine N\u00FCsse und keinen Fisch. Reagiert komisch darauf", "trait:Fish trait:TreeNuts! ?", "de")]
    [InlineData("Ist allergisch, mag keine N\u00FCsse und keinen Fisch", "trait:Fish trait:TreeNuts! ?", "de")]
    [InlineData("Doesn't like nuts and doesn't like fish, is allergic", "trait:Fish! trait:TreeNuts!", "en")]
    [InlineData("No le gustan las nueces y no le gusta el pescado, es al\u00E9rgico", "trait:Fish! trait:TreeNuts!", "es")]
    [InlineData("Mag keine Pilze, hat eine Nussallergie", "taste:Pilze trait:TreeNuts", "de")]
    [InlineData("Isst Fleisch. Auf Fisch reagiert sie allergisch", "trait:Fish ?", "de")]
    public void DislikeWithAReaction_ProposesTheAllergen(string text, string expected, string language) =>
        Assert.Equal(expected, Read(text, UiLanguage.Find(language)));

    /// <summary>A reaction in words nobody knows counts for every dislike of its sentence, wherever it stands in it.</summary>
    [Theory]
    [InlineData("Mag keine Erdn\u00FCsse und keine Pilze, bekommt davon Atemnot", "own:Pilze! trait:Peanut! ?", "de")]
    [InlineData("Mag keine Erdn\u00FCsse und keinen Sesam und keine Eier, bekommt davon Atemnot", "trait:Egg! trait:Peanut! trait:Sesame ?", "de")]
    [InlineData("Mag keine N\u00FCsse und keinen Fisch, muss davon erbrechen", "trait:Fish! trait:TreeNuts! ?", "de")]
    [InlineData("Mag keine N\u00FCsse und keinen Fisch und muss davon erbrechen", "trait:Fish! trait:TreeNuts! ?", "de")]
    [InlineData("Mag keine Erdn\u00FCsse und keine Pilze (Atemnot)", "own:Pilze! trait:Peanut! ?", "de")]
    [InlineData("Mag keine Erdn\u00FCsse und keine Pilze, hat davon Asthma", "own:Pilze! trait:Peanut! ?", "de")]
    [InlineData("Mag keine Erdn\u00FCsse und keine Pilze - kriegt keine Luft", "own:Pilze! trait:Peanut! ?", "de")]
    [InlineData("Mag keine N\u00FCsse. Mag keinen Fisch, bekommt davon Atemnot", "trait:Fish! trait:TreeNuts! ?", "de")]
    [InlineData("Bekommt Atemnot, mag keine N\u00FCsse und keinen Fisch", "trait:Fish trait:TreeNuts! ?", "de")]
    [InlineData("Doesn't like peanuts and doesn't like mushrooms, they make her throat swell", "own:Pilz! trait:Peanut! ?", "en")]
    [InlineData("Doesn't like nuts and doesn't like fish and gets sick from them", "trait:Fish! trait:TreeNuts! ?", "en")]
    [InlineData("No le gustan los cacahuetes y no le gusta el pescado, le sientan mal", "trait:Fish! trait:Peanut! ?", "es")]
    public void DislikesNextToUnknownWords_ProposeTheAllergens(string text, string expected, string language) =>
        Assert.Equal(expected, Read(text, UiLanguage.Find(language)));

    /// <summary>What is listed and sent names every food the unknown words may be about, and still no name.</summary>
    [Theory]
    [InlineData("N\u00FCsse mag er nicht und Fisch mag er nicht, davon schwillt der Hals an", "Nüsse mag er nicht und Fisch mag er nicht, davon schwillt der Hals an")]
    [InlineData("Luca mag keine N\u00FCsse und mag keinen Fisch, davon schwillt der Hals an", "mag keine Nüsse und mag keinen Fisch, davon schwillt der Hals an")]
    [InlineData("Mag keine N\u00FCsse, isst kein Fleisch, mag keinen Fisch, w\u00FCrgt davon, hat Z\u00F6liakie", "Mag keine Nüsse, isst kein Fleisch, mag keinen Fisch, würgt davon")]
    public void UnknownWordsBehindDislikes_AreListedWithAllOfThem(string text, string open) =>
        Assert.Equal([open], new PersonReader(Texts.For(UiLanguage.German), Kitchen).Read(text).Open);

    /// <summary>"No problem with nuts" may mean that they are fine; a "not" about the food itself leaves no doubt.</summary>
    [Theory]
    [InlineData("Reagiert nicht auf N\u00FCsse", "trait:TreeNuts! ?", "de")]
    [InlineData("Auf N\u00FCsse reagiert er nicht", "trait:TreeNuts! ?", "de")]
    [InlineData("Reagiert auf N\u00FCsse und Fisch nicht", "trait:Fish! trait:TreeNuts! ?", "de")]
    [InlineData("Kein Problem mit N\u00FCssen", "trait:TreeNuts! ?", "de")]
    [InlineData("Hat kein Problem mit Fisch", "trait:Fish! ?", "de")]
    [InlineData("Vertr\u00E4gt N\u00FCsse ohne Probleme", "trait:TreeNuts! ?", "de")]
    [InlineData("Hat nichts gegen N\u00FCsse", "trait:TreeNuts! ?", "de")]
    [InlineData("No problem with nuts", "trait:TreeNuts! ?", "en")]
    [InlineData("Does not react to nuts", "trait:TreeNuts! ?", "en")]
    [InlineData("No reacciona a las nueces", "trait:TreeNuts! ?", "es")]
    [InlineData("Vertr\u00E4gt N\u00FCsse nicht, reagiert stark", "trait:TreeNuts", "de")]
    [InlineData("Vertr\u00E4gt keine N\u00FCsse (reagiert stark)", "trait:TreeNuts", "de")]
    [InlineData("Vertr\u00E4gt keine N\u00FCsse, starke Reaktion", "trait:TreeNuts", "de")]
    [InlineData("Vertr\u00E4gt N\u00FCsse nicht wegen Anaphylaxie", "trait:TreeNuts", "de")]
    [InlineData("Vorsicht keine N\u00FCsse", "trait:TreeNuts", "de")]
    [InlineData("Reagiert schlecht auf N\u00FCsse", "trait:TreeNuts", "de")]
    [InlineData("Reacts badly to nuts", "trait:TreeNuts", "en")]
    public void ADeniedReaction_AsksToBeLookedAt(string text, string expected, string language) =>
        Assert.Equal(expected, Read(text, UiLanguage.Find(language)));

    /// <summary>A food named as the exception is proposed like any other, but asks to be looked at.</summary>
    [Theory]
    [InlineData("Isst kein Fleisch, aber Fisch", "diet:Vegetarian! trait:Fish!", "de")]
    [InlineData("Isst kein Fleisch. Aber Fisch", "diet:Vegetarian! trait:Fish!", "de")]
    [InlineData("Vegetarisch, aber Fisch", "diet:Vegetarian trait:Fish!", "de")]
    [InlineData("No come carne pero pescado", "diet:Vegetarian! trait:Fish!", "es")]
    [InlineData("Vertr\u00E4gt keine N\u00FCsse, aber Mandeln (schon)", "trait:Almond! trait:TreeNuts", "de")]
    [InlineData("No nuts, but almonds", "trait:Almond! trait:TreeNuts", "en")]
    [InlineData("Allergisch auf N\u00FCsse, aber nicht auf Mandeln", "trait:Almond! trait:TreeNuts", "de")]
    [InlineData("Allergisch auf N\u00FCsse, nicht auf Mandeln", "trait:Almond! trait:TreeNuts", "de")]
    [InlineData("Allergisch auf N\u00FCsse, Mandeln nicht", "trait:Almond! trait:TreeNuts", "de")]
    [InlineData("Allergic to nuts but not to almonds", "trait:Almond! trait:TreeNuts", "en")]
    [InlineData("Vertr\u00E4gt Eier nicht, Fisch schon", "trait:Egg trait:Fish!", "de")]
    [InlineData("Los huevos no, el pescado s\u00ED", "trait:Egg trait:Fish!", "es")]
    [InlineData("Vegetarisch, aber keine N\u00FCsse", "diet:Vegetarian! trait:TreeNuts", "de")]
    [InlineData("Vegetarisch, aber Z\u00F6liakie", "diet:Vegetarian trait:Gluten", "de")]
    [InlineData("Nussallergie, keine Eier", "trait:Egg trait:TreeNuts", "de")]
    [InlineData("Vertr\u00E4gt keine N\u00FCsse, aber auch keine Eier", "trait:Egg trait:TreeNuts", "de")]
    [InlineData("Vertr\u00E4gt N\u00FCsse schon nicht", "trait:TreeNuts", "de")]
    public void AFoodNamedAsTheException_AsksToBeLookedAt(string text, string expected, string language) =>
        Assert.Equal(expected, Read(text, UiLanguage.Find(language)));

    /// <summary>What stayed open is shown and sent with the food it is about; alone nobody could place it.</summary>
    [Theory]
    [InlineData("Laktoseintoleranz, reagiert auf Blubber", "reagiert auf Blubber")]
    [InlineData("Laktoseintoleranz. Vertr\u00E4gt N\u00FCsse, aber nicht roh", "Vertr\u00E4gt N\u00FCsse, aber nicht roh")]
    [InlineData("Robin vertr\u00E4gt Mandeln, andere N\u00FCsse nicht", "vertr\u00E4gt Mandeln, andere N\u00FCsse nicht")]
    [InlineData("Hat Z\u00F6liakie, isst Fisch und Blubber nicht", "isst Fisch und Blubber nicht")]
    public void OpenWords_KeepTheFoodTheyAreAbout(string text, string open) =>
        Assert.Equal([open], new PersonReader(Texts.For(UiLanguage.German), Kitchen).Read(text).Open);

    /// <summary>
    /// A name is taken out of what is listed and sent, so a food nobody knows must not pass for one: in
    /// doubt the word stays, and with it the food.
    /// </summary>
    [Theory]
    [InlineData("Hafer vertr\u00E4gt sie nicht, N\u00FCsse und Eier auch nicht", "de")]
    [InlineData("Hafer ist tabu, N\u00FCsse auch", "de")]
    [InlineData("Hafer ist wegen Z\u00F6liakie tabu", "de")]
    [InlineData("Hafer ist bei Nussallergie gef\u00E4hrlich", "de")]
    [InlineData("Hafer ist mit N\u00FCssen nicht gut", "de")]
    [InlineData("Hafer hat Gluten", "de")]
    [InlineData("Hafer bekommt ihm nicht", "de")]
    [InlineData("Hafer schmeckt ihr nicht, N\u00FCsse auch nicht", "de")]
    [InlineData("Hafer vertr\u00E4gt sich nicht mit Milch", "de")]
    [InlineData("Hafer vertr\u00E4gt mein Sohn nicht", "de")]
    [InlineData("Hafer vertr\u00E4gt das Kind mit Z\u00F6liakie nicht", "de")]
    [InlineData("Hafer vertr\u00E4gt Luca nicht", "de")]
    [InlineData("Hafer vertr\u00E4gt Luca mit Nussallergie nicht", "de")]
    [InlineData("Hafer hat eine Allergie ausgel\u00F6st", "de")]
    [InlineData("Hafer darf nicht sein", "de")]
    [InlineData("Auf Hafer reagiert er stark", "de")]
    [InlineData("Auf Hafer reagiert Luca stark", "de")]
    [InlineData("Hafer: allergisch", "de")]
    [InlineData("Hafer: kein Problem", "de")]
    [InlineData("Hafer: verboten bei Nussallergie", "de")]
    [InlineData("Kind: Hafer verboten, N\u00FCsse auch", "de")]
    [InlineData("Hafer: Z\u00F6liakie", "de")]
    [InlineData("Hafer: N\u00FCsse, Milch", "de")]
    [InlineData("Hafer: Nussallergie", "de")]
    [InlineData("Hafer: reagiert allergisch", "de")]
    [InlineData("Hafer isst wegen Z\u00F6liakie niemand", "de")]
    [InlineData("Hafer vertr\u00E4gt bei Z\u00F6liakie nicht jeder", "de")]
    [InlineData("Hafer vertr\u00E4gt wegen der Z\u00F6liakie Luca nicht", "de")]
    [InlineData("Hafer vertr\u00E4gt mit Z\u00F6liakie niemand", "de")]
    [InlineData("Hafer vertr\u00E4gt wegen Z\u00F6liakie nicht", "de")]
    [InlineData("Hafer darf bei Z\u00F6liakie nicht sein", "de")]
    [InlineData("Hafer: coeliac disease", "en")]
    [InlineData("Hafer is forbidden", "en")]
    [InlineData("Hafer may contain nuts", "en")]
    [InlineData("Hafer she can't eat", "en")]
    [InlineData("Hafer has nuts", "en")]
    [InlineData("Hafer: allergic", "en")]
    [InlineData("Hafer is forbidden, nuts too", "en")]
    [InlineData("Hafer no tolera ella, nueces tampoco", "es")]
    [InlineData("Hafer es peligroso, nueces tambi\u00E9n", "es")]
    [InlineData("Hafer: prohibido", "es")]
    public void AnUnknownFoodInFront_IsNoName(string text, string language)
    {
        var reader = new PersonReader(Texts.For(UiLanguage.Find(language)!), Kitchen);
        Assert.All(reader.Statements(text), s => Assert.Null(s.Name));
        Assert.Contains(reader.Read(text).Open, o => o.Contains("Hafer", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Luca vertr\u00E4gt N\u00FCsse nicht", "Luca", "de")]
    [InlineData("Luca hat eine schwere Nussallergie", "Luca", "de")]
    [InlineData("Luca ist allergisch auf Blubber", "Luca", "de")]
    [InlineData("Luca ist Veganer", "Luca", "de")]
    [InlineData("Luca darf keine N\u00FCsse", "Luca", "de")]
    [InlineData("Mein Sohn Luca: N\u00FCsse, Milch", "Luca", "de")]
    [InlineData("Luca vertr\u00E4gt keinen Blubber", "Luca", "de")]
    [InlineData("Luca vertr\u00E4gt wegen Z\u00F6liakie keinen Weizen", "Luca", "de")]
    [InlineData("Luca vertr\u00E4gt leider keine N\u00FCsse", "Luca", "de")]
    [InlineData("Unser Sohn Luca vertr\u00E4gt Blubber nicht", "Luca", "de")]
    [InlineData("Luca is severely allergic to nuts", "Luca", "en")]
    [InlineData("Luca doesn't tolerate eggs", "Luca", "en")]
    [InlineData("My daughter Anna Lena can't eat nuts", "Anna Lena", "en")]
    [InlineData("Luca no tolera la leche", "Luca", "es")]
    [InlineData("Luca es cel\u00EDaco", "Luca", "es")]
    public void WhoeverIsSaidToHaveOrEatSomething_IsTheName(string text, string name, string language) =>
        Assert.Equal(name, new PersonReader(Texts.For(UiLanguage.Find(language)!), Kitchen).Statements(text)[0].Name);

    /// <summary>Traces matter most for severe allergies: named apart from the food they are still proposed, to be checked.</summary>
    [Theory]
    [InlineData("Nussallergie, reagiert auch auf Spuren", "traces:TreeNuts! trait:TreeNuts", "de")]
    [InlineData("Nussallergie. Reagiert auch auf Spuren", "traces:TreeNuts! trait:TreeNuts", "de")]
    [InlineData("Nussallergie. Auch Spuren", "traces:TreeNuts! trait:TreeNuts", "de")]
    [InlineData("Vertr\u00E4gt keine N\u00FCsse. Auch Spuren sind gef\u00E4hrlich", "traces:TreeNuts! trait:TreeNuts", "de")]
    [InlineData("Vertr\u00E4gt keine N\u00FCsse, auch keine Spuren", "traces:TreeNuts! trait:TreeNuts!", "de")]
    [InlineData("Nussallergie, reagiert auf winzige Spuren", "traces:TreeNuts! trait:TreeNuts! ?", "de")]
    [InlineData("Nussallergie und Eiallergie, reagiert auch auf Spuren", "traces:Egg! traces:TreeNuts! trait:Egg trait:TreeNuts", "de")]
    [InlineData("Nussallergie. Eiallergie. Auch Spuren", "traces:Egg! traces:TreeNuts! trait:Egg trait:TreeNuts", "de")]
    [InlineData("Nut allergy. Reacts to traces too", "traces:TreeNuts! trait:TreeNuts! ?", "en")]
    [InlineData("Can't eat nuts, also reacts to traces", "traces:TreeNuts! trait:TreeNuts", "en")]
    [InlineData("Alergia a las nueces. Reacciona tambi\u00E9n a trazas", "traces:TreeNuts! trait:TreeNuts", "es")]
    public void TracesInAClauseOfTheirOwn_AreProposed(string text, string expected, string language) =>
        Assert.Equal(expected, Read(text, UiLanguage.Find(language)));

    /// <summary>No setting holds them, so the person has to see that they were not taken over. There is nothing to send, either.</summary>
    [Theory]
    [InlineData("Kiwiallergie, auch Spuren")]
    [InlineData("Kiwiallergie, reagiert auch auf Spuren")]
    [InlineData("Laktoseintoleranz, auch Spuren")]
    public void TracesWithoutASetting_AreListed(string text)
    {
        var reader = new PersonReader(Texts.For(UiLanguage.German), Kitchen);
        Assert.Equal([text], reader.Read(text).Open);
        Assert.Equal([text], reader.Read(text).TracesLeft);
        Assert.Empty(PersonReview.Unread(reader, text, null));
    }

    /// <summary>"Vegetarian" is no allergy: whoever eats meat gets no such proposal, but sees that the words were not used.</summary>
    [Theory]
    [InlineData("Isst Fleisch", " ?", "de")]
    [InlineData("Isst Fleisch, aber keinen Fisch", "trait:Fish ?", "de")]
    [InlineData("Isst Fleisch, vertr\u00E4gt es aber nicht", "diet:Vegetarian!", "de")]
    [InlineData("Vertr\u00E4gt Fleisch und Fisch nicht", "diet:Vegetarian! trait:Fish", "de")]
    public void EatingMeat_IsNoDiet(string text, string expected, string language) =>
        Assert.Equal(expected, Read(text, UiLanguage.Find(language)));

    /// <summary>"Like" may mean "such as", and a dislike never counts for a verdict.</summary>
    [Theory]
    [InlineData("Can't eat nuts like almonds and cashews", "trait:Almond! trait:Cashew! trait:TreeNuts!", "en")]
    [InlineData("Avoids nuts like cashews", "trait:Cashew! trait:TreeNuts!", "en")]
    [InlineData("No nuts like cashews", "trait:Cashew! trait:TreeNuts!", "en")]
    [InlineData("Doesn't eat fish like salmon", "trait:Fish! ?", "en")]
    [InlineData("N\u00FCsse, mag keine Pilze", "own:Pilze! trait:TreeNuts!", "de")]
    [InlineData("Isst nicht gern Pilze", "own:Pilze!", "de")]
    public void DislikeNextToEating_ProposesTheAllergen(string text, string expected, string language) =>
        Assert.Equal(expected, Read(text, UiLanguage.Find(language)));

    [Theory]
    [InlineData("Vertr\u00E4gt Spuren von N\u00FCssen", "traces:TreeNuts! trait:TreeNuts!", "de")]
    [InlineData("Robin vertr\u00E4gt Spuren von N\u00FCssen", "traces:TreeNuts! trait:TreeNuts!", "de")]
    [InlineData("Isst kein Fleisch", "diet:Vegetarian!", "de")]
    [InlineData("Vertr\u00E4gt Fisch, isst aber keine N\u00FCsse", "trait:Fish! trait:TreeNuts", "de")]
    [InlineData("Vertr\u00E4gt Milch, hat aber eine Nussallergie", "lactose! trait:Milk! trait:TreeNuts", "de")]
    [InlineData("Vertr\u00E4gt Fisch, reagiert aber auf N\u00FCsse", "trait:Fish! trait:TreeNuts", "de")]
    [InlineData("Robin: vertr\u00E4gt Fisch", "trait:Fish! ?", "de")]
    [InlineData("Kann Fisch und Eier essen", "trait:Egg! trait:Fish!", "de")]
    [InlineData("Schwere Nussallergie", "trait:TreeNuts", "de")]
    [InlineData("Z\u00F6liakie, keine N\u00FCsse", "trait:Gluten trait:TreeNuts", "de")]
    [InlineData("Doesn't like nuts", "taste:N\u00FCsse", "en")]
    [InlineData("Robin can't eat nuts", "trait:TreeNuts", "en")]
    [InlineData("No le gustan los huevos", "taste:Eier", "es")]
    [InlineData("Robin no come nueces", "trait:TreeNuts", "es")]
    public void WhatEachPartSays_StaysWithIt(string text, string expected, string language) =>
        Assert.Equal(expected, Read(text, UiLanguage.Find(language)));

    [Fact]
    public void DoubtfulProposal_NamesTheWholeStatement() =>
        Assert.Equal(
            "vertr\u00E4gt N\u00FCsse, aber Fisch nicht",
            new PersonReader(Texts.For(UiLanguage.German), []).Read("Robin ist da. vertr\u00E4gt N\u00FCsse, aber Fisch nicht").Proposals.Single(p => p.Key == "trait:TreeNuts").Statement);

    [Theory]
    [InlineData("Robin is lactose intolerant, can't eat nuts and is vegetarian", "diet:Vegetarian lactose trait:TreeNuts")]
    [InlineData("No strawberries", "own:Erdbeere")]
    [InlineData("gluten free", "trait:Gluten")]
    public void English(string text, string expected) => Assert.Equal(expected, Read(text, UiLanguage.English));

    [Theory]
    [InlineData("Robin es intolerante a la lactosa y no come nueces", "lactose trait:TreeNuts")]
    [InlineData("Soy vegetariano", "diet:Vegetarian")]
    public void Spanish(string text, string expected) => Assert.Equal(expected, Read(text, UiLanguage.Spanish));

    /// <summary>"Soy" is a food in American Spanish and on labels, and "I am" in front of what someone is.</summary>
    [Theory]
    [InlineData("Alergia a nueces y soy", "trait:Soy trait:TreeNuts")]
    [InlineData("nueces, soy, leche", "lactose! trait:Milk! trait:Soy trait:TreeNuts")]
    [InlineData("Allergic to nuts and soy", "trait:Soy trait:TreeNuts")]
    [InlineData("Soy allergy, nut allergy", "trait:Soy trait:TreeNuts")]
    [InlineData("No como soy, vegetariano", "diet:Vegetarian! trait:Soy")]
    [InlineData("A soy al\u00E9rgica", "trait:Soy")]
    [InlineData("Soy extremadamente al\u00E9rgica a las nueces", "trait:Soy! trait:TreeNuts! ?")]
    [InlineData("Soy al\u00E9rgica a nueces y soy", "trait:Soy trait:TreeNuts")]
    [InlineData("Soy muy al\u00E9rgica a las nueces", "trait:TreeNuts")]
    [InlineData("Yo no soy vegetariano", "diet:Vegetarian!")]
    [InlineData("No como nueces y soy vegetariano", "diet:Vegetarian trait:TreeNuts")]
    [InlineData("Nueces, soy intolerante a la lactosa", "lactose trait:TreeNuts")]
    [InlineData("Soy cel\u00EDaca y no como huevos", "trait:Egg trait:Gluten")]
    public void SpanishSoy_IsAVerbOnlyWhereItCanBeOne(string text, string expected) => Assert.Equal(expected, Read(text, UiLanguage.Spanish));

    [Theory]
    [InlineData("Allergene: N\u00FCsse, Milch", "trait:Milk trait:TreeNuts")]
    [InlineData("Allergens: nuts, milk", "trait:Milk trait:TreeNuts")]
    [InlineData("Ern\u00E4hrung: vegan", "diet:Vegan")]
    [InlineData("Di\u00E4t: vegetarisch", "diet:Vegetarian")]
    [InlineData("Kreuzreaktion: Birke", "trait:BirchPollenFoods")]
    public void PlainHeadings_AreUnderstood(string text, string expected) => Assert.Equal(expected, Read(text));

    /// <summary>The full stop of an abbreviation ends no sentence, so no scraps are listed or sent.</summary>
    [Theory]
    [InlineData("z.B. N\u00FCsse, bzw. Mandeln", "trait:Almond trait:TreeNuts")]
    [InlineData("z. B. Histamin. N\u00FCsse", "histamine trait:TreeNuts")]
    [InlineData("e.g. nuts", "trait:TreeNuts")]
    [InlineData("p. ej. nueces", "trait:TreeNuts")]
    public void Abbreviations_EndNoSentence(string text, string expected) => Assert.Equal(expected, Read(text));

    [Fact]
    public void AllergyThatOnlyGoesTogetherWithFoods_LeadsToThem_ToBeLookedAt()
    {
        var reading = new PersonReader(Texts.For(UiLanguage.German), []).Read("Hausstaubmilbenallergie");
        Assert.All(reading.Proposals, p => Assert.True(p is { Check: true, Why: not null }));
        Assert.NotEmpty(reading.Proposals);
    }

    [Fact]
    public void QuoteIsWhatWasTyped() =>
        Assert.Equal("Haselnuss", Assert.Single(new PersonReader(Texts.For(UiLanguage.German), []).Read("allergisch auf Haselnuss").Proposals).Quote);

    /// <summary>The example in the empty field has to work, in every language of the app.</summary>
    [Theory]
    [MemberData(nameof(Languages))]
    public void TheExampleInTheField_IsUnderstood(string code) =>
        Assert.Equal(
            "diet:Vegetarian trait:Gluten trait:TreeNuts",
            Read(Texts.For(UiLanguage.Find(code)!)["People.Words.Placeholder"].Replace("z. B. ", "", StringComparison.Ordinal)
                .Replace("e.g. ", "", StringComparison.Ordinal).Replace("p. ej. ", "", StringComparison.Ordinal), UiLanguage.Find(code)));

    public static TheoryData<string> Languages() => [.. UiLanguage.All.Select(l => l.Code)];

    [Fact]
    public void EveryChoiceHasWords() => Assert.Empty(PersonChoice.Fixed.Except(PersonVocabulary.Settings));
}
