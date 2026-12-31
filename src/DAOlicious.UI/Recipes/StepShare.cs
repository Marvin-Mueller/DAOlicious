using System.Text.RegularExpressions;
using DAOlicious.Data;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// Whether a step may take only a share of a food, for <see cref="StepAmounts"/>. All questions are asked the safe way
/// round: the sentence has to lead up to the food in a known, plain way, a rest on a later screen is a rest of this
/// food unless it surely is one of something else, and so is a word that may be another name of it.
/// </summary>
internal static partial class StepShare
{
    /// <summary>
    /// Whether nothing unknown stands between the start of the clause and the food, so no word that could mean a share
    /// ("Überwiegend Mehl", "vielleicht noch Milch"). Of a list of foods ("Mehl, Zucker und Butter") the first one is asked.
    /// </summary>
    public static bool LeadsPlainlyTo(string before, int line, IReadOnlyList<RecipeIngredientDto> ingredients)
    {
        var rest = before.TrimEnd();

        // "Olive" of the "olive oil": the food's own name.
        var name = AnyWord().Matches($"{ingredients[line].Item} {ingredients[line].CanonicalName}").Select(m => StepWork.Fold(m.Value)).ToHashSet();
        while (LastWord().Match(rest) is { Success: true } part && name.Contains(StepWork.Fold(part.Value)))
        {
            rest = rest[..part.Index].TrimEnd();
        }

        while (rest.Length > 0)
        {
            rest = BracketAtEnd().Replace(rest, "");
            if (ListJoin().Match(rest) is { Success: true } join)
            {
                rest = rest[..join.Index].TrimEnd();
                rest = BracketAtEnd().Replace(rest, "");
                if (LastWord().Match(rest) is not { Success: true } listed || !ingredients.Any(line => StepIngredients.Names(line, listed.Value)))
                {
                    return true;
                }

                rest = rest[..listed.Index].TrimEnd();
                continue;
            }

            if (LastWord().Match(rest) is not { Success: true } last)
            {
                return ClauseStart().IsMatch(rest);
            }

            var word = StepWork.Fold(last.Value);
            if (Lead().IsMatch(word))
            {
                return true;
            }

            // German nouns are capitalised: one in the middle of a clause describes no food.
            var startsClause = ClauseStart().IsMatch(rest[..last.Index]);
            if (!Describing().IsMatch(word) || (char.IsUpper(last.Value[0]) && !startsClause))
            {
                return false;
            }

            rest = rest[..last.Index].TrimEnd();
        }

        return true;
    }

    /// <summary>Whether a later <paramref name="screen"/> uses the line's food again: a rest of it, or the food under another name.</summary>
    public static bool UsesAgain(string screen, int line, IReadOnlyList<RecipeIngredientDto> ingredients)
    {
        var words = AnyWord().Matches(screen);
        return Enumerable.Range(0, words.Count).Any(n =>
            (IsRest(words, n) && !IsOfSomethingElse(screen, words, n, line, ingredients))
            || (Liquid().IsMatch(At(words, n)) && (More().IsMatch(At(words, n - 1)) || (PoursOn().IsMatch(At(words, n + 1)) && IsLiquid(ingredients[line]))))
            || IsOtherName(words[n].Value, line, ingredients));
    }

    /// <summary>
    /// Whether the text around the food's word uses it a second time under a shorter name ("Olivenöl erhitzen. Kartoffeln
    /// mit Öl beträufeln."). "Im Öl" points back to what is in the pan already.
    /// </summary>
    public static bool NamedTwice(string before, string behind, int line, IReadOnlyList<RecipeIngredientDto> ingredients) =>
        AnyWord().Matches(before).Any(word => IsOtherName(word.Value, line, ingredients))
        || AnyWord().Matches(behind).Any(word => IsOtherName(word.Value, line, ingredients) && !PointsBack().IsMatch(StepWork.Fold(behind[..word.Index])));

