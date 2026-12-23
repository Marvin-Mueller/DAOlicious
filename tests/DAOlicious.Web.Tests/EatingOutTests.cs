using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.EatingOut;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>Kitchen card for eating out (ADR 0033): templates and the page.</summary>
public sealed class EatingOutTests : ProfileHostTestBase
{
    private static readonly AllergyCardTemplates Templates = AllergyCardTemplates.Shared;

    [Fact]
    public void Templates_HaveEveryKeyInEveryLanguage()
    {
        Assert.Equal(["de", "en", "es", "fr", "it", "pt"], Templates.Languages.Select(l => l.Code));
        foreach (var lang in Templates.Languages)
        {
            foreach (var key in AllergyCardTemplates.FixedKeys.Concat(AllergyCard.AllKeys))
            {
                Assert.True(
                    lang.Texts.TryGetValue(key, out var text) && !string.IsNullOrWhiteSpace(text),
                    $"Kitchen card template '{key}' is missing in '{lang.Code}' (EatingOut/allergy-card.json).");
            }

            Assert.Contains("{0}", lang["intro.party"], StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Templates_GermanAndEnglishAreReviewed_OthersSaySo()
    {
        Assert.All(Templates.Languages, l => Assert.Equal(l.Code is "de" or "en", l.Reviewed));
    }

    [Theory]
    [InlineData("fr", "de", "fr")]
    [InlineData(null, "es", "es")]
    [InlineData(null, "de", "de")]
    [InlineData("xx", "de", "de")]
    [InlineData(null, "nl", "en")]
    public void Pick_ChosenThenUiLanguageThenEnglish(string? chosen, string ui, string expected) =>
        Assert.Equal(expected, Templates.Pick(chosen, ui).Code);

    [Fact]
    public void Card_TextForSharing_HasBothParts()
    {
        var card = KitchenCard.For([IntoleranceSettings.Default], Templates.Pick("en", "de"));

        var text = card.ToText();

        Assert.StartsWith("Please note", text, StringComparison.Ordinal);
        Assert.Contains("Please leave out:", text, StringComparison.Ordinal);
        Assert.Contains("• milk, cream and fresh cheese such as cream cheese (lactose)", text, StringComparison.Ordinal);
        Assert.Contains("Could you tell me:", text, StringComparison.Ordinal);
        Assert.Contains("I cannot tolerate some foods.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Card_SeveralConcernedPeople_SaysHowMany()
    {
        var en = Templates.Pick("en", "de");
        var lactose = new IntoleranceSettings(false, true, true);
        var nothing = new IntoleranceSettings(false, false, true);

        Assert.StartsWith("2 people at this table", KitchenCard.For([IntoleranceSettings.Default, lactose], en).Intro, StringComparison.Ordinal);
        Assert.StartsWith("I cannot", KitchenCard.For([lactose, nothing], en).Intro, StringComparison.Ordinal);
        Assert.True(KitchenCard.For([nothing], en).IsEmpty);
    }

    [Fact]
    public void Card_DietsOnly_MakeNoMedicalClaim_AndCountOnlyTheConcerned()
    {
        var en = Templates.Pick("en", "de");
        var vegan = new IntoleranceSettings(false, false, true, Diet: Diet.Vegan);
        var vegetarian = new IntoleranceSettings(false, false, true, Diet: Diet.Vegetarian);
        var lactose = new IntoleranceSettings(false, true, true);

        var choice = KitchenCard.For([vegan, vegetarian], en);
        Assert.StartsWith("2 people at this table do not eat", choice.Intro, StringComparison.Ordinal);
        Assert.DoesNotContain("intolerance", choice.ToText(), StringComparison.OrdinalIgnoreCase);

        var mixed = KitchenCard.For([vegan, lactose], en);
        Assert.StartsWith("I cannot tolerate", mixed.Intro, StringComparison.Ordinal);
        Assert.Contains("intolerance or allergy", mixed.Note, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_ShowsTheCardForTodayFor_InTheUiLanguage()
    {
        var html = await Client.GetStringAsync(new Uri("/eating-out", UriKind.Relative));

        Assert.Contains("id=\"kitchen-card\"", html, StringComparison.Ordinal);
        Assert.Contains("lang=\"de\"", html, StringComparison.Ordinal);
        Assert.Contains("Bitte beachten", html, StringComparison.Ordinal);
        Assert.Contains("(Histamin)", html, StringComparison.Ordinal);
        Assert.Contains("data-card-full", html, StringComparison.Ordinal);
        Assert.Contains("data-tour=\"kitchen-card-language\"", html, StringComparison.Ordinal);
        Assert.Contains("class=\"audience\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("audience__out", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_OtherLanguage_ShowsItAndSaysWhenUnchecked()
    {
        var html = await Client.GetStringAsync(new Uri("/eating-out?language=fr", UriKind.Relative));

        Assert.Contains("Merci de noter", html, StringComparison.Ordinal);
        Assert.Contains("aria-current=\"true\"", html, StringComparison.Ordinal);
        Assert.Contains("noch nicht gepr", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_OnePerson_ShowsOnlyTheirCard_AndLinksBack()
    {
        var html = await Client.GetStringAsync(new Uri($"/eating-out?person={LactoseOnly.Id}&language=en", UriKind.Relative));

        Assert.Contains("(lactose)", html, StringComparison.Ordinal);
        Assert.DoesNotContain("(histamine)", html, StringComparison.Ordinal);
        Assert.Contains($"href=\"/profile/person/{LactoseOnly.Id}\" class=\"back-link\"", html, StringComparison.Ordinal);
        Assert.Contains("Für <strong>Nur Laktose</strong>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("allergy-card__person", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_ForTwo_EachGetsAPartOfTheirOwn_AndLanguageSelectKeepsThem()
    {
        var html = await Client.GetStringAsync(new Uri(
            $"/eating-out?person={LactoseOnly.Id}&for={LactoseOnly.Id}&toggle={ProfileStore.DefaultId}&language=en", UriKind.Relative));

        // The person who opened it comes first, then the one added.
        var lactose = html.IndexOf("<h4 class=\"allergy-card__person\">Nur Laktose</h4>", StringComparison.Ordinal);
        var standard = html.IndexOf("<h4 class=\"allergy-card__person\">Standard</h4>", StringComparison.Ordinal);
        Assert.InRange(lactose, 0, standard - 1);
        Assert.Contains("(histamine)", html[standard..], StringComparison.Ordinal);
        Assert.Contains("2 people at this table", html, StringComparison.Ordinal);
        Assert.Contains("Für <strong>Nur Laktose, Standard</strong>", html, StringComparison.Ordinal);
        var form = html[html.IndexOf("class=\"eat__languages", StringComparison.Ordinal)..html.IndexOf("</form>", html.IndexOf("class=\"eat__languages", StringComparison.Ordinal), StringComparison.Ordinal)];
        Assert.Contains($"name=\"person\" value=\"{LactoseOnly.Id}\"", form, StringComparison.Ordinal);
        Assert.Contains($"name=\"for\" value=\"{LactoseOnly.Id}\"", form, StringComparison.Ordinal);
        Assert.Contains($"name=\"for\" value=\"{ProfileStore.DefaultId}\"", form, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_TheLastPersonStays()
    {
        var html = await Client.GetStringAsync(new Uri(
            $"/eating-out?for={LactoseOnly.Id}&toggle={LactoseOnly.Id}&language=en", UriKind.Relative));

        Assert.Contains("Für <strong>Nur Laktose</strong>", html, StringComparison.Ordinal);
        Assert.Contains("aria-disabled=\"true\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Party_StartsWithMe_ThenTheOpeningPerson_ElseTodayFor()
    {
        var me = new PersonProfile("me", "Ich", IntoleranceSettings.Default);
        var robin = new PersonProfile("robin", "Robin", new IntoleranceSettings(false, true, true));
        var guest = new PersonProfile("guest", "Gast", IntoleranceSettings.Default);
        IReadOnlyList<PersonProfile> people = [robin, me, guest];

        Assert.Equal(["me"], Ids(CardParty.Choose(people, null, null, null, me, people)));
        Assert.Equal(["robin"], Ids(CardParty.Choose(people, null, null, robin, me, people)));
        Assert.Equal(["robin", "me", "guest"], Ids(CardParty.Choose(people, null, null, null, null, people)));
        Assert.Equal(["me", "robin"], Ids(CardParty.Choose(people, ["me"], "robin", null, me, people)));
        Assert.Equal(["me"], Ids(CardParty.Choose(people, ["me", "robin"], "robin", null, me, people)));
        Assert.Equal(["me"], Ids(CardParty.Choose(people, ["me"], "me", null, me, people)));
        Assert.Equal(["me"], Ids(CardParty.Choose(people, ["unknown"], "unknown", null, me, people)));

        static string[] Ids(IReadOnlyList<PersonProfile> chosen)
        {
            return [.. chosen.Select(p => p.Id)];
        }
    }

    [Fact]
    public void Card_ForPeople_NamesEachPartOnlyWhenThereAreSeveral()
    {
        var en = Templates.Pick("en", "de");
        var robin = new CardPerson("Robin", new IntoleranceSettings(false, true, true));
        var kim = new CardPerson("Kim", IntoleranceSettings.Default);
        var nothing = new CardPerson("Sam", new IntoleranceSettings(false, false, true));

        var alone = KitchenCard.For([robin, nothing], en);
        Assert.Null(Assert.Single(alone.Parts).Name);

        var two = KitchenCard.For([robin, kim], en);
        Assert.Equal(["Robin", "Kim"], two.Parts.Select(p => p.Name));
        Assert.Contains("(lactose)", Assert.Single(two.Parts[0].Avoid).Text, StringComparison.Ordinal);
        Assert.Contains(two.Parts[1].Avoid, line => line.Text.Contains("(histamine)", StringComparison.Ordinal));
        var text = two.ToText();
        Assert.Contains("Please leave out:\n\nRobin\n• ", text.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        Assert.Contains("\nKim\n• ", text.ReplaceLineEndings("\n"), StringComparison.Ordinal);
    }

    [Fact]
    public void Card_TracesToo_SaysSoUnderThatLineOnly()
    {
        var person = new IntoleranceSettings(false, false, true)
        {
            Avoid = FoodTraits.Hazelnut | FoodTraits.Lupin,
            TracesToo = FoodTraits.Hazelnut,
        };

        var card = KitchenCard.For([person], Templates.Pick("en", "de"));

        Assert.Equal(["not even traces"], card.Avoid.Select(l => l.Traces).OfType<string>());
        var text = card.ToText().ReplaceLineEndings("\n");
        Assert.Contains("• hazelnuts – not even traces\n", text, StringComparison.Ordinal);
        Assert.Contains("• lupin\n", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("de", "Hafer sind in Ordnung – auch keine Spuren von Weizen oder Dinkel")]
    [InlineData("en", "oats are fine – not even traces of wheat or spelt")]
    [InlineData("es", "avena están bien – ni siquiera trazas de trigo o espelta")]
    [InlineData("fr", "avoine conviennent – pas même des traces de blé ou d'épeautre")]
    [InlineData("it", "avena vanno bene – nemmeno tracce di frumento o farro")]
    [InlineData("pt", "aveia estão bem – nem mesmo vestígios de trigo ou espelta")]
    public void Card_WheatTraces_NameWheatNotTheGrainsThatAreFine(string language, string expected)
    {
        var person = new IntoleranceSettings(false, false, true) { Avoid = FoodTraits.Wheat, TracesToo = FoodTraits.Wheat };

        var text = KitchenCard.For([person], Templates.Pick(language, "de")).ToText().ReplaceLineEndings("\n");

        Assert.Contains($"{expected}\n", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("de", "Weizen und Dinkel", "Roggen, auch in", "Gerste und Hafer sind in Ordnung")]
    [InlineData("en", "wheat and spelt", "rye, including in", "barley and oats are fine")]
    [InlineData("es", "trigo y espelta", "centeno, también en", "cebada y avena están bien")]
    [InlineData("fr", "blé et épeautre", "seigle, y compris", "orge et avoine conviennent")]
    [InlineData("it", "frumento e farro", "segale, anche in", "orzo e avena vanno bene")]
    [InlineData("pt", "trigo e espelta", "centeio, também em", "cevada e aveia estão bem")]
    public void Card_WheatAndRye_CallNeitherFine(string language, string wheat, string rye, string fine)
    {
        var both = new IntoleranceSettings(false, false, true) { Avoid = FoodTraits.Wheat | FoodTraits.Rye };
        var ryeAndGluten = both with { Avoid = FoodTraits.Gluten | FoodTraits.Rye };

        var lines = KitchenCard.For([both], Templates.Pick(language, "de")).Avoid.Select(l => l.Text).ToList();

        Assert.Equal(2, lines.Count);
        Assert.StartsWith(wheat, lines[0], StringComparison.Ordinal);
        Assert.StartsWith(rye, lines[1], StringComparison.Ordinal);
        Assert.All(lines, l => Assert.Equal(fine, l.Split(';')[1].Trim()));
        Assert.All(KitchenCard.For([ryeAndGluten], Templates.Pick(language, "de")).Avoid, l => Assert.DoesNotContain(";", l.Text, StringComparison.Ordinal));
    }

    [Fact]
    public void Templates_LineThatEndsOnWhatIsFine_NamesTheAllergenInItsTraces()
    {
        // Such sentences put the exception behind a semicolon in every language, or into an ending of its own.
        foreach (var lang in Templates.Languages)
        {
            var bare = TraitText.Traceable
                .Select(trait => $"avoid.trait.{trait}")
                .Where(key => (lang[key].Contains(';', StringComparison.Ordinal) || lang.Texts.ContainsKey($"{key}.fine")) && !lang.Texts.ContainsKey($"{key}.traces"));
            Assert.Empty(bare);
        }
    }

    [Fact]
    public async Task EntryPoints_TabAndPersonPage()
    {
        var home = await Client.GetStringAsync(new Uri("/", UriKind.Relative));
        var person = await Client.GetStringAsync(new Uri($"/profile/person/{LactoseOnly.Id}", UriKind.Relative));

        Assert.Contains("href=\"/eating-out/menu\" class=\"nav-item", home, StringComparison.Ordinal);
        Assert.Contains($"href=\"/eating-out?person={LactoseOnly.Id}\"", person, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_ShareSheet_OffersImageTextAndPrint()
    {
        var html = await Client.GetStringAsync(new Uri("/eating-out?language=fr", UriKind.Relative));

        Assert.Contains("popovertarget=\"card-share\"", html, StringComparison.Ordinal);
        Assert.Contains("data-card-image=\"kitchen-card\" data-file-name=\"kitchen-card-fr.png\"", html, StringComparison.Ordinal);
        Assert.Contains("data-share-from=\"kitchen-card-text\" data-share-title=\"Merci de noter\"", html, StringComparison.Ordinal);
        Assert.Contains("data-print", html, StringComparison.Ordinal);
        Assert.Contains("id=\"kitchen-card-text\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_ChosenLanguage_IsRememberedOnThisDevice()
    {
        using var choose = await Client.GetAsync(new Uri("/eating-out?language=it", UriKind.Relative));
        var cookie = Assert.Single(choose.Headers.GetValues("Set-Cookie"), c => c.StartsWith(CardLanguageMemory.CookieName, StringComparison.Ordinal));
        Assert.StartsWith($"{CardLanguageMemory.CookieName}=it;", cookie, StringComparison.Ordinal);

        using var again = new HttpRequestMessage(HttpMethod.Get, "/eating-out");
        again.Headers.Add("Cookie", $"{CardLanguageMemory.CookieName}=it");
        var html = await (await Client.SendAsync(again)).Content.ReadAsStringAsync();

        Assert.Contains("lang=\"it\"", html, StringComparison.Ordinal);
        Assert.Contains("Per favore, attenzione", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/eating-out?language=xx", null)]
    [InlineData("/eating-out", "xx")]
    public async Task Page_UnknownLanguage_IsNeitherRememberedNorUsed(string url, string? remembered)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        if (remembered is not null)
        {
            req.Headers.Add("Cookie", $"{CardLanguageMemory.CookieName}={remembered}");
        }

        using var resp = await Client.SendAsync(req);
        var html = await resp.Content.ReadAsStringAsync();

        Assert.DoesNotContain(
            resp.Headers.TryGetValues("Set-Cookie", out var set) ? set : [],
            c => c.StartsWith(CardLanguageMemory.CookieName, StringComparison.Ordinal));
        Assert.Contains("Bitte beachten", html, StringComparison.Ordinal);
    }
}