    /// <summary>
    /// Whether the fat of the screen <paramref name="at"/> is for frying one piece after another ("Butter erhitzen. Pfannkuchen
    /// nacheinander backen."): each takes a bit of it. What was stirred into a dough is all in there.
    /// </summary>
    public static bool FriesInTurns(IReadOnlyList<string> screens, int at, RecipeIngredientDto line) =>
        FatName().IsMatch(NameOf(line)) && !StepWork.MixIn(StepWork.Fold(screens[at])).Success
        && screens.Skip(at).Any(screen => InTurns().IsMatch(StepWork.Fold(screen)) && StepWork.IsHot(screen));

    /// <summary>
    /// Whether the steps up to a repeat ("Schichten wiederholen", "bis alles aufgebraucht ist") use the food of the screen
    /// <paramref name="at"/> bit by bit: it is one of the layers, or nothing was stirred together from there on
    /// (what went into a batter is all in there, however often the baking is repeated).
    /// </summary>
    public static bool IsRepeated(IReadOnlyList<string> screens, int at)
    {
        for (var n = at; n < screens.Count; n++)
        {
            var folded = StepWork.Fold(screens[n]);
            var repeats = Repeats().IsMatch(folded);
            if (!repeats && !(n > at && MoreLayers().IsMatch(folded)))
            {
                continue;
            }

            // "Repeat the layers", and no step before calls them layers: any of them may be one.
            var firstLayer = Enumerable.Range(0, n).FirstOrDefault(i => Layers().IsMatch(StepWork.Fold(screens[i])), repeats && Layers().IsMatch(folded) ? 0 : n);
            if (at >= firstLayer || !Enumerable.Range(at, n - at).Any(i => StepWork.MixIn(StepWork.Fold(screens[i])).Success))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether a word may mean the line's food though it is not its name: the end or the start of it ("Öl" for the "Olivenöl",
    /// "Knoblauch" for the "Knoblauchzehen"), or its kind ("Käse" for the Gouda). Not when another line is called that.
    /// </summary>
    private static bool IsOtherName(string word, int line, IReadOnlyList<RecipeIngredientDto> ingredients)
    {
        var folded = StepWork.Fold(word);
        return !NoFood().IsMatch(folded)
            && !StepIngredients.Names(ingredients[line], word)
            && !ingredients.Any(other => StepIngredients.Names(other, word) && !StepIngredients.IsWiderName(other, word))
            && (IsKindOf(folded, ingredients[line])
                || ((folded.Length > 3 || ShortFood().IsMatch(folded))
                    && (EndsWith(ingredients[line], folded)
                        // "Reis" is no "Reisessig" when a "Basmatireis" is there too.
                        || (folded.Length > 3 && char.IsUpper(word[0]) && OwnWords(ingredients[line]).Any(name => name != folded && name.StartsWith(folded, StringComparison.Ordinal))
                            && !ingredients.Any(other => EndsWith(other, folded))))));
    }

    /// <summary>Whether a longer word of the line ends with that one, in whatever number ("Tomate" of the "Kirschtomaten").</summary>
    private static bool EndsWith(RecipeIngredientDto line, string folded) =>
        OwnWords(line).Any(name => name != folded
            && (name.EndsWith(folded, StringComparison.Ordinal) || StepIngredients.Stem(name).EndsWith(StepIngredients.Stem(folded), StringComparison.Ordinal)));

    /// <summary>"Käse", "Kräuter": what a recipe may call a line by its kind; its department says which kinds it can be.</summary>
    private static bool IsKindOf(string folded, RecipeIngredientDto line)
    {
        var name = NameOf(line);
        return (Cheese().IsMatch(folded) && line.Department is null or "dairy" && !OtherDairy().IsMatch(name))
            || (Herbs().IsMatch(folded) && line.Department is null or "produce" or "spices" && HerbName().IsMatch(name))
            || (NutsOrSeeds().IsMatch(folded) && NutName().IsMatch(name))
            || (Fat().IsMatch(folded) && FatName().IsMatch(name))
            || (Stock().IsMatch(folded) && Stock().IsMatch(name));
    }

    private static string NameOf(RecipeIngredientDto line) => StepWork.Fold($"{line.Item} {line.CanonicalName} {line.RawText}");

    private static bool IsLiquid(RecipeIngredientDto line) =>
        LiquidUnit().IsMatch(line.Unit ?? "") || Stock().IsMatch(NameOf(line)) || LiquidName().IsMatch(NameOf(line));

    private static IEnumerable<string> OwnWords(RecipeIngredientDto line) =>
        AnyWord().Matches($"{line.RawText} {line.Item} {line.CanonicalName}").Select(m => StepWork.Fold(m.Value));

    private static string At(MatchCollection words, int n) => n >= 0 && n < words.Count ? StepWork.Fold(words[n].Value) : "";

    private static bool IsRest(MatchCollection words, int n)
    {
        var word = At(words, n);
        // "Let the dough rest", "Rest for an hour": the verb, not what is left.
        return word == "REST"
            ? At(words, n - 1) is "THE" || (char.IsUpper(words[n].Value[0]) && !RestsAWhile().IsMatch(At(words, n + 1)))
            : RestWord().IsMatch(word)
                || (word == "LEFT" && (At(words, n - 1) is "IS" or "S" || At(words, n + 1) == "OVER"))
                || (OtherOrSecond().IsMatch(word) && HalfOrPart().IsMatch(At(words, n + 1)));
    }

    /// <summary>What the rest is one of: a mixture, the other ingredients, time, or a food that names another line.</summary>
    private static bool IsOfSomethingElse(string screen, MatchCollection words, int rest, int line, IReadOnlyList<RecipeIngredientDto> ingredients)
    {
        var own = OwnWords(ingredients[line]).ToList();
        for (var n = rest + 1; n < words.Count && n <= rest + 5; n++)
        {
            var between = screen[(words[n - 1].Index + words[n - 1].Length)..words[n].Index];
            var word = StepWork.Fold(words[n].Value);
            if (between.Any(c => !char.IsWhiteSpace(c) && !char.IsDigit(c)) || EndsTheName().IsMatch(word))
            {
                return false;
            }

            if (Between().IsMatch(word))
            {
                continue;
            }

            // "Öl" for the "Olivenöl", "Sauce" for the "Sojasauce".
            if (StepIngredients.Names(ingredients[line], words[n].Value) || own.Exists(name => OneIsPartOf(name, word)))
            {
                return false;
            }

            if (Mixture().IsMatch(word)
                || (Vegetables().IsMatch(word) && ingredients[line].Department is { } department && department != "produce")
                || ingredients.Index().Any(other => other.Index != line && Means(other.Item, words[n].Value, word)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether a word surely means that line: its own name, or a part of it ("Öl" for the "Rapsöl"), but not a kind of
    /// food that others are too ("Käse" may be the Gouda although there is a "Frischkäse").
    /// </summary>
    private static bool Means(RecipeIngredientDto line, string word, string folded) =>
        (StepIngredients.Names(line, word) && !StepIngredients.IsWiderName(line, word))
        || (folded == "EI" && StepIngredients.Names(line, "Eier"))
        || (folded.Length > 2 && !KindOfFood().IsMatch(folded)
            && AnyWord().Matches($"{line.RawText} {line.Item}").Select(m => StepWork.Fold(m.Value))
                .Any(name => name == folded || (char.IsUpper(word[0]) && OneIsPartOf(name, folded))));

    /// <summary>"Öl" of the "Olivenöl", "Knoblauch" of the "Knoblauchzehen".</summary>
    private static bool OneIsPartOf(string name, string word) =>
        name.EndsWith(word, StringComparison.Ordinal) || (word.Length > 3 && name.StartsWith(word, StringComparison.Ordinal));

    private const RegexOptions Options = RegexOptions.CultureInvariant;

    [GeneratedRegex(@"\p{L}[\p{L}\p{M}]*", Options, RegexLimits.MatchMs)]
    private static partial Regex AnyWord();

    [GeneratedRegex(@"\p{L}[\p{L}\p{M}]*(?:-\p{L}+)*$", Options, RegexLimits.MatchMs)]
    private static partial Regex LastWord();

    [GeneratedRegex(@"\s*\([^()]*\)$", Options, RegexLimits.MatchMs)]
    private static partial Regex BracketAtEnd();

    [GeneratedRegex(@"(?:,|(?<!\p{L})(?:und|sowie|and|y|e))$", RegexOptions.IgnoreCase | Options, RegexLimits.MatchMs)]
    private static partial Regex ListJoin();

    [GeneratedRegex(@"(?:^|[.,;:!?])\s*$", Options, RegexLimits.MatchMs)]
    private static partial Regex ClauseStart();

    /// <summary>What a food may follow without anything being said about how much: prepositions, "dann", a vessel, a cook's order.</summary>
    [GeneratedRegex(
        @"^(?:MIT|SAMT|IN|IM|ZU|ZUR|ZUM|UNTER|UEBER|AUF|AN|PLUS|SIE|DANN|DANACH|ANSCHLIESSEND|NUN|JETZT|ZUERST|ZUNAECHST|INZWISCHEN|WAEHRENDDESSEN|UNTERDESSEN|SCHLIESSLICH|ZULETZT|DARIN|DAZU|DARAUF|DARUEBER|DARUNTER|GIB|GEBE"
        + @"|\w*(?:SCHUESSEL|PFANNE|TOPF|FORM|BLECH|MIXER|TELLER|SCHALE|BECHER|KUECHENMASCHINE)|WOK|ZWISCHENZEIT|HITZE|SCHLUSS|ENDE"
        + @"|WITH|INTO|TO|OVER|ON|UNDER|THEN|NOW|FIRST|NEXT|FINALLY|MEANWHILE|ADD|STIR|MELT|HEAT|PEEL|CUT|CHOP|DICE|SLICE|MINCE|GRATE|HALVE|MIX|COMBINE|WHISK|BEAT|FRY|SAUTE|COOK|BOIL|SIMMER|BAKE|ROAST|BROWN|SEAR|WASH|RINSE|DRAIN|POUR|PUT|PLACE|LAY|ARRANGE|FOLD|TOSS|SEASON|BLEND|KNEAD|CREAM|TOAST|SOAK|CRUSH|MASH|SPREAD|SERVE|REMOVE|USE|BOWL|PAN|POT|SKILLET|SAUCEPAN"
        + @"|CON|EN|SOBRE|A|AL|LUEGO|DESPUES|MIENTRAS|AHORA|PRIMERO|(?:ANAD|AGREG|INCORPOR|MEZCL|DERR[EI]T|FUND|CALI?ENT|PEL|CORT|PIC|COC|CUEC|HERV|HIERV|FRE|FRI|SOFR|SALTE|DOR|LAV|BAT|AMAS|PON|VI?ERT|ECH|TROCE|RALL|ESCURR)\w*)$", Options, RegexLimits.MatchMs)]
    private static partial Regex Lead();

    /// <summary>An article, or an adjective or participle by its ending; adverbs that end alike are none.</summary>
    [GeneratedRegex(
        @"^(?!\w*WEISE$|(?:BEINAHE|GERNE?|LIEBER|BESSER|IMMER|WIEDER|WEITER|ABER|OHNE|OBEN|EBEN|NEBEN|GEGEN|ZWISCHEN|SONDERN)$)(?:DE[NRMS]|DIE|DAS|THE|EL|LA|LOS|LAS|\w{2,}E[NRMS]?|\w{2,}ED|HOT|COLD|SOFT|WARM|FRESH|DRY|RAW)$", Options, RegexLimits.MatchMs)]
    private static partial Regex Describing();

    [GeneratedRegex(@"^(?:RESTLICH\w*|RESTE?S|\w{3,}REST|BEISEITEGE\w+|ZURUECK(?:GE|BE)HALTEN\w*|AUFGEHOBENE\w*|RESERVED|RESERVAD\w*|UEBRIG(?!ENS)\w*|VERBLIEBEN\w*|VERBLEIBEND\w*|REMAINING|REMAINDER|LEFTOVERS?|RESTANTES?|RESTO|SOBRANTES?|SOBRAN?|QUEDAN?|DEMAS)$", Options, RegexLimits.MatchMs)]
    private static partial Regex RestWord();

    [GeneratedRegex(@"^(?:FOR|THE|IT|UNTIL|COVERED|AT|IN|ON|OVERNIGHT|UNCOVERED|BRIEFLY)$", Options, RegexLimits.MatchMs)]
    private static partial Regex RestsAWhile();

    [GeneratedRegex(@"^(?:ANDERE[NRMS]?|ZWEITE[NRMS]?|LETZTE[NRMS]?|OTHER|SECOND|LAST|OTRA|SEGUNDA|ULTIM[AO])$", Options, RegexLimits.MatchMs)]
    private static partial Regex OtherOrSecond();

    [GeneratedRegex(@"^(?:HAELFTE|TEILS?|DRITTELS?|VIERTELS?|PORTION|HALF|PART|THIRD|QUARTER|MITAD|PARTE|TERCIO|CUARTO)$", Options, RegexLimits.MatchMs)]
    private static partial Regex HalfOrPart();

    /// <summary>Stands between "the rest" and what it is one of.</summary>
    [GeneratedRegex(@"^(?:HAELFTE|TEILS?|DRITTELS?|VIERTELS?|PORTION|HALF|PART|THIRD|QUARTER|MITAD|PARTE|TERCIO|CUARTO|DE[RSNM]|DIE|DAS|VON|VOM|OF|THE|DEL?|LA|EL|LOS|LAS)$", Options, RegexLimits.MatchMs)]
    private static partial Regex Between();

    [GeneratedRegex(@"^(?:MIT|UND|ODER|IN|INS|IM|AUF|UEBER|UNTER|AN|ZU[MR]?|FUER|DANN|DAR\w+|DAZU|WITH|AND|OR|ON|OVER|INTO|TO|FOR|CON|Y|E|EN|SOBRE|PARA|A)$", Options, RegexLimits.MatchMs)]
    private static partial Regex EndsTheName();

    [GeneratedRegex(@"^(?:KAESE|CHEESE|QUESO)$", Options, RegexLimits.MatchMs)]
    private static partial Regex Cheese();

    /// <summary>What lies beside the cheese in the fridge and is never called that.</summary>
    [GeneratedRegex(@"MILCH|BUTTER|RAHM|SAHNE|JOGH?URT|\bEI(?:ER|GELB|WEISS|KLAR)?\b|SCHMAND|CREME|MARGARINE|KEFIR|HEFE|TEIG|\bMILK|CREAM(?! CHEESE)|YOGH?URT|\bEGGS?\b|\bLECHE|\bNATA\b|MANTEQUILLA|YOGUR|\bHUEVO", Options, RegexLimits.MatchMs)]
    private static partial Regex OtherDairy();

    [GeneratedRegex(@"^(?:FLUESSIGKEIT|LIQUID|LIQUIDO)$", Options, RegexLimits.MatchMs)]
    private static partial Regex Liquid();

    /// <summary>"Flüssigkeit nachgiessen": some of what was poured in before.</summary>
    [GeneratedRegex(@"^(?:NACH|AN|AUF|ZU|DAZU|HINZU|UEBER)(?:ZU)?(?:GIESS|GEB|FUELL|FUEG)\w*$", Options, RegexLimits.MatchMs)]
    private static partial Regex PoursOn();

    [GeneratedRegex(@"^(?:ML|CL|DL|L|LITER|LITRES?|LITERS?|LITROS?)$", RegexOptions.IgnoreCase | Options, RegexLimits.MatchMs)]
    private static partial Regex LiquidUnit();

    [GeneratedRegex(@"MILCH\b|RAHM\b|SAHNE\b|WEIN\b|SAFT\b|WASSER\b|\bBIER\b|\bMILK\b|\bCREAM\b|\bWINE\b|\bJUICE\b|\bLECHE\b|\bNATA\b|\bVINO\b|\bZUMO\b", Options, RegexLimits.MatchMs)]
    private static partial Regex LiquidName();

    /// <summary>One and the same thing by several names.</summary>
    [GeneratedRegex(@"(?:BRUEHE|BOUILLON|FOND|STOCK|BROTH|CALDO)\b", Options, RegexLimits.MatchMs)]
    private static partial Regex Stock();

    [GeneratedRegex(@"^(?:\w*FETTE?S?|FAT|GRASA)$", Options, RegexLimits.MatchMs)]
    private static partial Regex Fat();

    /// <summary>What a pan is greased with; a nut butter is none.</summary>
    [GeneratedRegex(@"(?<!NUSS|MANDEL|KAKAO|\bPEANUT |\bALMOND |\bNUT )BUTTER\b|MARGARINE|SCHMALZ\b|\bGHEE\b|OEL\b|FETT\b|\bOIL\b|\bLARD\b|\bACEITE\b|\bMANTEQUILLA|\bMANTECA", Options, RegexLimits.MatchMs)]
    private static partial Regex FatName();

    [GeneratedRegex(@"NACHEINANDER|PORTIONSWEISE|\bONE AFTER (?:THE OTHER|ANOTHER)|\bONE BY ONE\b|\bAT A TIME\b|\bIN BATCHES\b|\bUN[AO] (?:A|POR) UN[AO]\b|\b(?:EN|POR) TANDAS\b", Options, RegexLimits.MatchMs)]
    private static partial Regex InTurns();

    [GeneratedRegex(@"^(?:MEHR|WIEDER|NOCHMALS?|WEITERE|ETWAS|MORE|EXTRA|SOME|MAS)$", Options, RegexLimits.MatchMs)]
    private static partial Regex More();

    [GeneratedRegex(@"^(?:KRAEUTERN?|HERBS?|HIERBAS?)$", Options, RegexLimits.MatchMs)]
    private static partial Regex Herbs();

    [GeneratedRegex(@"PETERSILIE|PETERLI|BASILIKUM|SCHNITTLAUCH|KORIANDER|\bDILL|MINZE|THYMIAN|ROSMARIN|OREGANO|MAJORAN|SALBEI|KERBEL|ESTRAGON|KRESSE|PARSLEY|BASIL\b|CHIVE|CILANTRO|CORIANDER|\bMINT\b|THYME|ROSEMARY|\bSAGE\b|TARRAGON|PEREJIL|ALBAHACA|CEBOLLINO|ENELDO|\bMENTA|TOMILLO|ROMERO|SALVIA", Options, RegexLimits.MatchMs)]
    private static partial Regex HerbName();

    [GeneratedRegex(@"^(?:NUESSEN?|KERNEN?|SAMEN|NUTS?|SEEDS?|KERNELS?|NUEZ|NUECES|SEMILLAS?)$", Options, RegexLimits.MatchMs)]
    private static partial Regex NutsOrSeeds();

    [GeneratedRegex(@"NUSS|NUESS|MANDEL|PISTAZIE|CASHEW|PEKAN|PECAN|KERNE|SESAM|SAMEN|ALMOND|PISTACHIO|SEEDS?\b|NUTS?\b|ALMENDRA|PINON|NUEZ|NUECES|AVELLANA|SEMILLA", Options, RegexLimits.MatchMs)]
    private static partial Regex NutName();

    /// <summary>Food words of three letters; other short words ("der" in "Koriander") say nothing.</summary>
    [GeneratedRegex(@"^(?:OEL|TEE|OIL)$", Options, RegexLimits.MatchMs)]
    private static partial Regex ShortFood();

    /// <summary>Small words and states that a food's name happens to end or start with ("auch" in "Lauch", "ohne" in "Bohne", "Frisch" in "Frischkäse").</summary>
    [GeneratedRegex(@"^(?:AUCH|OHNE|EINE[NRMS]?|EINS|ALLE[NRMS]?|UNTER|INNEN|AUSSEN|EBEN|OBEN|SEHR|DANN|WARM|KALT|WEICH|FEIN|GROB|KLEIN\w*|GROSS\w*|FRISCH\w*|SAUER|WEISS\w*|ROTE[NRMS]?|GRUENE?[NRMS]?|SCHWARZ\w*|GANZE?[NRMS]?|HALB|BACK\w*|BRAT\w*|KOCH\w*|STUECKE?N?|WUERFELN?|SCHEIBEN?|STREIFEN|STANGEN?|BLATT|BLAETTERN?|GLAS|DOSE|BUND|FRESH|WHOLE|LARGE|SMALL|SLICED?|CHOPPED|INTO|OVER|WITH|FROM|THEN|PARA|SOBRE|HASTA|FRESC[AO]S?|PICAD[AO]S?|CUCHARAD\w*|GRAM\w*)$", Options, RegexLimits.MatchMs)]
    private static partial Regex NoFood();

    [GeneratedRegex(@"\b(?:IM|IN (?:DEM|DIESEM|THE|THAT)|EN EL)(?: \w+)?\s*$", Options, RegexLimits.MatchMs)]
    private static partial Regex PointsBack();

    [GeneratedRegex(@"WIEDERHOL|\bSO (?:WEITER|FORT)|\bWEITER\w*(?: SO)? \w*SCHICHT|WEITERSCHICHT|\bUSW\b|(?:AUF|VER)GEBRAUCHT|\bVORGANG\b|\bBIS DIE FORM VOLL|\b(?:EBENSO|GENAUSO|GLEICH) VERFAHREN|\bREPEAT|\b(?:CONTINUE|KEEP(?: ON)?) LAYER|\bUNTIL (?:\w+ ){1,4}(?:USED|FULL)\b|\bDO THE SAME\b|\bUSED UP|\bHA(?:Z|CER|GA) LO MISMO|\bREPET|\bREPIT|\bAGOTAR|\bACABAR (?:CON )?(?:TODO|LOS|LAS)", Options, RegexLimits.MatchMs)]
    private static partial Regex Repeats();

    /// <summary>Further layers, whatever is done with them; the first one took only a share.</summary>
    [GeneratedRegex(@"\b(?:NOCH|WEITERE[NRS]?|(?:NAECHST|ZWEIT|DRITT|NEU|LETZT)E[NRS]?|MORE|ANOTHER|FURTHER|SECOND|THIRD|NEXT|FINAL|OTRAS?|SEGUNDA|TERCERA|SIGUIENTES?) (?:\w+ ){0,2}?(?:\w*SCHICHT(?:EN)?|LAGEN?|LAYERS?|CAPAS?)\b", Options, RegexLimits.MatchMs)]
    private static partial Regex MoreLayers();

    [GeneratedRegex(@"SCHICHT|\bLAGEN?\b|\bLAYER|\bCAPAS?\b", Options, RegexLimits.MatchMs)]
    private static partial Regex Layers();

    /// <summary>Something made of several foods, the other ingredients, or no food at all.</summary>
    [GeneratedRegex(
        @"^(?:\w*(?:ZUTATEN|SAUCE|SOSSE|TEIGE?S?|MARINADE|FUELLUNG|MASSE|MISCHUNG|DRESSING|GLASUR|GUSS|FLADEN|ZEIT|HITZE|WASSERS?)|MINUTEN?|STUNDEN?"
        + @"|INGREDIENTS?|MIXTURE|DOUGH|BATTER|FILLING|TIME|MINUTES?|HOURS?|WATER|INGREDIENTES?|SALSA|MASA|MEZCLA|RELLENO|MARINADA|TIEMPO|MINUTOS?|AGUA)$", Options, RegexLimits.MatchMs)]
    private static partial Regex Mixture();

    [GeneratedRegex(@"^(?:KAESES?|FLEISCH(?:ES)?|FISCH(?:ES)?|NUESSEN?|KERNEN?|KRAEUTERN?|GEWUERZEN?|BEEREN|CHEESE|MEAT|FISH|NUTS|SEEDS|HERBS|SPICES|BERRIES|QUESO|CARNE|PESCADO|NUECES|HIERBAS|ESPECIAS)$", Options, RegexLimits.MatchMs)]
    private static partial Regex KindOfFood();

    [GeneratedRegex(@"^(?:\w*GEMUESES?|VEGETABLES|VEGGIES|VERDURAS?)$", Options, RegexLimits.MatchMs)]
    private static partial Regex Vegetables();
}
