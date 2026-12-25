# What's new in DAOlicious (German)

<!-- German user changelog shown on the app's "News" page. Source of versions and entry keys;
     CHANGELOG.md (English) and es.md follow it entry by entry (CI checks it). No "Technical" group here:
     purely technical changes are listed under "Technical" in CHANGELOG.md only.
     New entries go into changelog.d/ (one file per change, ADR 0023), not here. -->

## 2026.12.19

### Verbessert
- Die Rezeptsuche zeigt dir bei leerem Feld, was du zuletzt gesucht hast; ein Tipp sucht es wieder. Das bleibt auf diesem Gerät. <!-- spot:/recipes search -->
- Hat das Gericht von heute ein Foto, beginnt die „Heute“-Karte jetzt damit, mit Mahlzeit, Zeit und Ampel auf einem Glasstreifen. <!-- spot:/ today-card -->
- Die Rezeptliste beginnt jetzt mit der Suche und einem runden Filterknopf, darunter steht „Für“. „Zeigen: Passende · Alle“ findest du jetzt oben im Filter, und die „Heute“-Karte ist eine schlichte Papierkarte. <!-- spot:/recipes filter-sheet -->
- Die Rezeptliste zeigt jetzt auch auf dem Handy Fotokarten, zwei nebeneinander, mit der Ampel auf dem Foto. Der Titel steht jetzt in einer Zeile mit „?“ und deinem Profilknopf, die Markierung in der Tab-Leiste gleitet beim Wechseln mit, und neben der geschrumpften Tab-Leiste sitzt ein runder Suchknopf. In der Personenliste stehst du zuoberst, mit einem Ring statt „Das bist du“. <!-- spot:/recipes -->
- Beim Scrollen wandert der Titel in die obere Leiste, und auf langen Seiten schrumpft die Tab-Leiste zu einem runden Knopf; nach oben scrollen oder antippen öffnet sie wieder. Auf Tablet und Computer stehen die Bereiche jetzt in einer Glasleiste links. Das „?“ öffnet die Hilfe zur Seite, auf der du bist, mit „Zeig’s mir“ für ihren Rundgang, und die Hilfe lässt sich durchsuchen. <!-- spot:/shopping -->
- In „Angepasst“ verschwinden weggelassene Zutaten jetzt einfach aus den Schritten, statt bei jeder Erwähnung „weglassen“ anzuzeigen; braucht ein Satz das Wort noch, ist es dezent durchgestrichen. Ein Rezept, bei dem drei oder mehr Zutaten ohne Ersatz wegfallen würden oder die Brühe einer Suppe, ist jetzt „Passt nicht“ und sagt, warum. <!-- spot:/recipe/* recipe-dock -->
- Ruhiger: Knöpfe und gewählte Chips sind jetzt dunkel und hell statt grün, damit nur die Ampel laut ist. Die obere Leiste hat keine Fläche mehr, die Seite verläuft sanft darunter. Blätter schweben als Glas, und Glas-Bedienelemente leuchten unter dem Finger sanft auf. <!-- spot:/recipes import -->
- Auf dem Handy schweben die Leisten unten jetzt als runde Glasleisten, und Glasknöpfe fangen an ihren Kanten Licht ein und federn beim Tippen leicht. <!-- spot:/recipe/* recipe-dock -->

## 2026.12.12

### Neu
- **Was ist das?** Zutaten, die es im normalen Supermarkt selten gibt, etwa Soba, Mirin, Galgant oder Schmand, haben jetzt ein kleines „?“ in der Zutatenliste. Ein Tipp sagt, was es ist, wo du es bekommst und was du stattdessen nehmen kannst; es erscheinen nur Alternativen, die alle vertragen, für die du kochst. <!-- spot:/recipe/* ingredients -->
- **Zutaten-Icons**: Kleine Zeichnungen neben den Zutaten auf der Rezeptseite und im Kochmodus helfen dir, Knoblauch oder Butter auf einen Blick zu finden. Eine getauschte Zeile zeigt ihren Ersatz. <!-- spot:/recipe/* ingredients -->
- **Metrisch oder US-Maße**: Unter Einstellungen → „Sprache und Maße“ wählst du metrisch oder US. Rezepte zeigen Mengen dann in Gramm und Millilitern oder in Cups, Unzen und Pfund, Ofentemperaturen in °C oder °F. <!-- spot:/profile measures -->
- **Berechtigungen auf einen Blick**: Einstellungen → App → Berechtigungen zeigt, ob dieses Gerät DAOlicious Mitteilungen und die Kamera erlaubt, und wie du das auf dem iPhone oder im Browser änderst. <!-- spot:/profile permissions -->
- **Testergebnis in deine Einstellungen**: Am Ende eines Low-FODMAP-Tests schlägt das Tagebuch ein Ergebnis vor und du wählst: „Vertragen“, „Bis 125 g Milch“, „Wenig davon ist okay“, „Nicht vertragen“ oder „Später nochmal testen“. Deine Wahl landet direkt in den Einstellungen der Person, die Rezepte zählen sofort neu; „Rückgängig“ nimmt sie zurück, solange die Pause läuft. Die Liste der Gruppen zeigt danach das letzte Ergebnis. <!-- spot:/diary diary-phase -->

### Verbessert
- Auch das Speichern eines geprüften Entwurfs läuft jetzt im Hintergrund: Du bist sofort zurück in der Rezeptliste, „Wird gespeichert …“ neben dem „+“ zeigt es, und ein kurzer Hinweis sagt, dass du weitermachen kannst. Für Rezepte aus den USA und Indien gibt es jetzt eine gemeinsame Auswahl „USA, Indien (Cup 240 ml)“. <!-- spot:/recipes import -->
- Importieren hält dich nicht mehr auf einer Warteseite fest: Nach Link, Foto oder Text bist du zurück in der Rezeptliste, wo „Wird gelesen …“ neben dem „+“ den Import zeigt, bis er fertig ist. Dann steht dort „Rezept ist da“ oder was schiefging, und ein Gerät mit eingeschalteten Erinnerungen bekommt auch eine Mitteilung. <!-- spot:/recipes import -->
- Eigene Rezepte bekommen auch einen Link als Quelle, etwa den Instagram-Post, von dem deine Screenshots stammen: auf der Prüf- oder Bearbeitungsseite unter „Woher stammt es?“, neben dem Kochbuch. <!-- spot:/import -->
- Hat ein übersetztes Rezept die falschen Maße angenommen (etwa ein indisches Rezept als britisches), wählst du auf der Prüfseite unter „Maße aus“ das richtige Land: Die Mengen werden aus den Originalzeilen neu umgerechnet. Der Knopf dort heißt jetzt einfach „Speichern“, und offene Entwürfe stehen in der Rezeptliste neben „+“. <!-- spot:/import import-drafts -->
- Bei Histamin gibt es für Zitronen- und Limettensaft, der über Salat, Dip oder Gemüse kommt, jetzt Sumach als Ersatz: Das säuerliche Gewürz ist auf der Histaminliste gut verträglich. Der Hinweis sagt, dass Sumach zur Familie von Cashew und Pistazie gehört. <!-- spot:/recipe/* recipe-why -->
- Die Pflanzendrinks als Ersatz für Buttermilch werden jetzt mit Branntweinessig statt Zitronensaft gesäuert: Die Histaminliste führt Zitrone als Liberator, Branntweinessig als gut verträglich. <!-- spot:/recipe/* recipe-why -->
- **Englische Seitenadressen**: Links der App heißen jetzt /shopping, /week oder /share. Ältere Links und Lesezeichen öffnen nicht mehr; richte auf dem iPhone den Teilen-Kurzbefehl mit der Anleitung neu ein. <!-- spot:/guide/share share-shortcut -->
- **Histamin-Tests**: In der Histamin-Testphase begleitet das Tagebuch jetzt einen Test mit einem Lebensmittel, das du eintippst, wie bei den FODMAP-Tests: drei Tage mit steigender Menge, die du festlegst, ein Tagescheck, eine Pause und ein Ergebnis für deine eigenen Listen („Verträgt trotzdem“ bis zu einer Menge oder „Verträgt nicht“). Lebensmittel mit einem Allergen oder einer Ernährungsform, die du meidest, lassen sich nicht zu Hause testen. <!-- spot:/diary diary-phase -->
- Für Butterkekse (auch Butterguetzli und Sablés) gibt es jetzt einen pflanzlichen Ersatz: vegane Butterkekse, oder glutenfreie vegane Kekse, wenn du auch Gluten meidest. Auch ein Biskuitboden hat jetzt einen glutenfreien Ersatz: mit glutenfreier Mehlmischung selbst backen. <!-- spot:/recipe/* recipe-adapt -->
- Was du unter „Verträgt nicht“ einträgst, gilt jetzt auch für Mark und Püree daraus: „Tomaten“ zählt auch für Tomatenmark und Tomatenpüree, „Vanille“ für Vanillemark. <!-- spot:/recipe/* recipe-why -->
- Sesam zum Bestreuen von Brötchen, Salaten oder Wok-Gerichten bekommt jetzt geröstete Kürbiskerne als Ersatz, ohne Sesam und ohne Histamin-Hinweis. Sesampaste teilt sich die Ersatzvorschläge von Tahin, und Sesamöl zählt nicht mehr als Sesamkörner. <!-- spot:/recipe/* recipe-why -->
- **Robusterer Teilen-Kurzbefehl fürs iPhone**: Die Anleitung ergänzt jetzt die Aktion „URL codieren“, damit geteilte Links ganz ankommen. Ist dein Kurzbefehl älter, sagt dir das die Import-Seite nach dem Teilen und führt zur Anleitung. <!-- spot:/guide/share share-shortcut -->
- Bei Histamin gibt es für Essiggurken, Cornichons und andere eingelegte Gurken in Salat, Sauce oder Dip jetzt fein gewürfelte frische Gurke mit einem Spritzer Branntweinessig als Ersatz. Das Gewürzaroma fehlt; wo die Gurken das Gericht tragen, gibt es weiterhin keinen Ersatz. <!-- spot:/recipe/* recipe-why -->
- **Maßeinheiten klar benannt**: Die Wahl unter „Sprache und Maße“ sagt jetzt, was sie zeigt: „Metrisch (g, ml, °C)“ oder „US (Cups, oz, °F)“. Importierte Rezepte lesen Cups nach ihrer Herkunft: Eine britische, australische oder japanische Cup wird mit ihrer eigenen Größe umgerechnet. <!-- spot:/profile measures -->
- **Mengen, die man abmessen kann**: Umgerechnete Mengen landen jetzt auf Schritten, die Waage und Messbecher zeigen (35 g statt 37 g), und unter einem Kilo oder Liter steht Gramm oder Milliliter (130 g statt 0.13 kg). <!-- spot:/recipe/* -->
- **Personen auf einen Blick**: Die Seite einer Person ist jetzt eine kurze Liste (Portion, Unverträglichkeiten, Allergien, eigene Erfahrung, Ernährung, Geschmack) mit dem aktuellen Wert; tipp eine Zeile an, ändere sie im Blatt und dann „Speichern“. Häufige Allergene und Ernährungsweisen haben ein kleines Symbol. <!-- spot:/profile/person/* person-age-group -->
- **Rezepte in anderen Sprachen**: Ein Rezept auf Englisch oder in einer anderen Sprache (Foto, Text, Beitrag oder Link) wird beim Import übersetzt, Cups, Unzen und °F werden in Gramm, Milliliter und °C umgerechnet, damit jede Zutat bewertet wird. Du liest es danach wie gewohnt in deiner App-Sprache. <!-- spot:/import import-photo -->
- Ein Begriff überall: Aus „Weitere Leute“ wird „Weitere Personen“, und auch sonst heißt es in der App „Personen“. Gruppen sagen jetzt, wofür sie da sind: mehrere Personen, die du unter „Heute für“ mit einem Tipp wählst. <!-- spot:/profile people-list -->
- Bei Histamin bekommen Salsa und Salsa-Dip jetzt die Bewertung, die die Liste Tomaten gibt. Rezepte mit Salsa zeigen sie unter „Warum diese Bewertung?“ nicht mehr bei „Nicht in unseren Listen“. Salsa verde und Fruchtsalsas bleiben aussen vor. <!-- spot:/recipe/* recipe-why -->
- Unter „Weitere Personen“ in den Einstellungen kommt mit „Person hinzufügen“ jemand dazu, der ab und zu mitisst, außerhalb des Haushalts. <!-- spot:/profile people-list -->
- Die Einstellungen sind aufgeräumter: Haushalt, Personen, Gruppen und weitere Haushalte stehen jetzt in einem Abschnitt unter dem Namen eures Haushalts. Gruppen und weitere Haushalte sind je eine Zeile mit ihrem Stand und öffnen eine eigene Seite. <!-- spot:/profile people-list -->
- Rezepte, die importiert wurden, bevor die Kategorien der Rezeptseite gespeichert wurden, bekommen diese jetzt nach und nach im Hintergrund. Ihr einfaches „Brustfilet“ oder „Hackfleisch“ zählt dann als das Fleisch, unter dem die Seite das Rezept führt, ohne erneuten Import. <!-- spot:/recipe/* recipe-why -->
- Eine Prise oder Messerspitze Zuckeralkohol oder Mehl zählt jetzt mit einem Gewicht: Wer bei Sorbit oder Fruktanen „kleine Mengen gehen“ eingestellt hat, sieht so eine Prise als kleine Menge, wenn sie sich auf genug Portionen verteilt. Das Gewicht ist eine Obergrenze, eine Prise zählt also nie kleiner, als sie sein kann. <!-- spot:/recipe/* recipe-why -->
- Nuss-Ersatz hilft jetzt auch bei Histamin: geröstete oder gemahlene Kürbiskerne und Kürbiskernmus ersetzen Haselnüsse, Baumnüsse, Cashews, Mandeln und Erdnüsse bei Histaminintoleranz, Macadamianüsse werden für Baumnüsse, Haselnüsse und Cashews vorgeschlagen, wenn Nüsse sonst vertragen werden, und Haselnussmus und Nussmus bekommen Kernmus als Ersatz. <!-- spot:/recipe/* recipe-why -->
- **Instagram-Rezepte aus Screenshots**: Instagram gibt die Beschreibung eines Posts nicht heraus. Bei einem Instagram-Link sagt der Import das jetzt sofort und bittet unter „Foto oder PDF“ um Screenshots der Beschreibung; der Link bleibt als Quelle des Rezepts. <!-- spot:/import import-photo -->
- Bei Histamin gibt es für Spinat jetzt Pak Choi als Ersatz in gekochten Gerichten und Feldsalat für rohe Blätter im Salat, beide laut Histaminliste gut verträglich. Wo der Spinat das Gericht trägt, etwa in Spinatsuppe, gibt es weiterhin keinen Ersatz. <!-- spot:/recipe/* recipe-why -->
- Unter „Angepasst“ sagen jetzt auch die Schritte, wenn eine Zutat wegfällt: „Knoblauch fein hacken“ bekommt ein kleines „→ weglassen“, auf der Rezeptseite und im Kochmodus, so wie Ersatz-Zutaten ihr Zeichen haben. <!-- spot:/recipe/* recipe-cook -->
- **„Wie war’s?“ in einer Liste**: Jeder Ersatz, mit dem du gekocht hast, ist jetzt eine Zeile direkt unter den Personen in „Wie war’s?“, mit der Frage „Hat der Ersatz geklappt?“ unter dem Namen, statt eines eigenen Blocks. <!-- spot:/recipe/* recipe-stars -->
- Bei Histamin gibt es für Erdbeeren, Banane, Ananas, Kiwi und Orange als Topping, im Müsli oder im Gebäck jetzt Ersatz, den die Histaminliste als gut verträglich führt: Heidelbeeren oder Brombeeren statt Erdbeeren, Heidelbeeren oder geriebener Apfel statt Banane, rote Johannisbeeren oder Heidelbeeren statt Kiwi und Apfel statt Ananas und Orange. Wo die Frucht das Gericht trägt, etwa bei Erdbeerkuchen oder Bananenbrot, gibt es weiterhin keinen Ersatz. <!-- spot:/recipe/* recipe-why -->
- Die Einstellungen sehen jetzt aus wie die deines Handys: Jede Zeile hat ein kleines Symbol und zeigt, was eingestellt ist, und Sprache, Darstellung und „So bewerten wir“ öffnen sich als Blatt direkt auf der Seite. Nach einer Wahl bleibt das Blatt offen, du siehst die Änderung sofort; × schliesst es. <!-- spot:/profile text-size -->
- Bei Histamin gibt es für Wein-, Sherry-, Apfel- und Balsamessig in Dressings und Marinaden jetzt Branntweinessig als Ersatz, den Essig, den die Histaminliste am besten bewertet. Wo der Essig das Gericht trägt, gibt es weiterhin keinen Ersatz. „Balsamico di Modena“ wird jetzt auch als Balsamessig erkannt. <!-- spot:/recipe/* recipe-why -->
- Was das angepasste Rezept ändert, steht jetzt an einem Ort: Tippe auf die Zeile unter dem Umschalter („1 Zutat ersetzt, 2 Zutaten weggelassen“), dann siehst du, welche Zutaten ersetzt oder weggelassen sind und welche Schritte sich ändern. Die weggelassenen Zutaten stehen nicht mehr immer unter der Liste. <!-- spot:/recipe/* recipe-adapt -->
- **Vertragen direkt unter „Warum?“**: Steht ein Rezept auf „Ungeprüft“, weil wir zu einer Zutat keine Daten haben, tippst du sie unter „Warum?“ an, wenn die Person sie schon vertragen hat. Sie kommt unter „Verträgt trotzdem“ und zählt für sie nicht mehr. <!-- spot:/recipe/* recipe-why -->
- **Einfache Sprache beim Ersatz**: Mit „Texte: Einfach“ sagen jetzt auch das Ersatz-Blatt und die kurzen Hinweise neben einer Zutat, auch im Kochmodus, in Alltagsworten, was zu tun ist, zum Beispiel „Lass es weg“ oder „nimm 1,5-mal so viel“. <!-- spot:/profile plain-language -->
- Glutenfreies Brot und glutenfreie Brötchen als Ersatz erinnern dich bei FODMAP-Diät jetzt daran, das Etikett zu prüfen: manche Sorten enthalten Inulin, Zichorienfaser oder Hülsenfruchtmehl. Der Ersatz bleibt trotzdem verfügbar, weil er oft der einzige für Brot ist. <!-- spot:/recipe/* recipe-why -->
- Nennt der Titel eines Rezepts kein Fleisch, die Rezeptseite ordnet es aber einem zu, etwa „Geflügel“, zählt ein einfaches „Brustfilet“ oder „Hackfleisch“ in den Zutaten bei neu importierten Rezepten jetzt als dieses Fleisch. Schweinefleisch, rotes Fleisch (Alpha-Gal) und Ernährungsformen müssen seltener raten. <!-- spot:/recipe/* recipe-why -->

### Behoben
- Roggenvollkornbrot und Mehle wie Roggen-, Gersten- oder Hafervollkornmehl zählen bei einer Weizenallergie nicht mehr als Weizen; bei Roggenbrot heisst es weiter „Etikett prüfen“, Mischbrot bleibt Weizen.
- Gemüsebouillon zeigt nicht mehr „kann Fleisch enthalten“, „1 Pack Blätterteig“ wird als Packung Blätterteig gelesen, und Noriblätter werden in jeder Schreibweise erkannt („Nori-Blätter“, „Nori Blätter“), damit ihre Histamin-Bewertung und ihr Ersatz greifen.
- Zutaten, die die Listen nicht kennen, behalten die Gross- und Kleinschreibung aus dem Rezept: „Gerösteter Sesam“ statt „Gerösteter sesam“.
- Rezepte mit wenigen Schritten beurteilen ihre Zutaten fairer: Nach dem letzten Schritt wurde ein leerer Schritt mitgezählt, sodass eine Zutat, die in jedem von drei Schritten vorkommt, weniger wichtig wirkte, als sie ist. Im Pfannkuchenteig zählt die Milch jetzt zum Beispiel als Teil des Gerichts.
- Gescanntes Apfelmus, Kompott, Passata, Tomatenmark und Dosentomaten zählen jetzt als gekocht, so gilt „Gekocht geht“ bei einer Pollenallergie auch in der Antwort zum Scan. Schon gescannte Produkte behalten ihre Antwort, bis sie neu nachgeschlagen werden.
- Rinds-, Lamm- und Geflügelwürste zeigen jetzt „Etikett prüfen“ für Schwein, weil Darm und Fett oft vom Schwein stammen; auch Wienerli, Kalbswienerli und Brät werden erkannt.
- **Teilen über den iPhone-Kurzbefehl**: Kam beim Teilen kein Link an, öffnete sich die Import-Seite leer. Jetzt findet sie den Link auch, wenn der Kurzbefehl ihn zerteilt, und sagt sonst, dass nichts angekommen ist und was du tun kannst.
- Vorschläge für Gäste, die Abstimmung, „Überrasch mich“ und die Nährstoff-Tipps im Tagebuch bringen ein Gericht mit bekanntem Ersatz jetzt vor einem mit ungeprüfter Zutat und zeigen bei den Tipps „Ungeprüft“ an.
- Lebkuchen, Pfeffernüsse, Printen, Magenbrot und Spekulatius zeigen jetzt, dass sie je nach Produkt Salicylate aus den Gewürzen enthalten, und Ingwerkekse zählen als salicylatreich. Pfeffernüsse gelten nicht mehr als Nüsse, und Honigkuchen wird als Gebäck mit Mehl erkannt.
- Kalbsbratwürste gelten nicht mehr als schweinefrei: Eine Kalbsbratwurst enthält meist auch Schweinespeck und Milch, darum heisst es „Etikett prüfen“, und eine St. Galler Bratwurst enthält immer Schweinefleisch und Milch.
- Ein Rezept-Link endet beim Importieren nicht mehr mit „Hat nicht geklappt, prüfe die Verbindung“, obwohl der Import lief: Die App zeigt jetzt wie gedacht den Fortschritt. Instagram-Links aus dem „Teilen“-Menü der App (`instagram.com/share/…`) finden jetzt auch ihren Beitrag, damit das Rezept aus der Beschreibung gelesen werden kann.
- Spiesschen, Zahnstocher, Küchengarn, Backpapier und Alufolie in den Zutaten machen ein Rezept nicht mehr „Ungeprüft“: Sie werden nicht gegessen.
- Schwarzer Pfeffer und Ingwer zählen jetzt als salicylatreich, wie in den klassischen Salicylat-Listen. Wo sie nur würzen, schlägt „Warum?“ vor, sie wegzulassen; rosa Pfeffer und Szechuanpfeffer sind andere Pflanzen und bleiben unmarkiert.

## 2026.12.11

### Neu
- **Eure Fotos am Rezept**: Eure Fotos gehören jetzt zum Rezept: Eines davon wird auf Wunsch zum Rezeptbild, oben auf der Rezeptseite und in der Liste. Hat ein Rezept noch kein Bild, fragt der Kochmodus am Ende nach einem „Foto vom fertigen Gericht“. Eure Fotos stehen als Streifen unter dem Titel und öffnen sich im Vollbild zum Wischen. Unter „⋯“ → „Foto hinzufügen“ hängst du ein Foto auch an einen Schritt, das Kamera-Zeichen beim Schritt öffnet es. <!-- spot:/recipe/* recipe-more -->
- **Ein Topf, zwei Portionen**: Betrifft eine Zutat nur einige von euch und kommt sie erst spät dazu, bietet ihr „Warum?“ an, deren Portion vor diesem Schritt abzunehmen, mit einem Ersatz nur für sie oder ohne. Die anderen essen das Original; bei Allergien nie. <!-- spot:/recipe/* recipe-why -->
- **Die Liste lernt euren Weg durch den Laden**: Aus der Reihenfolge, in der ihr abhakt, lernt die Einkaufsliste, wie jeder Laden aufgebaut ist, auch ohne Empfang. Beim nächsten Mal stehen die Produkte in genau dieser Reihenfolge, für alle im Haushalt. Im Blatt eines Artikels könnt ihr auch den Gang notieren, Produkte eines Gangs stehen dann beieinander. Ein neuer Laden beginnt mit Obst und Gemüse und endet mit Kühlregal und Tiefkühl. <!-- spot:/shopping shop-move -->
- **Eine Gruppe Tag für Tag testen**: In der Low-FODMAP-Testphase führt „Nächsten Test starten“ im Tagebuch durch drei Tage mit steigender Menge: die Menge von heute mit einem Tipp auf „Gegessen“, danach „Wie ging's nach dem Test?“ vor der nächsten Menge und am Ende drei Tage Pause. Mittlere oder starke Beschwerden beenden den Test. <!-- spot:/diary diary-phase -->
- **Appetit pro Person**: Auf der Person gibt es unter „Portion“ jetzt „Eher wenig · Normal · Eher viel“. Mengen im Rezept, im Wochenplan, auf der Einkaufsliste und bei den Kosten rechnen für sie etwa ein Viertel weniger oder mehr. <!-- spot:/profile people-list -->
- **Spielte noch etwas mit?**: Im Tagebuch lässt sich jeder Tag mit Alkohol, Schmerzmitteln, Sport, Periode, Stress oder Krank markieren, auch beim Eintragen von Beschwerden. Mahlzeiten eines markierten Tags zählen nicht für Hinweise und Vorschläge, und der Bericht zeigt die Markierungen. <!-- spot:/diary diary-day-marks -->
- **Buchweizen**: Eine Person kann jetzt Buchweizen für sich meiden, unter „Alle“ in der Gruppe „Sonstiges“. Buchweizen ist glutenfrei und kein EU-Allergen, darum deckt „Gluten“ ihn nicht ab. Mehl, Grütze, Soba und Pizzoccheri zählen, Galettes und Blinis gelten als „Etikett prüfen“, und Hirse, Reismehl und Reisnudeln werden als Ersatz vorgeschlagen. <!-- spot:/profile -->
- **Weizenallergie**: Eine Person kann jetzt Weizen für sich meiden, unter „Alle“ in der Gruppe „Sonstiges“. Anders als bei Gluten bleiben Roggen, Gerste und Hafer erlaubt, Dinkel und andere Weizenarten und auch glutenfreie Weizenstärke werden markiert; Roggenbrot gilt als „Etikett prüfen“, und die glutenfreien Ersatzvorschläge passen auch hier. <!-- spot:/profile -->

### Verbessert
- „Original“ und „Angepasst“ wechseln sofort, direkt auf dem Handy und auch offline: Die Seite bleibt, wo sie ist. Rezepte, die nur passen, wenn du etwas weglässt, haben den Umschalter jetzt auch, die weggelassenen Zutaten stehen unter der Liste. <!-- spot:/recipe/* recipe-adapt -->
- Abgehakte Zutaten auf der Rezeptseite bekommen jetzt ein Häkchen statt durchgestrichen zu werden, und über der Liste steht, wie viele bereit sind („2 von 5 bereit“), daneben „Alle Häkchen weg“. <!-- spot:/recipe/* ingredients -->
- Die Rezeptseite ist ruhiger: Die Bewertung zeigt nur das Ergebnis, bis du sie antippst, „Wie war’s?“ klappt ebenfalls erst auf Tipp auf (und bleibt beim Antworten offen), und unter „Angepasst“ stehen Zutaten, die du einfach weglässt, nicht mehr in der Liste, sondern einmal darunter („Weggelassen: Knoblauch“). <!-- spot:/recipe/* recipe-why -->
- „Schritte und Zeiten anpassen lassen“ fällt weg: Beim ersten Öffnen von „Angepasst“ werden Schritte und Zeiten von selbst für den Ersatz umgeschrieben und gelten sofort, jede Änderung mit ihrem Grund markiert. Nicht mehr verwenden kannst du die Fassung weiterhin. <!-- spot:/recipe/* ingredients -->
- Die Zutaten zeigen nicht mehr „Rezept: 4 Portionen“: Die Mengen rechnen sich von selbst um. Gibt ein Rezept die Portionen falsch an, korrigierst du sie unter „⋯“ → „Portionen korrigieren“. <!-- spot:/recipe/* recipe-more -->
- Auf der Rezeptseite steht die Auswahl, wer mitisst, jetzt über der Bewertung, weil es auch die Mengen bestimmt. Die Bewertung zeigt das Ergebnis in einem Satz; eigene Erfahrung, kleine Mengen und Hintergründe klappen unter „Details“ auf. Die Zeile pro Person nennt nur noch, wer mitisst, nicht mehr jeden gespeicherten Gast. <!-- spot:/recipe/* recipe-why -->
- Mandel- und Cashewmus haben bei Nussallergie jetzt einen Ersatz: Sonnenblumenkernmus oder als zweite Wahl Kürbiskernmus. Was du unter „Verträgt nicht“ einträgst, gilt jetzt auch für Mus oder Butter daraus: „Sonnenblumenkerne“ zählt auch für Sonnenblumenkernmus, „Mandeln“ für Mandelbutter, und das Rezept schlägt dann Kürbiskernmus vor. <!-- spot:/recipe/* recipe-why -->
- Bei Histamin bekommt Reismehl jetzt die Bewertung, die die Liste Reis gibt. Rezepte, die damit backen, zeigen es unter „Warum diese Bewertung?“ nicht mehr bei „Nicht in unseren Listen“. <!-- spot:/recipe/* recipe-why -->
- Ruhigere Listen: Eine Rezeptkarte zeigt nur Foto, Titel, Ampel und Zeit; Gründe, Geschmack und „Vertragen?“ stehen auf der Rezeptseite. Auf der Einkaufsliste wiederholt eine Zeile den Markt nicht mehr, der schon darüber steht. In der Woche gibt es pro Tag ein „+“ für Rezept, Anlass und Gäste, im Tagebuch liegen Bericht und Monatsrückblick hinter „⋯“, und die Sprache der Allergiekarte ist eine Auswahl. In den Einstellungen liegen Akzentfarbe, Textgrösse und Texte hinter einer Zeile, und Anleitungs-Hinweise wie „Tippe Zutaten an, um sie abzuhaken“ erscheinen nur einmal. <!-- spot:/week plan-add -->
- **Beschwerden an markierten Tagen**: Kamen an Tagen mit einer Markierung, etwa Stress, deutlich öfter Beschwerden als sonst, sagen es jetzt die Hinweise im Tagebuch („Stress: an 4 von 5 Tagen“), und der Monatsrückblick zählt die markierten Tage. <!-- spot:/diary diary-hints -->
- Zuckeralkohole (Isomalt, Maltit, Xylit, Lactit, Sorbit) werden jetzt pro Portion gewogen: Wer bei Sorbit „kleine Mengen gehen“ eingestellt hat, sieht ein paar Gramm auf viele Portionen verteilt als kleine Menge, und eine eigene Grenze in Gramm gilt auch für sie. <!-- spot:/recipe/* recipe-why -->
- Die Rezeptseite beginnt jetzt mit dem Foto bis ganz oben, auch auf Tablet und Computer. Zurück, Merken und „⋯“ schweben als runde Knöpfe auf dem Foto, die App-Leiste bleibt dort weg. <!-- spot:/recipe/* recipe-more -->
- **Kürzere Rezeptseite**: Die Ampel sagt es in einem Satz; tippe auf den Namen einer Zutat oder auf das „i“ in ihrer Zeile, dann siehst du Grund und Ersatz. „Original · Angepasst“ steht jetzt über den Zutaten, Zeit und Kategorien teilen sich eine Zeile, „Auf die Liste“ und „Einplanen“ stehen nebeneinander. <!-- spot:/recipe/* recipe-why -->
- Für die Zuckeralkohole Isomalt, Maltit, Xylit und Lactit wird jetzt Zucker vorgeschlagen, in der Menge passend zu ihrer Süsse (für Isomalt die Hälfte), und für geschwefeltes Trockenobst die ungeschwefelte Variante. <!-- spot:/recipe/* recipe-why -->
- **Allergiekarte zuerst für dich**: Die Allergiekarte zeigt jetzt zuerst deine Angaben. Über „Für“ nimmst du andere dazu; jede Person bekommt einen eigenen Abschnitt, „Heute für“ bleibt wie es ist. <!-- spot:/eating-out kitchen-card-for -->

### Behoben
- **Keine Sonne im Kochmodus**: Die Sonne oben ist weg. Sie zeigte nur, dass der Bildschirm anbleibt, was der Kochmodus einfach tut, und sah wie ein Hell/Dunkel-Schalter aus.
- Seitenwechsel wirken ruhiger: Auf grossen Bildschirmen gleitet die vorherige Seite jetzt ganz bis zum Fensterrand, statt vorher zu verschwinden, und auf dem Handy wechseln sich die Menüleiste und die Leiste der Rezeptseite ab, statt sich kurz zu überlappen.
- Rezept aus der Liste öffnen und zurück läuft jetzt ruhiger: Das Foto erscheint beim Grösserwerden nicht mehr doppelt, bleibt beim Zurückgehen sichtbar, die Seite rutscht nicht mehr schräg, und die Liste steht wieder dort, wo du warst.
- Auf breiten Bildschirmen scrollt das Filterblatt jetzt, wenn es höher als das Fenster ist, damit „Rezepte anzeigen“ erreichbar bleibt.
- Ein Ersatz in einer gebackenen oder gekochten Zeile zählt jetzt auch als gekocht, so gilt „Gekocht geht“ bei einer Pollenallergie auch für ihn: Apfelmus statt Ei im Kuchen zählt nicht mehr als roher Apfel.

## 2026.12.10

### Neu
- **Wähle, was du nutzt**: Unter Einstellungen → Bereiche schaltest du Woche, Einkauf, Kosten, Auswärts, Tagebuch oder Nährwerte aus. Was du nicht nutzt, verschwindet aus den Tabs, der Rezeptseite und den Neuigkeiten; deine Einträge bleiben. Bewertung und Ersatz sind immer an. Neue Haushalte fragt die App beim ersten Start. <!-- spot:/profile/areas areas -->
- **Fotoregale**: Oben in der Rezeptliste stehen jetzt große Fotokarten in ein paar Reihen zum Wischen (Passt heute, Schnell gemacht, Jetzt Saison, Zuletzt gekocht), mit Zeit und Ampel auf dem Foto, dazu die Kategorien als Fotokacheln; der Pfeil öffnet die ganze Liste mit diesem Filter. <!-- spot:/recipes shelves -->
- **Gute Tage zählen auch**: Im Tagebuch trägt „Ohne Beschwerden“ unter einem Tag ihn als guten Tag ein. Ohne Beschwerden zählen Mahlzeiten jetzt nur an solchen Tagen oder an Tagen mit eingetragenen Beschwerden; Tage ohne beides gelten nicht mehr als gut, und die Hinweise sagen, wie viele Mahlzeiten deshalb nicht mitzählen. <!-- spot:/diary diary-hints -->
- **Gekocht geht bei Pollen**: Bei einer Pollenallergie kannst du bei der Person unter den Allergien jetzt „Gekocht geht“ einschalten. Dann passt Apfelkuchen, ein Apfel im Müesli weiterhin nicht; gekocht ist eine Zutat nur, wenn jeder Schritt sie erhitzt. Sellerie, Karotte, Soja, Nüsse und Gewürze bleiben immer markiert, und „Warum?“ nennt die gekochten Zutaten. <!-- spot:/profile -->

### Verbessert
- Bei Histamin gibt es für Garam Masala jetzt eine selbst gemischte Würze aus Koriander, Kardamom, Zimt und Nelken als Ersatz, und für Noriblätter Gurkenstreifen zum Einrollen: Die Histaminliste führt alle diese Zutaten als gut verträglich, anders als Pfeffer, Kreuzkümmel und Nori. <!-- spot:/recipe/* recipe-why -->
- **Ruhigere erste Bildschirme**: „Heute für“ ist jetzt eine Pille neben „Passende · Alle“ und in der Ampel eines Rezepts; ein Tipp öffnet alle Möglichkeiten, Gäste inklusive. Die Karte „Gut zu wissen“ steht nicht mehr über Liste und Rezept; „Kein medizinisches Versprechen“ bleibt unter „So bewerten wir“. <!-- tour:heute-fuer -->
- Bei Histamin gibt es für Zitronen- und Limettensaft in Dressings und Marinaden jetzt Branntweinessig als Ersatz statt nur „Weglassen“: Er säuert ohne die Zitrusfrucht, die auf der Histaminliste als Liberator steht. <!-- spot:/recipe/* recipe-why -->
- **Filter, die zeigen, was sie finden**: Im Filterblatt zeigt jede Wahl, wie viele Rezepte übrig bleiben, und der Knopf sagt „12 Rezepte anzeigen“; Reihenfolge und aktive Filter stehen direkt über der Liste, und die Suchzeile weicht beim Runterscrollen aus. <!-- spot:/recipes filter-sheet -->
- Im Kochmodus klappt das seitliche Wischen zum nächsten oder vorherigen Schritt jetzt zuverlässig auf dem iPhone, überall auf dem Bildschirm, und auf dem Laptop mit zwei Fingern auf dem Trackpad. <!-- spot:/recipe/* recipe-cook -->
- Ohne Milch gibt es jetzt auch für Schmand und Crème fraîche in Saucen und im Gratin einen pflanzlichen Ersatz: Hafer- oder Soja-Kochcreme, wie schon beim Sauerrahm. <!-- spot:/recipe/* recipe-adapt -->
- **Vertragen? am nächsten Morgen**: Am Morgen nach dem Auswärtsessen fragt die Heute-Karte nach jedem Gericht aus dem Restaurant, das noch keine Antwort hat. Ein Tipp beantwortet es, die Antwort steht dann auch beim Restaurant. <!-- spot:/ today-card -->
- **Ruhigeres Laden**: Fotos blenden einmal ein und sind beim Zurückkommen einfach da, ein geänderter Filter lässt die bisherigen Rezepte stehen, bis die neuen da sind, und während ein Rezept importiert oder ein Foto gelesen wird, siehst du schon seine Umrisse statt eines laufenden Balkens. Eine Meldung mit „Rückgängig“ wartet, solange dein Finger darauf liegt. <!-- spot:/recipes filter-sheet -->
- **Ruhigere Rezeptseite**: Teilen, deine Notiz, „Wie war’s?“, Drucken, das Original, Bearbeiten und Löschen findest du jetzt hinter „⋯“ oben rechts; auf der Seite bleiben Einkaufen, Planen und Kochen. <!-- spot:/recipe/* recipe-more -->
- **Timer am Ring stellen**: Im Kochmodus öffnet eine Zeit im Schritt jetzt den großen Timer schon eingestellt: am Ring ziehen ändert sie, er zeigt, wann er endet („endet um 12:28“), dann starten. Die Uhr oben stellt einen Timer, den der Schritt nicht nennt. <!-- spot:/recipe/* recipe-cook -->
- **Sprungleiste auf der Rezeptseite**: Auf dem Handy macht die Tab-Leiste bei einem Rezept Platz für eine schwebende Leiste mit Bewertung, Zutaten, Schritten und Kochen. Ein Tipp bringt dich direkt hin, und die Leiste zeigt, wo du gerade bist. Zurück in der Rezeptliste ist die Tab-Leiste wieder da. <!-- spot:/recipe/* recipe-dock -->
- **Foto zuerst**: Auf der Rezeptseite füllt das Foto jetzt den oberen Teil, reicht auf dem Handy bis unter die obere Leiste und läuft in die Seite aus, der Titel steht darauf. Bis das Foto da ist, zeigt sein Platz schon die Farbe des Gerichts; ein Rezept ohne Foto bekommt eine ruhige Zeichnung. <!-- spot:/recipe/* -->
- **Weichere Formen**: Knöpfe, Suche und Chips sind ganz rund, Karten und Sheets haben grössere, aufeinander abgestimmte Ecken, und Zusammengehöriges wie die Zutaten liegt auf einer weichen Karte. <!-- spot:/recipe/* -->
- Für Kekse, Guetzli, Butterkekse, Löffelbiskuits und Zwieback gibt es jetzt einen glutenfreien Ersatz: Ein Käsekuchenboden oder ein Tiramisu zeigt ohne Gluten „Mit Anpassung“. Was das glutenfreie Produkt noch enthält (Butter, Ei), bleibt markiert. <!-- spot:/recipe/* recipe-adapt -->
- Sulfite und Zuckeralkohole werden beim Namen erkannt: „Natriummetabisulfit“, „enthält Sulfite“, geschwefeltes Trockenobst und E 220 bis E 228 zählen als Sulfite, ungeschwefeltes Trockenobst nicht mehr, und Isomalt, Maltit, Xylit (Birkenzucker) und Lactit zählen bei der Sorbit-Einstellung. <!-- spot:/recipe/* recipe-why -->
- **Gekocht statt roh**: Geht bei deiner Pollenallergie Gekochtes, schlägt ein Rezept mit rohem Apfel, Birne, Kirschen oder Steinobst jetzt als Ersatz vor, sie kurz zu dünsten. <!-- spot:/recipe/* recipe-why -->
- Weniger Zeilen „nicht in unseren Listen“: Salsiz, geräuchertes Rippli, Miso, Paneer, Weichkäse, Kumquats, Orangeat und Zitronat, Nori, Wasabi, Garam Masala, Kresse, Koriander- und Fenchelsamen, Kardamomkapseln, Nelken sowie Birnen- und Rüeblisaft übernehmen die Einstufung des passenden Eintrags der Histaminliste, Fleur de Sel gilt als geprüft, Zitronengras, Safran, Kapern und Passionsfrucht als auf Allergene geprüft. Salsiz, Rippli, Miso, Nori und Garam Masala sind deshalb jetzt bei Histamin markiert. <!-- spot:/recipe/* recipe-why -->
- **Als unsere Fassung behalten**: Mit Ersatz gekocht? Auf dem letzten Schritt im Kochmodus öffnet „Mit Ersatz als unsere Fassung behalten“ die Bearbeitung, der Ersatz von heute steht schon drin. <!-- spot:/recipe/* recipe-cook -->
- **Seiten, die mitgehen**: Ein Rezept gleitet beim Öffnen von rechts herein und beim Zurückgehen wieder hinaus, der Kochmodus steigt von unten auf. Blätter und den Kochmodus schliesst du, indem du sie nach unten ziehst. Mit „Bewegung reduzieren“ auf dem Handy wechseln die Seiten wie bisher sofort. <!-- spot:/recipes verdict -->
- Unter „Warum?“ zeigen jetzt auch Fischsauce, Sauerkraut, Kimchi, Harzer und anderer Sauermilchkäse, Joghurt, Sekt und Portwein oder Sherry gemessene Histaminwerte, aus den europäischen Daten der EFSA. Die Ampel richtet sich weiterhin nach der SIGHI-Liste. <!-- spot:/recipe/* recipe-why -->
- **Glas-Leisten**: Die obere Leiste und die Tab-Leiste sind jetzt durchscheinend, die Seite läuft sichtbar darunter weiter; der aktive Tab liegt auf einer weichen Pille. Zurück geht es auf jeder Detailseite mit einem runden Knopf oben links. <!-- spot:/recipe/* -->
- **Mengen in einer Spalte**: Auf der Rezeptseite und im Kochmodus stehen die Mengen jetzt rechtsbündig in einer eigenen Spalte, so beginnen die Zutaten an einer Kante und lassen sich schnell überfliegen. <!-- spot:/recipe/* ingredients -->
- **Scharf in der Liste**: Isst bei „Heute für“ jemand mit, der es mild mag, steht bei Rezepten mit einer scharfen Zutat schon in der Rezeptliste „Scharf für …“, nicht erst auf der Rezeptseite. Die Ampel bleibt gleich. <!-- spot:/recipes verdict -->
- Unter „Warum?“ zeigen Käse, Salami, Rohschinken, Fisch, Wein, Bier, Spinat, Auberginen und Tomaten jetzt, was Studien gemessen haben: typischen und höchsten Histamingehalt pro Portion. Die Ampel richtet sich weiterhin nach der SIGHI-Liste; die Zahlen erklären sie nur. <!-- spot:/recipe/* recipe-why -->
- Milchersatz und FODMAP: Sojadrink und Sojajoghurt gelten jetzt wie Sojamilch als möglicherweise reich an GOS, und für Joghurt gibt es zusätzlich Kokosjoghurt (natur), so bekommt ein Low-FODMAP- oder sojafreies Profil einen passenden Ersatz. <!-- spot:/recipe/* recipe-why -->

### Behoben
- Zeilen mit einer Wahl per Schrägstrich oder „bzw.“ wie „Rahm/Milch“ oder „Rahm (bzw. Milch)“ werden jetzt wie „Rahm oder Milch“ mit beiden Varianten bewertet. „Salz/Pfeffer“ zählt wie bisher als beides.
- Schweizer Backwaren werden jetzt erkannt: Brötli, Parisette, Weggli, Weggen, Gipfeli, Croissants, Zopf, Cantuccini, Sablés und Zimtsterne. Jede trägt ihr Gluten, Milch, Ei oder Nüsse nur dort, wo jedes übliche Rezept sie enthält; sonst bittet die Zutat, das Etikett zu prüfen. Bisher galten die meisten, als enthielten sie nichts.
- Importierte Rezepte lesen „1 Schälchen Himbeeren“ oder „1 Schale Erdbeeren“ als Menge: Die Beeren werden bewertet und stehen ohne das Wort auf der Einkaufsliste. „Schale“ vor einer Zitrusfrucht bleibt die Schale der Frucht.
- Importierte Rezepte mit einer Marke vor der Zutat („Betty Bossi Pesto alla Genovese“, „Coop Naturaplan Milch“) bewerten jetzt das Lebensmittel selbst: Pesto zählt auf der Histaminliste als Pesto.
- Auf dem Handy sitzt der runde Zurück-Knopf jetzt in der oberen Leiste an der Stelle des Logos statt in einer eigenen Zeile, und sein Pfeil ist mittig. Runde Knöpfe sind durchscheinender, und im Kochmodus scrollt der Schritt jetzt sichtbar unter der oberen Leiste und unter „Zurück“ und „Weiter“ durch.
- Importierte Rezepte lesen „1 Kistchen Erdbeeren“ als Menge: Die Erdbeeren werden bewertet und stehen ohne „Kistchen“ auf der Einkaufsliste.
- Im Kochmodus zeigt eine Zutat, die das Rezept zweimal nennt (Zucker für Teig und Füllung), bei jedem Schritt nur noch ihre eigene Menge statt beider.
- Im Kochmodus bleiben „Zurück“ und „Weiter“ unten, während der nächste Schritt hereingleitet, statt kurz nach oben zu springen und die letzten Zutaten zu verdecken.
- Rezepte halten eine kleine Zutat nicht mehr für den Kern des Gerichts, nur weil ihr Name in anderen Wörtern steckt: Ein Ei gilt nicht mehr als tragend, bloss weil in den Schritten „beiseite“ oder „zwei“ steht. Eier, die in der Sauce garen wie bei Shakshuka, bleiben Teil des Gerichts.
- Zeilen mit einer Wahl in Klammern wie „Rahm (oder Milch)“ werden jetzt wie „Rahm oder Milch“ mit beiden Varianten bewertet. So rutscht die Variante in der Klammer nicht mehr an der Bewertung vorbei.
- Harissa, Sambal und Gochujang tragen jetzt das Histamin ihres Chilis, Tzatziki und Raita das des Joghurts, Guacamole das der Avocado und Baba Ganoush das der Aubergine. Vorher standen sie „nicht auf der Histaminliste“. Gochujang zeigt jetzt auch Soja und möglichen Gluten, Guacamole Sorbit und Baba Ganoush Aubergine und Sesam. Ein Gericht mit Guacamole, Baba Ganoush oder Harissa auf der Speisekarte fragt jetzt auch nach den passenden Zutaten.
- Apfelmus, Kompott, Passata, Tomatenmark und Dosentomaten zählen jetzt als gekocht, so gilt „Gekocht geht“ bei einer Pollenallergie für sie in jedem Rezept.
- Welche Zutaten ein Gericht tragen, beurteilen wir jetzt nach echten Mengen: „7 dl Bouillon“ wiegt mehr als „300 g Reis“, also gelten Bouillon, Rahm oder Wein in einer Sauce nicht mehr als Garnitur, und die Eier im Omelett oder die Kichererbsen im Hummus zählen als das, woraus das Gericht besteht, statt als etwas zum Weglassen.
- Rezepte erkennen ihre Hauptzutaten besser: Nennen Titel oder Schritte eine Zutat beim kurzen Namen („die Bouillon“ für Gemüsebouillon, „Crevettensuppe“ für Riesencrevetten, „Lachsbrötchen“ für Räucherlachs), gilt sie nicht mehr als Garnitur, die man einfach weglassen kann.
- Weniger falsche Warnungen: Eierschwämme zählen nicht mehr als Ei, Muschelnudeln nicht mehr als Weichtiere und Lebkuchengewürz nicht mehr als Gluten. Guetzli zählen jetzt als Gluten.
- Einkaufsliste: Zeilen mit Schweizer Einheiten wie „3 Tranchen Speck“ oder „1 Päckli Hefe“ heissen jetzt „Speck“ und „Hefe“, ohne die Einheit im Namen.
- Eine Zeile wie „Tomaten und Gurken“ wird jetzt nach beiden Zutaten bewertet, nicht nur nach der letzten.
- Pesto, Tapenade, Hummus und Chilisaucen tragen jetzt das Histamin der Zutat, die sie ausmacht: den gereiften Käse im Pesto, die Oliven in der Tapenade, die Kichererbsen im Hummus und den Chili in der Chilisauce. Vorher standen sie „nicht auf der Histaminliste“. Ein Gericht mit Tapenade oder Hummus auf der Speisekarte fragt jetzt auch nach Oliven, Sardellen oder Kichererbsen.
- Zeilen wie „Rahm oder Milch“ werden mit beiden Varianten bewertet: Die Zeile behält die strengere Einstufung, und die Variante, die passt, steht als Ersatz da. So versteckt die zweite Variante die erste nicht mehr.

## 2026.12.09

### Neu
- **Ein Weg durch deine Märkte**: Mit zwei oder mehr Märkten auf deiner Runde zeigt die Einkaufsliste, was jeder Markt und die ganze Runde nach euren bezahlten Preisen ungefähr kosten. „Nach Öffnungszeiten ordnen“ nimmt den Markt zuerst, der am frühesten schliesst, und „Weg über alle Märkte“ öffnet die Karten-App mit allen Stopps. <!-- spot:/shopping shop-markets -->
- **Erinnerungen**: Unter Einstellungen → App → Erinnerungen schaltest du eine Mitteilung am Tag zur gewählten Uhrzeit ein, mit den Zeilen der Karte „Heute“: den Fisch für morgen heute Abend im Kühlschrank auftauen, Fisch für einen späteren Tag erst an dem Tag frisch kaufen. Gibt es nichts zu tun, kommt nichts. Auf dem iPhone geht es aus der App auf dem Home-Bildschirm. <!-- spot:/profile reminders -->
- **Gekocht**: Auf der Heute-Karte über den Rezepten trägt „Gekocht“ neben dem Gericht von heute es ins Tagebuch aller ein, für die es geplant war. <!-- spot:/ today-card -->
- **Etikett fotografieren**: Findet „Produkt prüfen“ keine deutsche Zutatenliste, fotografierst du das Etikett; du prüfst den gelesenen Text, erst dann wird das Produkt für „Heute für“ bewertet. <!-- spot:/shopping shop-scan -->
- **Pollenallergie**: Wer Heuschnupfen hat, kann jetzt Lebensmittel meiden, die mit Birken-, Gräser- oder Beifusspollen kreuzreagieren, unter „Alle“ in der Gruppe „Sonstiges“, oder „Art unklar“ für alle drei wählen. Bei Birke zählen Apfel, Steinobst, Haselnuss, Karotte, Sellerie und Soja, bei Gräsern Tomate und Erdnuss, bei Beifuss Sellerie, Karotte, Mango und Doldenblütler- Gewürze. Gekochtes zählt vorerst mit. „Hintergründe“ in der Hilfe erklärt die Kreuzallergie. <!-- spot:/profile -->
- **Anderer Ersatz für dieses Rezept**: Tippe auf der Rezeptseite auf einen Ersatz und wähle unter „Andere Möglichkeiten“ bei einem, der für alle passt, „Für dieses Rezept nehmen“. Rezept, Einkaufsliste und Kochmodus nehmen ihn dann nur für dieses Rezept; „Wieder den Vorschlag nehmen“ macht es rückgängig, die Ampel bleibt gleich. <!-- spot:/recipe/* recipe-why -->
- **Auch Spuren meiden**: In den Einstellungen einer Person bietet jedes angekreuzte Allergen „auch Spuren meiden“. Ein gescanntes Produkt mit „Kann Spuren enthalten“ passt dann für diese Person nicht; Rezepte bleiben gleich. <!-- spot:/profile people-list -->
- **Was wo kaufen**: Mit zwei oder mehr Märkten auf deiner Runde schlägt die Einkaufsliste für Artikel ohne Markt einen vor: wo du euer Produkt dafür kaufst, wo du zuletzt weniger bezahlt hast, oder die Drogerie oder den Bioladen auf deiner Runde für laktose- oder glutenfreie Artikel. Der Grund steht dabei; „Übernehmen“ oder „Alle übernehmen“. <!-- spot:/shopping shop-markets -->
- **Allergie auf rotes Fleisch (Alpha-Gal)**: Eine Person kann jetzt Säugetierfleisch für sich meiden, unter „Alle“ in der Gruppe „Sonstiges“. Rind, Schwein, Lamm, Wild, Innereien und Gelatine zählen, Geflügel und Fisch passen, und bei Hackfleisch gibt es Geflügelhack als Ersatz. „Hintergründe“ in der Hilfe erklärt die Allergie. <!-- spot:/profile -->
- **Eigene Läden**: Einen Asia-Laden, Hofladen oder Bioladen, den die Marktsuche nicht findet, fügst du jetzt unter „Märkte“ mit Name, Adresse und Angebot hinzu, oder mit einem Tipp genau dort auf die Karte. Er gehört dann zu deinen Märkten, und Einkaufsrunden und Dinge auf der Liste können auch dorthin. <!-- spot:/shopping/markets market-own -->
- **Calcium während einer Diät**: Während einer Auslassdiät sagt die Phasenkarte im Tagebuch jetzt auch ruhig, wenn deine Mahlzeiten letzte Woche deutlich weniger Calcium hatten als vor dem Start, und nennt bis zu drei deiner Rezepte, die zu dir passen und mehr davon bringen. <!-- spot:/diary diary-phase -->
- **Gemeinsam in verschiedenen Märkten**: Hat deine Runde offene Sachen in mehreren Märkten, gibt „Gemeinsam einkaufen“ jeder Person eigene Märkte statt Abteilungen, und jeder Markt-Abschnitt der Liste sagt, wer dort hingeht; ein Tipp auf einen Markt gibt ihn der nächsten Person. <!-- spot:/shopping shop-together -->
- **Unsere Fassung eines Rezepts**: Bearbeite ein Rezept aus dem Netz oder einem Portal und speichere es als „Unsere Fassung“: Das Original bleibt einen Tipp entfernt („Original · Unsere“), und Kochmodus, Drucken, Teilen, Wochenplan und Einkaufsliste folgen eurer Fassung. „Unsere Fassung löschen“ ganz unten bringt das Original zurück. <!-- spot:/recipe/* recipe-more -->
- **Mehrere Märkte auf einer Runde**: Unter „Lieber woanders?“ auf der Einkaufsliste nimmt „Auch hier“ einen zweiten Markt auf deine Runde. Die Liste zeigt dann einen Abschnitt pro Markt in seinem eigenen Laufweg, und „Wo kaufen?“ im Blatt eines Artikels verschiebt ihn dorthin. <!-- spot:/shopping shop-markets -->
- **Restaurant-Gedächtnis**: Unter „Auswärts essen“ merkt sich „Restaurants“, wer wo was gegessen und ob es vertragen hat. So siehst du vor dem nächsten Besuch, was gut ging und was nicht. <!-- spot:/eating-out eat-restaurants -->
- **Euer Foto pro Schritt**: Im Kochmodus hält „Foto zu diesem Schritt“ euer eigenes Bild fest, wie ein Schritt aussehen soll. Beim nächsten Mal steht es anstelle des Bildes der Rezeptseite; das Kreuz entfernt es wieder. Auf der Rezeptseite markiert eine kleine Kamera diese Schritte. <!-- spot:/recipe/* recipe-cook -->
- **Einfache Sprache**: Unter Einstellungen → Darstellung erklärt „Texte: Einfach“ die Ampel, die Gründe pro Zutat und den Hinweis zur Bewertung in kurzen, alltäglichen Sätzen. Die Bewertung selbst bleibt gleich. <!-- spot:/profile plain-language -->

### Verbessert
- Viel mehr Zutaten haben jetzt eine Histamin-Einstufung: Pfeffer, Muskatnuss, Zimt, Kreuzkümmel, Ingwer, Vanille, Senf, Backpulver, Stärke, viele Fleischsorten, Früchte und Gemüse sowie die gängigen Zusatzstoffe. Die Einstufungen folgen der aktuellen SIGHI-Liste (2024), die einige Lebensmittel anders bewertet als bisher: Knoblauch gilt jetzt als unsicher, Pilze als zu meiden, Hefe als gut verträglich. Zutaten, die die Liste nicht einstuft, etwa rosa Pfeffer oder Zitronengras, zeigen weiterhin, dass keine Einstufung bekannt ist. <!-- spot:/recipe/* recipe-why -->
- Ein Rezept mit einer Zutat, zu der wir keine Daten haben, heißt nicht mehr „Passt“: Es steht gelb auf „Ungeprüft“ und nennt die Zutat, etwa „Pfeffer: keine Daten“. „Mit Anpassung“ bleibt für Rezepte, bei denen du wirklich etwas ersetzt oder weglässt. <!-- spot:/recipes verdict -->
- Nennt der Titel eines Rezepts das Fleisch, etwa „Hähnchen-Curry“ oder „Rindsgulasch“, zählt ein einfaches „Brustfilet“ oder „Hackfleisch“ in den Zutaten jetzt als dieses Fleisch. Schweinefleisch, rotes Fleisch (Alpha-Gal) und Ernährungsformen müssen dort nicht mehr raten. Gemischtes Hackfleisch zählt immer als rotes Fleisch. <!-- spot:/recipe/* recipe-why -->
- Bei Nickel oder Salicylaten gibt es jetzt für mehr Zutaten einen Ersatz: hell statt Vollkorn, weisse Schokolade, Reisdrink, Reisnudeln, Kokos-Aminos statt Sojasauce, geschälte Birne statt Beeren und Brühe statt Wein. Diese Listen sind unsicherer als die Histaminliste, und jeder Hinweis sagt das. <!-- spot:/recipe/* recipe-why -->
- Kerne statt Nüsse obendrauf: Werden gehackte Nüsse oder Erdnüsse über Salat, Bowl oder Dessert gestreut, schlägt das Rezept bei Nuss- oder Erdnussallergie jetzt geröstete Kürbiskerne vor. Kürbiskernmus kommt als zweiter Ersatz für Erdnussbutter und Tahin dazu; wer Sonnenblumenkernmus bei sich unter „Verträgt nicht“ einträgt, bekommt das Kürbiskernmus. Wo die Nuss das Gericht selbst ist, passt das Rezept weiterhin nicht. <!-- spot:/recipe/* recipe-why -->
- **Klarere Worte**: Merkst du dir, was jemand nicht verträgt, steht jetzt, dass es bei der Person unter „Verträgt nicht“ landet, mit Link zu ihren Einstellungen, statt im „Profil“. Anführungszeichen sind überall „so“. <!-- spot:/diary diary-hints -->
- Weniger Zeilen „nicht in unseren Listen“: Olivenöl, Zitrone und Limette, Zucchini, Pak Choi und die üblichen Küchenkräuter übernehmen die Einstufung ihrer Gruppe auf der Histaminliste, Stärke gilt als geprüft, Pfeffer, Ingwer und Puddingpulver als auf Allergene geprüft. Zitronensaft ist deshalb jetzt bei Histamin markiert, wie die anderen Zitrusfrüchte. <!-- spot:/recipe/* recipe-why -->
- „Produkt prüfen“ kennt häufige Zusatzstoffe jetzt auch an ihrer E-Nummer: „E 420“ zählt als Sorbit, „E 322“ als Lecithin, das aus Soja sein kann, und „E 300“ oder „E 1442“ machen die Antwort nicht mehr „Nicht sicher“. Milchsäure (E 270) zählt nicht mehr als Milch. <!-- spot:/shopping shop-scan -->
- Bei Histamin bekommen Alltagszutaten jetzt die Bewertung, die die Liste ihrer Gruppe gibt: Mehl und Nudeln als Getreideprodukte, normale Milch, frisches Fleisch wie Hähnchenbrust oder Rind, Hackfleisch, Knoblauchzehen sowie neutrale Öle und Fette. Unter „Warum diese Bewertung?“ stehen weniger Zeilen bei „Nicht in unseren Listen“. <!-- spot:/recipe/* recipe-why -->
- Baiser, Mousse und andere Rezepte mit Eischnee bekommen bei einer Eiallergie oder veganer Ernährung jetzt Aquafaba als Ersatz, 2 EL pro Eiweiss, und zeigen damit „Mit Anpassung“ statt „Passt nicht“. <!-- spot:/recipe/* recipe-why -->
- **Zu lange im Tiefkühler**: Unter „Zu Hause“ sagt ein eingefrorenes Gericht leise, wann es bald gegessen werden sollte und wann es länger eingefroren ist als die üblichen Monate; sein Blatt nennt den Richtwert und die Quelle. <!-- spot:/shopping/pantry pantry-items -->
- Die Karte „Heute“ nennt jetzt geöffnete Sachen zu Hause, die länger offen sind als üblich, mit einem Link zu „Zu Hause“. <!-- spot:/ today-card -->
- Ohne Milch gibt es jetzt auch für Toppings einen pflanzlichen Ersatz: Sojajoghurt für den Klecks Sauerrahm oder Schmand, pflanzlichen Frischkäse für Ricotta und Mascarpone und pflanzlichen Feta zum Darüberbröseln. <!-- spot:/recipe/* recipe-why -->
- **Hintergründe an mehr Stellen**: „Mehr dazu“ steht jetzt auch unter einer gesuchten Zutat, unter den Einstellungen einer Person und unter der Allergiekarte, mit den Artikeln zu dem, was sie meidet. <!-- spot:/eating-out kitchen-card-articles -->
- **Unsere Fassung, angepasst**: Braucht eure Fassung für jemanden noch Ersatz, passt die geschriebene Fassung jetzt euren Text an, nicht den des Originals. Eine Wiederherstellung aus dem Datenexport bringt eure Fassung ebenfalls zurück. <!-- spot:/recipe/* recipe-adapt -->
- Abwandlungen einer Zutat bekommen jetzt deren Ersatz: Magerquark und Speisequark laktosefreien Quark, Naturjoghurt und „Jogurt“ laktosefreien Joghurt, Huettenkaese ohne Umlaute die laktosefreie Variante, und Vollei oder Hühnerei den Ei-Ersatz zum Backen. <!-- spot:/recipe/* recipe-adapt -->
- Auberginengerichte bei Histaminintoleranz: Zucchini ersetzt jetzt auch das Histamin der Aubergine, solche Gerichte heissen dann „Mit Anpassung“ statt „Passt nicht“. <!-- spot:/recipe/* recipe-why -->
- **Im Kühlschrank auftauen**: Ist für morgen Fisch oder Fleisch aus deinem Tiefkühler oder ein Gericht aus dem Tiefkühler geplant, erinnert dich die Karte „Heute“ daran, es heute Abend im Kühlschrank aufzutauen, denn bei Zimmertemperatur bildet sich Histamin. <!-- spot:/ today-card -->
- Beim Etikettfoto wird jetzt auch die Portionsgrösse gelesen, und du prüfst sie zusammen mit der Zutatenliste. So wissen auch Produkte vom Foto, welche Zutaten nur in kleinen Mengen drin sind, wie Produkte von Open Food Facts. <!-- spot:/shopping shop-scan -->
- „Produkt prüfen“ kennt jetzt die einfachen Zeilen eines Etiketts: Glukosesirup, Traubenzucker, Maltodextrin, Stärke, Kohlensäure, Natron, Vitamin C (auch als „E 300“) und weitere Salze machen ein Produkt nicht mehr „Nicht sicher“. Zusatzstoffe mit ihrer Klasse davor („Säuerungsmittel: Citronensäure“) werden an ihrem eigenen Namen erkannt. <!-- spot:/shopping shop-scan -->
- Ersatz kann jetzt in seiner eigenen Einheit dastehen: statt 6 Blatt Gelatine zeigen das angepasste Rezept, die Einkaufsliste und das Ersatz-Blatt ¾ TL Agar-Agar, und beim Backen ohne Ei pro Ei 3 EL Aquafaba, 1 EL gemahlene Leinsamen oder 60 g Apfelmus. Die Schritte nennen die Änderung, etwa „(¾ TL statt 6 Blatt)“. <!-- spot:/recipe/* recipe-adapt -->
- **Nussöle erklärt**: Der Artikel zu Allergenen sagt jetzt, warum jedes Nussöl als die Nuss zählt: In raffiniertem Öl bleibt kaum Nusseiweiss, kaltgepresstes Walnuss- oder Haselnussöl kann genug enthalten, und auf der Flasche steht selten, welches es ist. <!-- spot:/recipe/* recipe-articles -->
- Mehr Ersatz bei Nuss-, Erdnuss-, Sesam- und Sojaallergie: gemahlene Sonnenblumenkerne für gemahlene Mandeln oder Haselnüsse beim Backen, Sonnenblumenkernmus für Erdnussbutter und Tahin und Kokos-Aminos für Sojasauce. Wo die Nuss das Gebäck trägt, etwa bei Makronen, passt das Rezept weiterhin nicht; Kokos-Aminos sind ebenfalls vergoren und helfen nicht bei Histamin. <!-- spot:/recipe/* recipe-why -->
- Bei Histamin gibt es für Parmesan, Greyerzer, Emmentaler, Sbrinz und andere gereifte Hartkäse zum Bestreuen und Überbacken jetzt jungen Gouda als Ersatz. Er schmeckt milder; wo der Käse das Gericht trägt, etwa beim Fondue, gibt es weiterhin keinen Ersatz. <!-- spot:/recipe/* recipe-why -->
- **Unsere Fassung überall**: Auch die Rezeptliste zeigt jetzt Titel und Ampel eurer Fassung, und der Datenexport enthält sie neben dem Original. Ändert sich das Original später, sagt es der Schalter auf der Rezeptseite. <!-- spot:/recipe/* recipe-more -->
- Kuchen, Muffins und Kekse mit Ei bekommen bei einer Eiallergie oder veganer Ernährung jetzt einen Ersatz: gemahlene Leinsamen mit Wasser, Aquafaba oder Apfelmus, mit der Menge pro Ei. Wo das Ei das Gericht trägt, etwa im Omelett oder in der Quiche, passt das Rezept weiterhin nicht. <!-- spot:/recipe/* recipe-why -->
- **Markt wechseln ohne Empfang**: „Wo kaufen?“ im Blatt eines Artikels geht jetzt auch ohne Empfang im Laden. Die Änderung wartet auf deinem Handy und wird mit deinen Häkchen abgeglichen, sobald du wieder online bist. <!-- spot:/shopping shop-markets -->
- Ohne Milch gibt es jetzt für Joghurt, Kefir, Quark, Frischkäse und Butter einen pflanzlichen Ersatz (Sojajoghurt, Quark-Alternative, pflanzlicher Frischkäse, Pflanzenbutter), und Käse auf dem Gratin wird zu pflanzlichem Reibkäse. <!-- spot:/recipe/* recipe-why -->
- **Low FODMAP beginnen**: In der Karenzphase von Low FODMAP erinnert die Phasenkarte im Tagebuch jetzt daran, auf Ballaststoffe und Calcium zu achten, weil Weizen, Roggen, Hülsenfrüchte und Milchprodukte mit Laktose wegfallen. <!-- spot:/diary diary-phase -->
- **Immer im Haus ohne Empfang**: Schalte es im Laden im Blatt eines Artikels auf der Einkaufsliste ein, es kommt beim Haushalt an, sobald das Handy wieder online ist. <!-- spot:/shopping shop-move -->
- „Warum?“ auf einer Rezeptseite nennt jetzt auch Zutaten, die auf keiner unserer Listen stehen, damit du sie selbst prüfen kannst; bei eingeschaltetem Histamin auch solche, die auf der Histaminliste fehlen. Die Ampel bleibt, wie sie war. <!-- spot:/recipe/* recipe-why -->
- Tomatensaucen bei Histaminintoleranz: Kürbis oder Rote Bete als Saucenbasis ersetzen jetzt auch das Histamin der Tomate, viele Tomatensaucen heissen dann „Mit Anpassung“ statt „Passt nicht“; der Ersatz ist als spürbar markiert. Wo die Tomatenbasis das Gericht selbst ist, etwa in Shakshuka mit darin gegarten Eiern, gibt es keinen Ersatz: sie bleibt „Passt nicht“, auch bei Nachtschattengewächsen. <!-- spot:/recipe/* recipe-why -->
- **Fruchthälften und Trockenaprikosen**: „Kleine Mengen sind ok“ bei Sorbit versteht jetzt auch „4 Aprikosenhälften“, „Pfirsichhälften“ auf der Wähe und gezählte Trockenaprikosen: ein paar davon im Gericht für mehrere zählen als wenig. <!-- spot:/profile people-list -->
- **Deine eigenen Mengen im Vorschlag**: Schlägt das Tagebuch vor, eine Zutat als okay zu zählen, stehen unter der Menge deine eingetragenen Mengen („Deine Mahlzeiten: 8 bis 30 g“), damit du nicht nur nach dem Mittelwert wählst. <!-- spot:/diary diary-hints -->
- Auf einem Rezept sagt „Warum?“ jetzt bei Fruktanen, GOS, Sorbit und Mannit, dass die veröffentlichten FODMAP-Werte abweichen und mit Sorte und Reife schwanken, wie schon bei Salicylaten. <!-- spot:/recipe/* recipe-why -->
- Speisekarten-Fotos kennen mehr Saucen: Bei einem Gericht mit Béarnaise, Tzatziki oder Remoulade fragt die App jetzt nach Ei, Butter, Joghurt, Knoblauch oder Senf, die darin meist stecken. Aioli in einem Rezept zählt jetzt den Knoblauch bei den Fruktanen mit, und bei Tzatziki steht, dass meist auch Knoblauch drin ist. <!-- spot:/eating-out/menu menu-dishes -->
- Nährwerte zählen jetzt auch Zeilen wie „1 Becher Sahne“, „1 Dose Tomaten“ oder „1 Würfel Butter“ mit dem üblichen Packungsgewicht, und „weiche Butter“ oder „rote Zwiebel“ wie Butter und Zwiebel. So bleiben weniger Zeilen „nicht gezählt“, und deine eigenen Mengengrenzen („bis 10 g“) greifen auch dort. <!-- spot:/recipe/* nutrition -->
- Im Kochmodus öffnet der Info-Knopf neben einem Ersatz dasselbe Blatt wie auf der Rezeptseite: Menge, wofür er taugt, Geschmack und die anderen Möglichkeiten. <!-- spot:/recipe/* recipe-cook -->
- Butter in Saucen, Teigen und aufs Brot bekommt jetzt laktosefreie Butter als Ersatz, Weißwein hellen Traubensaft wie schon der Rotwein. Diese Rezepte sagen also nicht mehr nur „weglassen“. <!-- spot:/recipe/* recipe-why -->
- „Kochen mit dem, was da ist“ zählt jetzt den Ersatz: Braucht ein Rezept für die Leute, für die du kochst, laktosefreie Sahne, deckt laktosefreie Sahne zu Hause diese Zeile, normale Sahne nicht mehr. Die Zeile unter dem Rezept nennt den Ersatz, der noch fehlt. <!-- spot:/shopping/pantry pantry-recipes -->
- **Basics nachkaufen**: „Immer im Haus“ gibt es jetzt auch im Blatt eines Artikels auf der Einkaufsliste. Ein Basic, das nicht da ist, steht blass mit „Nicht da“ unter „Zu Hause“, mit „Auf die Liste“, und nach dem Kochen sagt der Hinweis, welche Basics wieder auf der Liste stehen. <!-- spot:/shopping shop-move -->
- **Eine Karte „Wie war’s?“**: „Hat der Ersatz geklappt?“ steht jetzt in der Karte „Wie war’s?“, auf der Rezeptseite und auf dem letzten Schritt im Kochmodus. Nach dem Kochen antwortest du an einem Ort. <!-- spot:/recipe/* recipe-stars -->
- Unter „Warum diese Bewertung?“ steht bei jeder Zutat jetzt, wie viel davon eine Portion bringt, zum Beispiel „Parmesan · etwa 8 g pro Portion“, wo das Rezept die Menge angibt. <!-- spot:/recipe/* recipe-why -->
- **Menge gleich im Vorschlag**: Schlägt das Tagebuch vor, eine Zutat als okay zu zählen, stellst du die Menge pro Portion gleich dort mit Minus und Plus ein, bevor du „Ja, zählen“ tippst. <!-- spot:/diary diary-hints -->
- **FODMAP, offen gesagt**: Unter der Auswahl Fruktane, GOS, Sorbit und Mannit steht jetzt eine Zeile, dass die veröffentlichten Tabellen bei diesen Werten abweichen: Teste deine eigene Grenze. <!-- spot:/profile people-list -->
- Sojahack, Sojaschnetzel und rote Linsen statt Fleisch stehen jetzt mit ihrer Trockenmenge da: das angepasste Rezept, die Einkaufsliste und das Ersatz-Blatt zeigen bei Soja ein Drittel der Fleischmenge und bei Linsen knapp die Hälfte, statt gleich viel. <!-- spot:/recipe/* recipe-adapt -->
- Auf einem Speisekarten-Foto zählen bei Gerichten mit Aioli, Hollandaise, Pistou oder Tahini-Dressing im Namen jetzt die üblichen Zutaten (Knoblauch, Eier, Butter, Parmesan, Sesam) als wahrscheinlich: Das Gericht zeigt „Nachfragen“ mit der passenden Frage. <!-- spot:/eating-out/menu menu-dishes -->
- **Früchte nach Stück**: „Kleine Mengen sind ok“ bei Sorbit oder Fruktose versteht jetzt auch „4 Aprikosen“, „2 Zwetschgen“ oder „3 Datteln“: ein paar Stück im Gericht für mehrere zählen als wenig, bisher ging das nur mit Grammangaben. <!-- spot:/profile people-list -->
- Wer Nachtschattengewächse meidet, bekommt jetzt Ersatz, wo das Kochen es erlaubt: Kürbis oder Rote Bete für eine Tomatensauce, Süsskartoffel oder Knollensellerie für Kartoffeln, Zucchini für Aubergine. Viele Kartoffel- und Tomatengerichte heissen dann „Mit Anpassung“ statt „Passt nicht“; der Ersatz ist als spürbar markiert. <!-- spot:/recipe/* recipe-why -->
- **Wenig Sorbit**: „Kleine Mengen sind ok“ wirkt jetzt auch bei Sorbit und bei Fruktose in mehr Früchten: ein paar Aprikosen oder Brombeeren als Deko oder ein Löffel Rosinen im Gericht für vier zählen dann nicht mehr gegen ein Rezept. Die Mengen stammen aus dem Bundeslebensmittelschlüssel (BLS). <!-- spot:/profile people-list -->
- Der Tab Auswärts öffnet jetzt die Speisekarte, das Erste, was du am Tisch brauchst. Die Küchenkarte heisst jetzt Allergiekarte, wie man sie im Restaurant kennt, und ist einen Tipp entfernt, auch ohne Empfang. <!-- spot:/eating-out/menu eat-tabs -->
- Auf einem Speisekarten-Foto zählen bei Gerichten mit Pesto im Namen jetzt Pinienkerne und Parmesan als wahrscheinlich: Wer Pinienkerne meidet, sieht beim Gericht „Nachfragen“ und die Frage nach Pinienkernen. <!-- spot:/eating-out/menu menu-dishes -->
- **Salicylate, offen gesagt**: Unter der Auswahl Salicylate bei einer Person steht jetzt eine Zeile, dass die Werte weniger gesichert sind als die Histaminliste: Teste deine eigene Grenze. <!-- spot:/profile people-list -->
- **Vertragene Menge ändern**: Bei der Person änderst du unter „Verträgt trotzdem“ die „Menge pro Portion“ mit Minus und Plus; ein leeres Feld heißt: in jeder Menge. <!-- spot:/profile people-list -->
- **Arten von Geschäften**: Unter „Märkte“ sind die Ketten nach Supermärkten, Drogerien und Bioläden gruppiert, wenn es in der Nähe mehrere Arten gibt. So findest du schnell das Geschäft für laktosefreie und „frei von“-Produkte. <!-- spot:/shopping/markets market-chains -->

### Behoben
- Rezepte von Schweizer Seiten werden genauer bewertet: „halbiert“ zählt nicht mehr als Bier, Eglifilets zählen als Fisch, und Alltagszutaten wie Zitronensaft, Olivenöl, Kräuter, Rahm und Speckwürfeli tragen jetzt ihre Histamin-Einstufung.
- Fisch, Tofu, Tempeh, Seitan oder Lupine vor einem Stück wie „Kabeljau-Steaks“, „Seitan-Geschnetzeltes“ oder „Tempeh-Gulasch“ zählen nicht mehr als Fleisch, damit diese Rezepte für Vegetarier offen bleiben.
- Wenn du Titel, Zeiten oder Schritte eines Rezepts änderst, springt die Ampel nicht mehr um: Zutaten, die du nicht angefasst hast, behalten, wie stark sie das Gericht tragen, auch in eurer eigenen Fassung.
- Mengen in Kilo oder Liter („1 kg Kartoffeln“, „2 dl Rahm“) passen sich jetzt der Anzahl Personen an, auf der Rezeptseite und im Kochmodus.
- Schlagsahne ohne Milch: Schlagsahne und Sahne, die ein Rezept steif schlägt, bekommen jetzt eine aufschlagbare Pflanzencreme (Soja, Hafer oder Kokos) als Ersatz statt einer Kochcreme, die sich nicht schlagen lässt.
- Zeilen wie „Brustfilet“, „Keulen“ oder „Filetstreifen“ ohne genanntes Tier zählen jetzt als Fleisch, damit Vegetarier sie sehen; „Gemüse-Geschnetzeltes“ und ähnliche pflanzliche Zeilen nicht.
- Ersatzprodukte einzeln geprüft: Für Buttermilch gibt es jetzt Soja- oder Haferdrink mit Zitronensaft statt eines einfachen Pflanzendrinks, Kondensmilch schlägt keinen dünnen Pflanzendrink mehr vor, „Sojasoße“ zählt beim Histamin wie Sojasauce, und „Creme fraiche“ bekommt auch die Kokosmilch als Ersatz.
- Ein Gericht, das du nach den Antworten deiner Gäste in die Mahlzeit planst oder verschiebst, zählt sie jetzt mit: Die Ampel berücksichtigt, was sie nicht vertragen, und sie gehen wieder, wenn sie absagen oder das Gericht woanders hinwandert.

## 2026.12.08

### Neu
- **Immer im Haus**: Im Blatt eines Artikels unter „Zu Hause“ schaltest du „Immer im Haus“ ein (auf Wunsch mit einer Menge für „Nachkaufen ab“); ist er aufgebraucht, steht er von selbst einmal mit „Nachkaufen“ auf der Einkaufsliste. <!-- spot:/shopping/pantry pantry-items -->
- **Grössere Schrift**: Unter Einstellungen → Darstellung macht „Textgrösse“ auf diesem Gerät alles grösser (Gross oder Sehr gross), und jede Seite passt weiter aufs Handy. <!-- spot:/profile text-size -->
- **Haushalt löschen**: Ein eingeladener Haushalt kann sich in den Einstellungen unter „Dein Haushalt“ selbst löschen, und der erste Haushalt kann unter „Weitere Haushalte“ jeden anderen löschen. Zur Bestätigung tippst du den Namen des Haushalts; seine Leute, Listen, das Tagebuch, Fotos, Konten und die Rezepte, die nur er hat, sind sofort weg. <!-- spot:/profile household-invite -->
- **Neue Schritte vorlesen**: Tippe im Kochmodus oben auf den Lautsprecher, dann liest er jeden Schritt vor, zu dem du weiterblätterst, auch auf dem iPhone. Die Wahl bleibt auf diesem Gerät. <!-- spot:/recipe/* recipe-cook -->
- **Ballaststoffe während einer Diät**: Während einer Auslassdiät sagt die Phasenkarte im Tagebuch ruhig, wenn deine Mahlzeiten letzte Woche deutlich weniger Ballaststoffe hatten als vor dem Start, und nennt bis zu drei deiner Rezepte, die zu dir passen und mehr davon bringen. <!-- spot:/diary diary-phase -->
- **Angepasste Schritte und Zeiten**: Unter „Angepasst“ auf der Rezeptseite lässt du die Zubereitung jetzt einmal für deine Ersatzzutaten umschreiben („Schritte und Zeiten anpassen lassen“), mit einem Grund für jede Änderung. Du prüfst die neue Fassung einmal; übernimmst du sie, zeigen Rezeptseite und Kochmodus ab dann diese Fassung, und du kannst sie jederzeit wieder weglassen. <!-- spot:/recipe/* recipe-adapt -->
- **Rezept an einen anderen Haushalt schicken**: Im Teilen-Blatt eines Rezepts schickt «An einen anderen Haushalt» es an den Haushalt, den ihr eingeladen habt (oder der euch eingeladen hat). Es landet bei ihren Rezepten, mit eurer Notiz, euren Fotos und wie viele es bei euch vertragen haben; was sie schon notiert haben, bleibt, und bewertet wird es für ihre Leute. <!-- spot:/recipe/* recipe-more -->
- **Kinder können mithelfen**: Isst ein Kind mit, markiert der Kochmodus die Schritte, bei denen Kinder mithelfen können: eindeutig sichere Schritte wie waschen, rühren, mischen, kneten oder bestreuen, nur in Rezepten ganz ohne Messer, Hitze, rohes Fleisch, rohen Fisch und rohe Eier (Salate, Müesli, kalte Desserts). Was dein Kind übernimmt, entscheidest du. <!-- spot:/recipe/* recipe-cook -->
- **Gemeinsam einkaufen**: Beim Markt deines Einkaufs teilt „Gemeinsam einkaufen“ die Liste nach Abteilungen unter allen auf, die mit einkaufen, jede Person läuft einen Abschnitt des Ladens; ein Tipp auf eine Abteilung gibt sie der nächsten Person. <!-- spot:/shopping shop-together -->
- **Aus einem Buch**: Wenn du eine Kochbuchseite als Foto importierst oder ein Rezept bearbeitest, nimmt „Aus einem Buch?“ Buch, Autorin oder Autor und Seite auf. Die Rezeptseite zeigt dann „Aus «Titel» von Autorin, S. 42“ statt eines Links, und der geteilte Text nennt das Buch statt der Zubereitung. Das Buch bleibt in deinem Haushalt. <!-- spot:/recipe/* recipe-more -->
- **Anlässe mit Ablauf**: Im Wochenplan gibt „Anlass“ einem Essen einen Namen und eine Zeit, zum Beispiel Weihnachten um 18:30. Seine Gerichte stehen als Vorspeise, Hauptgang und Dessert da, und „Ablauf“ rechnet von der Zeit zurück: wann welches Gericht beginnt, was das Rezept am Vortag verlangt und welchen Gerichten noch eine Zeit fehlt. <!-- spot:/week plan-add -->
- **Mit Foto eintragen**: Im Tagebuch bietet „Mahlzeit“ zuerst die heute geplanten oder gekochten Gerichte an, und „Foto vom Teller“ schlägt aus einem Foto bis zu drei eurer eigenen Rezepte vor; ein Tipp trägt es ein, das Foto wird danach gelöscht. <!-- spot:/diary diary-add -->
- **Bilder pro Schritt**: Zeigt eine Rezeptseite zu einem Schritt ein Bild oder ein Video, zeigt der Kochmodus das Bild jetzt direkt unter dem Schritt und das Video als Link zur Quelle. Auf der Rezeptseite markiert eine kleine Kamera diese Schritte. <!-- spot:/recipe/* recipe-cook -->
- **Gäste wählen mit**: Gäste, die über den Einladungslink für heute Abend geantwortet haben, wählen das Gericht jetzt auf ihrer Einladungsseite mit. Ihre Angaben zählen für die drei Vorschläge, und ist das Gericht entschieden, sitzen sie im Wochenplan mit am Tisch. <!-- spot:/ today-card -->
- **Kochkurse**: Unter „Hintergründe“ in der Hilfe führt „Histaminarm kochen: die Grundlagen“ in fünf Schritten durch zwei kurze Hintergründe und drei Arten von Gerichten, gefüllt mit euren eigenen Rezepten für „Heute für“. Ein Schritt zählt als gekocht, sobald du „Wie war’s?“ beantwortest; während einer Auslassdiät für Histamin verlinkt das Tagebuch den Kurs. <!-- spot:/help course-paths -->
- **Überrasch mich**: Unter „Woche füllen“ plant „Überrasch mich“ die freien Abende nur mit Gerichten, denen alle, für die du kochst, 4 oder 5 Sterne gegeben und die sie vertragen haben, grüne zuerst. <!-- spot:/week plan-fill -->
- **Weitere Haushalte**: In den Einstellungen erstellt „Weitere Haushalte“ einen einmaligen Link für Freunde oder Familie. Wer ihn öffnet, bekommt einen eigenen Haushalt mit eigenen Leuten, Listen und Rezepten; ihr seht nichts voneinander. <!-- spot:/profile household-invite -->
- **Gemeinsam wählen**: Ist für heute Abend noch nichts geplant und esst ihr zu zweit oder mehr, schlägt die Karte „Heute“ in der Rezeptliste drei Gerichte vor, die für alle passen. Alle wählen auf dem eigenen Handy, die Stimmen bleiben bis zum Schluss verdeckt, und das Gewinnergericht steht gleich im Wochenplan. <!-- spot:/ today-card -->
- **Menü für alle**: Sobald Gäste auf deine Einladung geantwortet haben, plant „Menü für alle vorschlagen“ im Gäste-Streifen des Wochenplans eine Vorspeise, ein Hauptgericht und ein Dessert ein, die für den ganzen Tisch grün oder gelb sind. „Woche auf die Einkaufsliste“ nimmt sie dann mit. <!-- spot:/week plan-add -->
- **Mag es mild**: In den Einstellungen einer Person sorgt „Mag es mild“ (bei Kindern von 1 bis 6 Jahren schon an) dafür, dass die Rezeptseite scharfe Zutaten wie Chili, Wasabi oder Meerrettich für sie nennt, damit du ihre Portion vor dem Würzen abnehmen kannst. Die Ampel bleibt gleich. <!-- spot:/profile/person/* person-mild -->
- **Ersatz, der bei uns klappt**: Unter „Wie war’s?“ beantwortest du „Hat der Ersatz geklappt?“ für die Ersatz-Zutaten, mit denen du gekocht hast. Nach einem „Nein“ kommt bei euch der nächste Ersatz zuerst, der für alle passt: in Rezepten, Einkaufsliste und Kochmodus. Die Ampel bleibt gleich. <!-- spot:/recipe/* recipe-stars -->
- **Wochenbudget**: Im Wochenplan merkt sich „Budget festlegen“ einen Betrag für die Woche; die Woche zeigt dann, ob der Einkauf ab heute darunter bleibt. <!-- spot:/week plan-budget -->
- **Alles über einen Ersatz**: Tipp auf der Rezeptseite oder bei der Suche nach einer Zutat auf einen Ersatz: Du siehst, wie viel du nimmst, wofür er taugt, wie er schmeckt, worauf du beim Einkauf achtest und welche anderen Ersatz-Zutaten es gibt, jeweils mit, für wen sie passen. <!-- spot:/recipe/* recipe-why -->
- **Gäste füllen selbst aus**: Im Wochenplan macht „Gäste einladen“ an einem Tag einen Link fürs Mittag- oder Abendessen. Deine Gäste sagen darin ohne Konto, was sie nicht vertragen oder nicht mögen; danach zählen sie für die Ampel dieser Mahlzeit, und ihre Angaben werden am Tag danach gelöscht. <!-- spot:/week plan-add -->
- **Zu lange offen?**: Artikel unter „Zu Hause“ mit Öffnungsdatum zeigen jetzt eine ruhige Zeile mit Uhr, wenn sie die übliche Zeit erreichen, die sie offen im Kühlschrank halten, etwa Milch, Rahm, Joghurt, Käse, Aufschnitt und Speck. Das Blatt des Artikels zeigt den Richtwert mit Quelle. <!-- spot:/shopping/pantry pantry-items -->
- **Was ist aufgebraucht?**: Am Ende des Kochmodus zeigt die App, was das Rezept von „Zu Hause“ gebraucht hat: Mengen in der gleichen Einheit zieht sie ab, Unklares hakst du ab, wenn es leer ist, und ohne „Speichern“ ändert sich nichts. Eine Packung, aus der du genommen hast, gilt ab heute als offen. <!-- spot:/shopping/pantry -->
- **So geht’s im Kochmodus**: Braucht ein Schritt eine Küchentechnik wie Anschwitzen, Pochieren oder Nudeln al dente kochen, zeigt er jetzt „So geht’s: …“. Ein Tipp öffnet eine kurze Anleitung direkt im Schritt, deine Timer laufen weiter. Alle Anleitungen stehen auch in der Hilfe unter „Küchentechniken“. <!-- spot:/recipe/* recipe-cook -->
- **Kassenzettel als Foto oder PDF**: Bei „Preise vom Kassenzettel“ kannst du jetzt das PDF aus der App deines Ladens wählen oder den Papierzettel fotografieren, statt den Text einzufügen. Ein PDF wird direkt gelesen, ein Foto mit Claude; du prüfst die Preise im gleichen Formular wie bisher, und die Datei wird nach dem Lesen gelöscht. <!-- spot:/shopping/receipt receipt-file -->
- **Was im Tiefkühler ist**: Nach dem Vorkochen legt ein Tipp im Wochenplan die Portionen für den Tiefkühler unter „Zu Hause“ ab, mit dem Tag, an dem sie eingefroren wurden. Wenn du einem Tag ein Gericht gibst, stehen Gerichte aus dem Tiefkühler zuoberst; aus dem Tiefkühler geplant wird nichts gekocht oder eingekauft, und „Herausgenommen“ am Vorabend nimmt die Portionen wieder heraus. <!-- spot:/week plan-freezer -->
- **Rezept aus dem, was noch da ist**: Braucht kein Rezept, was du unter „Ich habe noch“ eingetippt hast, bietet die Liste „Rezept daraus entwerfen“ an. Die KI schreibt einen Entwurf für alle am Tisch; du prüfst und korrigierst ihn, und beim Speichern wird er bewertet wie jedes Rezept. Das Rezept sagt danach, dass es von der KI entworfen und von dir geprüft ist. Nur mit Claude-Schlüssel, höchstens fünf Entwürfe am Tag. <!-- spot:/recipes filter-sheet -->
- **Fragen fürs Personal**: Tippst du auf einer fotografierten Speisekarte ein Gericht an, siehst du die passenden Fragen in der Sprache der Karte, zum Zeigen: etwa „Si può preparare senza pomodoro?“ mit den Worten der Karte, oder ob Butter oder Parmesan drin ist. <!-- spot:/eating-out/menu menu-dishes -->
- **Sterne pro Person**: Auf der Rezeptseite und am Ende des Kochmodus fragt „Wie war’s?“ jetzt neben „Vertragen?“ nach ein bis fünf Sternen, und die Sortierung „Meiste Sterne“ holt nach oben, was allen am Tisch geschmeckt hat. Die Ampel bleibt gleich. <!-- spot:/recipe/* recipe-stars -->
- **Vorkochen**: Im Wochenplan wählst du unter einem Gericht mit „Vorkochen“ die Tage, an denen es das nochmal gibt, und wie viele Portionen in den Tiefkühler kommen. Der Kochtag sagt, wie viel du kochst, die anderen Tage kaufen nichts ein, und „Woche auf die Einkaufsliste“ kauft alles einmal. Das ersetzt „Als Reste planen“: Morgen ist einer der Tage im Blatt. <!-- spot:/week plan-meal-prep -->
- **Ich habe noch**: Im Filter der Rezeptliste tippst du ein, was weg muss, zum Beispiel Reis und Knoblauch. Die Liste zeigt die Rezepte, die es brauchen, zuerst die, die am meisten davon verwenden und denen am wenigsten fehlt, und jedes sagt, was du hast und was fehlt. Die Ampel bleibt, wie sie ist. <!-- spot:/recipes filter-sheet -->
- **Pinienkerne**: Eine Person kann jetzt Pinienkerne für sich meiden, unter „Alle“ in der Gruppe „Sonstiges“. Sie sind Samen, keine Nüsse, darum deckt „Nüsse“ sie nicht ab; Pesto gilt als „Etikett prüfen“, und Sonnenblumenkerne werden als Ersatz vorgeschlagen. <!-- spot:/profile -->
- **Speisekarte fotografieren**: Unter „Auswärts essen“ → „Speisekarte“ fotografierst du die Karte im Restaurant, prüfst die gelesenen Gerichte und siehst für „Heute für“, welche eher nicht gehen und wonach du fragen solltest, auch was Küchen oft dazugeben (Bouillon, Butter, Käse). Eine Karte verrät wenig, darum gilt kein Gericht einfach als passend. Braucht den Lesedienst wie der Foto-Import. <!-- spot:/eating-out eat-tabs -->
- **Gericht verschieben**: Im Wochenplan verschieben die Pfeile neben einem Gericht es auf einen anderen Tag oder eine andere Mahlzeit. Die Leute am Tisch bleiben gleich, und was am Kochtag frisch gekauft wird, zieht auf der Einkaufsliste mit. <!-- spot:/week plan-move -->
- **Kochen mit dem, was da ist**: Unter „Zu Hause“ geht es jetzt zu den Rezepten, für die schon etwas da ist, zuerst was für „Heute für“ passt, dann was am wenigsten fehlt. Jedes Rezept sagt, was noch fehlt; Salz, Pfeffer, Öl und Wasser zählen als vorhanden. Den gleichen Filter gibt es in der Rezeptliste als „Mit dem, was da ist“. <!-- spot:/shopping/pantry pantry-recipes -->
- **Kinderportionen**: Bei einer Person wählst du jetzt die Altersgruppe. Ein Kind zählt als Teil einer Portion, die Rezeptseite rechnet die Mengen entsprechend und sagt „Für 2 Erwachsene und 1 Kind“. <!-- spot:/profile/person/* person-age-group -->
- **Dein Monat**: „Monatsrückblick“ im Tagebuch zählt den Monat einer Person: gekochte Gerichte aus dem Wochenplan, neu ausprobierte Rezepte, neue Favoriten, was vertragen wurde und die Tagebucheinträge. Nur Zahlen, keine Bewertung; in den ersten Tagen eines Monats erscheint der vergangene Monat von selbst, und „Teilen“ macht ein Bild ohne Beschwerden. <!-- spot:/diary diary-month -->
- **Was der Einkauf kostet**: Unter „Auf die Einkaufsliste“ im Rezept und „Woche auf die Einkaufsliste“ im Wochenplan steht jetzt ungefähr, was der Einkauf kostet, aus den Preisen, die ihr notiert oder vom Kassenzettel übernommen habt. Grundzutaten wie Salz, Öl und Gewürze zählen nicht mit, Zutaten ohne Preis werden gezählt, nie geschätzt. <!-- spot:/week plan-shop -->
- **Wörter auf Etiketten**: Unter der Küchenkarte zeigt „Auf Etiketten im Laden“ in der Sprache der Karte, was auf Packungen steht, für alles, was deine Runde meidet: worauf du achten kannst und welche Wörter heissen, dass es drin ist. Wie die Karte bleibt es auch ohne Netz auf dem Handy. <!-- spot:/eating-out label-words -->
- **Hintergründe**: Kurze Erklärungen mit Quellen hinter der Ampel: warum gereifte und fermentierte Lebensmittel, warum frisch und keine Reste, was DAO ist, was „wenig ist ok“ heißt, wie viel Laktose geht und wie wir bewerten. „Mehr dazu“ unter den Gründen eines Rezepts öffnet die passenden, und „So bewerten wir“ öffnet jetzt die ganze Erklärung. Alle findest du in der Hilfe unter „Hintergründe“. <!-- spot:/recipe/* recipe-articles -->
- **Zu Hause**: Der Einkauf hat jetzt zwei Ansichten, „Liste“ und „Zu Hause“. Nach dem Einkauf räumt „Einräumen“ das Abgehakte mit Menge und Datum ein; dort trägst du ein, was schon im Schrank ist, wie viel noch da ist und wann eine Packung geöffnet wurde, und hakst Aufgebrauchtes ab. <!-- spot:/shopping shop-views -->
- **Mahlzeiten in Apple Health**: Auf iPhone und iPad gibt der Senden-Knopf neben einer Mahlzeit in deinem eigenen Tagebuch ihre Nährwerte an Apple Health, über einen Kurzbefehl, den du einmal einrichtest (Schritte in der Hilfe). <!-- spot:/help apple-health -->
- **Mit der Stimme kochen**: Im Kochmodus aufs Mikrofon tippen und „weiter“, „zurück“, „vorlesen“ oder „Timer starten“ sagen; Schritte lassen sich auch vorlesen. Erkannt wird nur auf dem Gerät (heute Chrome und Edge), nichts, was du sagst, verlässt es. <!-- spot:/recipe/* recipe-cook -->
- **Nährwerte als Tabelle**: Im Bericht fürs Arztgespräch laden „Pro Mahlzeit“ und „Pro Tag“ die Nährwerte des gewählten Zeitraums als CSV-Datei für Tabellen und andere Tracking-Apps herunter. <!-- spot:/diary/report diary-export -->
- **Scannen und abhaken**: Prüfst du ein Produkt, das auf deiner Einkaufsliste steht, bietet die Antwort an, die Zeile abzuhaken, und „Als unser Produkt merken“ behält es für diesen Eintrag. <!-- spot:/shopping shop-scan -->
- **Saison im Filter und in der Woche**: Im Filter gibt es „In Saison“ für Rezepte, deren Hauptzutaten diesen Monat frisch aus der Schweiz kommen, und „Woche füllen“ nimmt solche zuerst, wenn sie sonst gleich gut passen. <!-- spot:/recipes filter-sheet -->
- **Low FODMAP Schritt für Schritt**: Im Tagebuch startet „Auslassdiät begleiten“ jetzt auch Low FODMAP: alle sechs Gruppen meiden, dann eine Gruppe nach der anderen mit deinen Mahlzeiten testen, und „Vertragen“ nimmt die Gruppe aus deinen Einstellungen. <!-- spot:/diary diary-phase -->
- **Saison**: Ein kleines Blatt zeigt Rezepte, deren Hauptzutaten diesen Monat frisch aus der Schweiz kommen, in der Rezeptliste und auf der Rezeptseite neben der Zutat. An der Ampel ändert es nie etwas; woher die Monate kommen, steht in der Hilfe. <!-- spot:/recipe/* ingredients -->
- **Deine eigene Menge pro Zutat**: Zeigt dein Tagebuch mindestens fünf Mahlzeiten mit zum Beispiel Crème fraîche und bekannter Menge pro Portion, und nie Beschwerden danach, bieten die Hinweise an, sie bis zur mittleren Menge, die du gegessen hast, als okay zu zählen. „Ja“ trägt sie mit dieser Menge unter „Eigene Erfahrung“ ein („crème fraîche · bis 75 g“); Rezepte mit mehr davon oder unbekannter Menge zählen weiter. <!-- spot:/diary diary-hints -->
- **Produkt prüfen**: Auf der Einkaufsliste liest „Produkt prüfen“ den Strichcode mit der Kamera (oder du tippst die Nummer ein) und zeigt, ob es für „Heute für“ passt und warum; die Daten kommen von Open Food Facts, und eine unbekannte Zutat wird genannt statt geraten. <!-- spot:/shopping shop-scan -->
- **Nährwerte im Tagebuch**: Eine Mahlzeit aus deinen Rezepten behält Energie und Nährwerte einer Portion, so wie die Rezeptseite sie für dich zeigt. Jeder Tag zeigt seine Summe neben dem Datum, und der Bericht fürs Arztgespräch ergänzt den Tag im Schnitt und die Summe pro Woche. <!-- spot:/diary diary-report -->
- **Unser Produkt vom Kassenzettel**: Beim Prüfen eines Kassenzettels hat jeder Artikel ohne eigenes Produkt einen Schalter „Als unser Produkt merken“. Schalt ihn ein, und die Zeile vom Kassenzettel wird zum Produkt, das die Liste bei diesem Artikel zeigt, im Markt des Kassenzettels. Ein Produkt, das ihr schon gewählt habt, wird nie ersetzt. <!-- spot:/shopping shop-prices -->
- **Low FODMAP**: Bei einer Person kann man unter „Allergien und mehr“ jetzt Fruktane (Weizen, Zwiebel, Knoblauch), GOS (Hülsenfrüchte) und Mannit (Pilze, Blumenkohl) meiden, einzeln oder mit „Low FODMAP“ alle FODMAP-Gruppen auf einmal; Knoblauchöl und Frühlingszwiebelgrün gibt es als Ersatz. <!-- spot:/profile -->
- **Kleine Mengen aus dem Tagebuch**: Meidest du Fruktose oder Sorbit und zeigt dein Tagebuch mindestens fünf Mahlzeiten mit nur wenig davon und ohne Beschwerden, fragen die Hinweise, ob kleine Mengen als okay zählen sollen; „Ja“ stellt es bei der Person ein, „Rückgängig“ nimmt es zurück. <!-- spot:/diary diary-hints -->
- **Nährwerte pro Person**: Am Ende der Zutaten zeigt die Rezeptseite Energie, Fett, Kohlenhydrate, Eiweiß und mehr für eine Portion, gerechnet mit dem Ersatz, den „Heute für“ wählt, und mit dem Anteil am Tagesbedarf. <!-- spot:/recipe/* nutrition -->
- **Nickel**: Bei ärztlich festgestellter Nickelallergie kann eine Person jetzt unter „Weitere“ Nickel meiden. Es zählen Kakao, Soja, Hülsenfrüchte, Nüsse, Hafer, Buchweizen, Vollkorn und Konserven. Der Gehalt schwankt mit Boden und Kochgeschirr, nimm es als Richtschnur. <!-- spot:/profile -->
- **Preise vom Kassenzettel**: Unter „Preise notieren“ auf der Einkaufsliste fügst du den Text eines digitalen Kassenzettels ein; die App findet die Artikel deiner Liste, übernimmt Datum und Markt, und du prüfst die Beträge, bevor sie gespeichert werden. <!-- spot:/shopping shop-prices -->
- **Salicylate**: Auf der Seite einer Person gibt es unter „Allergien und mehr“ bei „Weitere“ jetzt Salicylate. Dann zählen getrocknete Gewürze, Trockenobst, viele Beeren, Tomatenmark, Honig, Minze, Tee und Wein, und „Warum diese Bewertung?“ sagt dazu, dass Salicylatwerte je nach Sorte und Reife schwanken. <!-- spot:/profile people-list -->
- **Küchenkarte fürs Restaurant**: Unter „Heute für“ → „Weitere“ → „Auswärts essen“ (oder auf der Seite einer Person) sagt eine Karte dem Personal, was weg muss und was du fragen kannst, auf Deutsch, Englisch, Spanisch, Französisch, Italienisch oder Portugiesisch, im Vollbild und ohne Internet. <!-- tour:auswaerts -->
- **Angepasstes Rezept**: Bei einem gelben Rezept zeigt „Angepasst“ unter „Heute für“ das Rezept mit den Ersatzzutaten: Die Zutatenzeile nennt den Ersatz und seine Menge, die Schritte nennen ihn neben dem Original, und jede Änderung ist markiert. „Original“ zeigt das Rezept wie geschrieben. <!-- spot:/recipe/* recipe-adapt -->
- **Kleine Mengen sind ok**: Bei Fruktose und Sorbit kann eine Person kleine Mengen pro Portion als verträglich markieren; ein Teelöffel Honig im Dressing für vier macht das Rezept dann nicht mehr rot. <!-- spot:/profile people-list -->
- **Nachtschattengewächse**: Eine Person kann jetzt Nachtschattengewächse meiden (unter „Weitere“ bei „Allergien und mehr“). Tomate, Kartoffel, Peperoni, Chili, Paprika- und Cayennepulver, Aubergine, Goji und Physalis zählen; bei Curry, Gewürzmischungen, Salsa, Kimchi und Gnocchi heisst es „Etikett prüfen“. Süsskartoffel und schwarzer Pfeffer sind keine Nachtschattengewächse. <!-- spot:/profile people-list -->
- **Unser Produkt**: Bei jedem Artikel auf der Einkaufsliste öffnet der Wegweiser jetzt das Blatt des Artikels mit „Unser Produkt“ zuoberst: Notiere, welches Produkt ihr dafür kauft, für jeden Markt oder einen eurer Märkte. Die Liste zeigt es unter dem Artikel, im gewählten Markt das Produkt dieses Markts, für den ganzen Haushalt. <!-- spot:/shopping shop-move -->
- **Ampel in Portal-Listen**: Auf Fooby, Betty Bossi, Swissmilk, Migusto und GuteKüche zeigt die Browser-Erweiterung die Ampel jetzt auch auf Rezeptkarten in Listen, Suchergebnissen und „Weitere Rezepte“, für Rezepte, die du schon in der App hast. <!-- spot:/profile -->
- **Einzelne Nüsse**: Unter „Alle“ auf der Seite einer Person wählst du jetzt einzelne Nüsse (Mandeln, Haselnüsse, Walnüsse, Cashews und vier weitere) statt aller Nüsse; andere Nüsse passen dann, und einfach „Nüsse“ oder eine Nussmischung zeigt „Etikett prüfen“. <!-- spot:/profile -->
- **Hülsenfrüchte meiden**: Unter „Allergien und mehr“ lassen sich jetzt Hülsenfrüchte wählen: Bohnen, Linsen, Erbsen, Kichererbsen und Bockshornklee zählen, ebenso Soja, Erdnüsse und Lupinen. Hummus, Falafel und Dal werden erkannt; bei Currypulver und Glasnudeln heisst es „Etikett prüfen“. <!-- spot:/profile -->
- **Ampel auf deinen eigenen Seiten**: Auf der Einstellungsseite der Browser-Erweiterung fügst du unter „Eigene Rezeptseiten“ jetzt weitere Rezeptseiten hinzu; der Browser fragt einmal nach Zugriff auf genau diese Seite, und Rezepte dort bekommen die Ampel auch. <!-- spot:/profile -->
- **Offene Entwürfe**: Ein Rezept aus einem Foto oder Text, oder ein selbst geschriebenes, das du noch nicht gespeichert hast, wartet jetzt unter „Offene Entwürfe“ auf der Import-Seite: antippen zum Weitermachen oder verwerfen. <!-- spot:/import import-drafts -->
- **Heute auf einen Blick**: Ist für heute etwas geplant, zeigt die Rezeptliste es ganz oben, mit der Ampel für die Leute am Tisch. Für Fisch oder Fleisch der nächsten Tage erinnert sie daran, es erst am Kochtag frisch oder tiefgekühlt zu kaufen. <!-- spot:/ today-card -->
- **Einmal kochen, zweimal essen**: Steht im Wochenplan dasselbe Gericht an zwei Tagen? Tippe beim ersten auf „Vorkochen“ und hake den zweiten Tag an: Der erste Tag sagt dann, wie viele Portionen du kochst, und „Woche auf die Einkaufsliste“ kauft alles einmal für beide Tage. <!-- spot:/week plan-meal-prep -->
- **Ampel auf Schweizer Portalen**: Die Browser-Erweiterung zeigt die Ampel jetzt auch auf Fooby, Betty Bossi, Swissmilk, Migusto und GuteKüche neben dem Rezepttitel; ein Rezept, das sie noch nicht kennt, wird einmal importiert. Dein Token für die Erweiterung findest du bei deinem Zugang. <!-- spot:/profile -->
- **Fisch frisch kaufen**: Steht Fisch oder Fleisch an einem späteren Tag im Wochenplan? Isst jemand mit Histaminintoleranz mit, rät der Plan jetzt, es erst am Kochtag oder tiefgekühlt zu kaufen, denn beim Warten bildet sich Histamin. <!-- spot:/week plan-fresh -->
- **Hinweis zu Resten**: Steht im Wochenplan dasselbe Gericht an zwei Tagen hintereinander, und isst jemand mit Histaminintoleranz mit? Dann rät der Plan an beiden Tagen, die zweite Portion gleich nach dem Kochen einzufrieren, denn im Kühlschrank bildet sich Histamin. <!-- spot:/week plan-leftovers -->
- **Bezahlte Preise**: Unter den abgehakten Zeilen der Einkaufsliste merkt sich „Preise notieren“, was du pro Artikel bezahlt hast; beim nächsten Mal steht bei der Zeile „Zuletzt 2.40 bei …“. <!-- spot:/shopping shop-prices -->
- **Aus ZIP wiederherstellen**: Auf der Seite „Datenschutz“ holt „Aus einer ZIP-Datei wiederherstellen“ Personen, Gruppen, Einkaufsliste, Wochenplan, Märkte und Notizen aus einer Datei von „Alles herunterladen“ zurück, etwa nach einem Umzug. Fehlende Rezepte mit Link werden neu importiert. <!-- spot:/privacy privacy-restore -->

### Verbessert
- Haushalt und Einstellungen sind aus der Tab-Leiste in den runden Knopf mit deinem Initial oben rechts gezogen. <!-- tour:start -->
- Auswärts essen hat jetzt einen eigenen Tab: Küchenkarte und Speisekarte sind im Restaurant mit einem Tipp offen. <!-- tour:auswaerts -->
- **Wahl tauschen und teilen**: Wer die Wahl gestartet hat, tauscht ein Gericht mit „Tauschen“ und stellt ein anderes aus der Rezeptliste zur Wahl; mit „Link teilen“ bekommen die anderen den Link zur Wahl. <!-- spot:/ today-card -->
- **Woche im Budget füllen**: Mit einem Wochenbudget nimmt „Woche füllen“ unter gleich gut passenden Gerichten die günstigeren und hört auf, bevor der Einkauf der Woche darüber käme. An der Ampel ändert das nichts. <!-- spot:/week plan-fill -->
- **Grenzen für Haushalte**: Die App nimmt nur eine begrenzte Zahl an Haushalten und Konten auf, damit sie auf einem kleinen Server bleibt. Ist die Grenze erreicht, sagen das die Einstellungen, statt einen neuen Link anzubieten; schon verschickte Links funktionieren weiter. Unter Datenschutz steht jetzt, wer die App für einen eingeladenen Haushalt betreibt. <!-- spot:/profile household-invite -->
- „So bewerten wir“ in den Einstellungen nennt jetzt alles, was man für eine Person wählen kann: neben Histamin, Laktose und Allergenen auch die FODMAP-Gruppen, Salicylate, Nickel, Nachtschattengewächse und Hülsenfrüchte. <!-- spot:/profile about-rating -->
- Der Foto-Import sagt jetzt, dass auch Rezeptkarten aus Kochboxen gehen: Vorder- und Rückseite zusammen fotografieren, Entwurf prüfen, fertig. <!-- spot:/import import-photo -->
- **Mehr Hintergründe**: Vier neue kurze Artikel mit Quellen: Allergene und was „kann enthalten“ bedeutet, Fruktose, Sorbit und FODMAP, Salicylate und Nickel im Essen. „Mehr dazu“ unter den Gründen eines Rezepts öffnet sie jetzt auch, wenn ein Allergen oder eine dieser Unverträglichkeiten der Grund ist. <!-- spot:/recipe/* recipe-articles -->
- **Kinderportionen im Wochenplan**: „Woche auf die Einkaufsliste“, die Kosten der Woche und der Hinweis „Koch … Portionen“ zählen Kinder jetzt als Teil einer Portion, wie die Rezeptseite. <!-- spot:/week plan-shop -->
- **Preis pro Portion**: Nennt der Kassenzettel die Packungsgrösse („Vollmilch 1l“, „Rüebli 0.512 kg“), merkt sich die App sie jetzt mit dem Preis. Der Einkauf zählt dann so viele Packungen, wie Rezept oder Woche brauchen, und ein Rezept zeigt ungefähr, was eine Portion kostet: den Teil jeder Packung, den es braucht. <!-- spot:/recipe/* -->
- **Arztbericht nach deiner Wahl**: Unter „Inhalt“ wählst du, was hineinkommt (Einstellungen, Übersicht und Hinweise, Nährwerte, Einträge und ihre Notizen). Notizen und Nährwerte sind zuerst aus, und die letzte Zeile sagt, wann der Bericht erstellt wurde und was er enthält. <!-- spot:/diary/report report-parts -->
- Etwas gekauft, das nicht auf der Liste stand? Nach „Produkt prüfen“ räumt „Zu Hause einräumen“ das gescannte Produkt direkt unter „Zu Hause“ ein, mit der Packungsgröße als Menge. <!-- spot:/shopping shop-scan -->
- **Abteilung erst beim Hinzufügen**: Auf der Einkaufsliste erscheint „Abteilung: automatisch“ erst, wenn du etwas eintippst, damit klar ist, dass es zu diesem Eintrag gehört. <!-- spot:/shopping shop-add -->
- **Küchenkarte teilen**: „Karte teilen“ neben „Vollbild zeigen“ öffnet ein Blatt: die Karte als Bild oder Text schicken, kopieren oder drucken. Die Sprache der Karte merkt sich die App auf diesem Gerät. <!-- spot:/eating-out kitchen-card-share -->
- **Wenig Fruktane**: „Kleine Mengen sind ok“ gibt es jetzt auch für Fruktane: ein Esslöffel Mehl in der Sauce für vier oder eine halbe Knoblauchzehe zählt dann nicht mehr gegen ein Rezept. Auch das Tagebuch kann es dir nach genug Mahlzeiten ohne Beschwerden vorschlagen. <!-- spot:/profile people-list -->
- „Produkt prüfen“ kennt jetzt kleine Mengen: Hat jemand kleine Mengen Fruktose oder Sorbit als okay markiert und zeigt das Etikett, dass eine Portion nur wenig davon enthält (über den aufgedruckten Anteil und die Portionsgröße), ist das Produkt gelb statt rot, mit dieser Zutat als Grund. <!-- spot:/shopping shop-scan -->
- Kassenzettel lernen dazu: Findet die App zu einem Artikel keine Zeile, wählst du sie beim Prüfen einmal aus; der Preis wird übernommen und der nächste Kassenzettel erkennt die Zeile selbst. Abkürzungen wie „LF“ oder „Vollm.“ versteht sie auch. <!-- spot:/shopping shop-prices -->
- **Angepasste Fassung beim Kochen**: Kochmodus und geteilter Rezepttext folgen jetzt dem Schalter „Original · Angepasst“: Beim Kochen der angepassten Fassung nennen Zutaten und Schritte den Ersatz, markiert wie auf der Rezeptseite. Ein Ersatz mit anderer Menge kommt in dieser Menge auf die Einkaufsliste. <!-- spot:/recipe/* recipe-adapt -->
- **Allergien nach Gruppen**: Auf der Seite einer Person stehen gewählte Allergien und mehr jetzt zuerst, dann die häufigen; „Alle“ zeigt jede Auswahl nach Gruppen (EU-Allergene, Zucker, Pflanzenfamilien, Sonstiges) mit einem Suchfeld, und „Eigene Erfahrung“ folgt direkt danach. <!-- spot:/profile -->
- Unter Märkte findet die Suche jetzt auch Drogerien (dm, Müller, Rossmann, Budni) mit vielen laktosefreien und „frei von“-Produkten sowie die Bio-Supermärkte denn's und Bio Company. <!-- spot:/shopping/markets market-chains -->
- „Entwicklung“ in der Hilfe zeigt geplante Funktionen jetzt in deiner Sprache, auch bei denen in Arbeit; neue Ideen stehen auf Englisch da, bis sie übersetzt sind. <!-- spot:/roadmap -->
- **Tagebuch als Tab**: Das Tagebuch ist aus den Einstellungen in einen eigenen Tab neben Einkauf gezogen, so ist eine Mahlzeit oder Beschwerde mit einem Tipp notiert. <!-- tour:tagebuch -->
- **Bewertung ohne Knopf**: Die Rezeptseite zeigt kein „Neu bewerten“ mehr. Die Bewertung folgt jedem Update von selbst, du musst nichts antippen. <!-- spot:/recipe/* recipe-why -->
- Fruchtzucker wird jetzt auch dort erkannt, wo er sich versteckt: Fruktose-Glukose-Sirup zählt als Fruchtzucker, bei Glukose-Fruktose-Sirup, Isoglukose, Fruchtsaft und Fruchtsüsse heisst es „Etikett prüfen“, und Süssmost und Birnel zählen wie Apfel und Birne. Für die Sirupe schlägt das Rezept Glukosesirup vor. <!-- spot:/recipe/* recipe-why -->
- Auf der Einkaufsliste sagen Fisch und Fleisch aus dem Wochenplan jetzt, an welchem Tag sie gekocht werden („Für Donnerstag: erst am Kochtag kaufen oder tiefgekühlt“), wenn jemand am Tisch eine Histaminintoleranz hat. <!-- spot:/shopping shop-fresh -->
- **Marktpreise vergleichen**: Neben dem zuletzt bezahlten Preis zeigt eine Zeile der Einkaufsliste jetzt auch, was es zuletzt in bis zu zwei anderen Märkten gekostet hat („Zuletzt 2.80 bei Coop · Migros 2.40“). <!-- spot:/shopping shop-prices -->
- „Preise notieren“ auf der Einkaufsliste sagt jetzt, wenn im Total Preise von einem anderen als dem gewählten Markt stecken. <!-- spot:/shopping shop-prices -->
- Merkt sich die Einkaufsliste eine Abteilung für etwas, zeigt das Verschieben-Blatt das an und du kannst sie vergessen lassen, damit es nächstes Mal wieder automatisch einsortiert wird. <!-- spot:/shopping shop-move -->
- **Tagebuch beim Wiederherstellen**: „Aus einer ZIP-Datei wiederherstellen“ auf der Datenschutzseite holt jetzt auch die Tagebuch-Einträge der Personen zurück, deren Tagebuch du sehen darfst. <!-- spot:/privacy privacy-restore -->
- **Preise pro Markt**: Die Einkaufsliste merkt sich den zuletzt bezahlten Preis pro Markt; beim Einkauf im Coop zeigen Zeile und Summe den Coop-Preis, sonst den letzten mit dem Markt, wo du ihn bezahlt hast. <!-- spot:/shopping shop-prices -->
- „Aus einer ZIP-Datei wiederherstellen“ holt jetzt auch deine eigenen Rezepte ohne Link zurück: Sie werden aus ihrem Text wieder gespeichert, samt Favoriten und Notizen. <!-- spot:/privacy privacy-restore -->
- Auf der Einkaufsliste landet ein eigener Eintrag, den du in eine andere Abteilung verschoben oder mit einer gewählten Abteilung hinzugefügt hast, beim nächsten Mal mit „automatisch“ wieder dort. <!-- spot:/shopping shop-add -->
- Auf der Einkaufsliste schlägt „Wo kaufst du ein?“ die Märkte deiner gewählten Ketten in der Nähe vor, solange du noch keine eigenen Märkte hast; kaufst du in einem ein, kommt er zu „Deine Märkte“. <!-- spot:/shopping shop-markets -->
- Auf der Einkaufsliste verschiebt das kleine Schild neben einer Zeile sie in eine andere Abteilung, damit sie dort steht, wo du sie in deinem Laden findest. <!-- spot:/shopping shop-move -->
- **Alle Häkchen weg**: Kochst du ein Rezept zweimal? Unter den Zutaten, auf der Rezeptseite und im Kochmodus, nimmt „Alle Häkchen weg“ alle Häkchen auf einmal weg. <!-- spot:/recipe/* ingredients -->
- Unter „Preise notieren“ auf der Einkaufsliste rechnet die Zeile „Zusammen“ die notierten Preise der abgehakten Zeilen zusammen. <!-- spot:/shopping shop-prices -->

### Behoben
- Auf der Einkaufsliste heisst „1 kg Kartoffeln“ jetzt „Kartoffeln“ statt „Kg Kartoffeln“, wird mit den anderen Kartoffel-Zeilen zusammengelegt und findet den notierten Preis.
- **Ruhiges Abhaken auf der Einkaufsliste**: Beim Abhaken mit Verbindung blitzt nicht mehr kurz „Noch nicht abgeglichen“ auf; der Hinweis erscheint nur noch, wenn eine Änderung wirklich auf dem Handy wartet (offline oder wenn das Senden scheitert).
- **Einkaufsliste drucken auf dem iPhone**: Der Drucken-Knopf öffnet den Druckdialog jetzt sofort; vorher kam er erst, wenn man die Seite verlassen hatte.
- „So bewerten wir“ in den Einstellungen nennt jetzt auch Fruktose und Sorbit, und die installierte App beschreibt sich als Rezepte, Wochenplan und Einkaufsliste für Haushalte mit Unverträglichkeiten.
- Unter „Entwicklung“ zeigt die Spalte „Live“ jetzt jedes Feature, das live gegangen ist, nach Tag gruppiert („Heute“, „Gestern“, dann das Datum), statt nur der letzten zwölf. Der neueste Tag ist offen; tipp auf einen älteren Tag, um seine Features zu sehen. <!-- spot:/roadmap -->
- Die Browser-Erweiterung zeigt die Ampel jetzt auch auf Rezeptseiten, die ihre Rezeptdaten erst kurz nach der Seite laden, und wenn ein Portal ohne Neuladen von einer Liste zu einem Rezept wechselt.
- Was du ohne Verbindung auf die Einkaufsliste setzt, bleibt jetzt in der Abteilung, die du dafür gewählt hast, statt neu einsortiert zu werden, sobald das Handy wieder online ist.

## 2026.12.07

### Neu
- **Deine Ketten**: Auf der Seite „Märkte“ tippst du die Ketten an, bei denen du einkaufst; Liste und Karte zeigen dann nur noch diese, deine eigenen Märkte bleiben immer. <!-- spot:/shopping/markets market-chains -->
- **Listen drucken**: Einkaufsliste und Wochenplan haben jetzt auch einen Drucker-Knopf: eine ruhige Seite mit leeren Kästchen zum Abhaken oder die Woche für den Kühlschrank. <!-- spot:/shopping shop-print -->
- **Konto löschen**: Bei deinem Zugang entfernt „Mein Konto löschen“ nach einer Rückfrage deine Passkeys, Geräte-Links und dein Token für die Erweiterung; Personen, Rezepte und Listen des Haushalts bleiben. Die letzte Person mit Zugang kann ihr Konto nicht löschen. <!-- spot:/profile -->
- **Ersatz für die meisten**: Passt kein Ersatz für alle am Tisch, nennt die Rezeptseite den, der den meisten hilft, und für wen die Zutat ein Problem bleibt. <!-- spot:/recipe/* recipe-why -->
- **Bericht fürs Arztgespräch**: Im Tagebuch fasst „Bericht fürs Arztgespräch“ die letzten 2, 4 oder 12 Wochen auf einer Seite zusammen: Unverträglichkeiten und eigene Erfahrung der Person, wie oft welche Beschwerden kamen, die Hinweise und jeden Eintrag mit Tag und Uhrzeit. „Drucken oder als PDF“ macht daraus Papier oder eine Datei zum Mitnehmen. <!-- spot:/diary diary-report -->
- **Auslassdiät im Tagebuch**: „Auslassdiät begleiten“ führt durch drei Phasen: 10 bis 14 Tage meiden, dann ein Lebensmittel nach dem anderen testen und als Test markieren, danach nach deinen Ergebnissen essen. Das Tagebuch zählt die Tage und zeigt, was nach jedem Test kam. Nur Hinweise, am besten mit ärztlicher oder ernährungsberaterischer Begleitung. <!-- spot:/diary diary-phase -->
- **Hinweise im Tagebuch**: Ab zehn Mahlzeiten, nach drei davon mit Beschwerden, zeigt das Tagebuch, welche Zutaten und welche Belastungen (viel Histamin, setzt Histamin frei, Laktose …) vor Beschwerden öfter dabei waren als sonst, und was du oft ohne Beschwerden gegessen hast. Unter „Mehr dazu“ kommen Verdächtige mit einem Tipp ins Profil unter „Verträgt nicht“. Nur gezählt, ein Hinweis für dich und fürs Arztgespräch, nie eine Diagnose. <!-- spot:/diary diary-hints -->
- **Ess- und Symptom-Tagebuch**: Unter Einstellungen → Gesundheit (oder über den Kurzbefehl am App-Symbol) hält das „Tagebuch“ fest, was du gegessen hast und wie es dir ging, nach Tagen: ein Rezept aus der Sammlung oder frei getippt, und Beschwerden mit ihrer Stärke. Auch die Antworten bei „Vertragen?“ erscheinen dort. Dein Tagebuch siehst nur du. Es gibt Hinweise für dich und fürs Arztgespräch, nie eine Diagnose. <!-- spot:/diary diary-add -->
- **Was hast du nicht vertragen?**: Steckt eine Zutat in mehreren Rezepten, die jemand nicht vertragen hat, zeigt die Seite der Person unter Einstellungen das an („in 2 von 3 Rezepten“), und ein Tipp merkt sie unter „Verträgt nicht“. <!-- spot:/profile people-list -->
- **Euer eigener Laufweg**: Wenn du gewählt hast, wo du einkaufst, kannst du beim Markt unter „Laufweg“ die Abteilungen nach oben oder unten schieben, bis sie zu eurem Weg durch diesen Laden passen. Die Einkaufsliste folgt ihm, wann immer ihr dort einkauft, für alle im Haushalt. <!-- spot:/shopping -->
- **Zutat prüfen**: Tipp eine Zutat in die Rezeptsuche, zum Beispiel „Sahne“, und über den Rezepten steht, was sie für jede Person von „Heute für“ bedeutet: passt, welcher Ersatz hilft oder dass es keinen gibt, mit dem Grund. <!-- spot:/recipes search -->
- **Alles herunterladen**: Auf der Seite „Datenschutz“ speichert „Alles herunterladen“ Personen, Gruppen, Einkaufsliste, Wochenplan, Märkte, Notizen und alle Rezepte als eine ZIP-Datei, für deine Unterlagen oder zum Mitnehmen. <!-- spot:/privacy -->
- **Einkaufsliste nach Abteilung**: Auf der Einkaufsliste steht, was du noch brauchst, jetzt in der Reihenfolge, in der du durch den Laden gehst: Obst und Gemüse, Brot, Fleisch und Fisch, Milchprodukte und so weiter, jeweils mit kurzer Überschrift. Ein Ersatz steht dort, wo du ihn findest (Hafersahne im Kühlregal, nicht bei der Sahne). Eigene Einträge und was schon vor dem Update auf der Liste war, stehen unter „Weiteres“. <!-- spot:/shopping -->
- **Aus „nicht vertragen“ lernen**: Antwortet jemand bei „Vertragen?“ auf einem grünen oder gelben Rezept mit „Nein“, zeigt die Rezeptseite jetzt dessen Zutaten mit Histamin oder Laktose und fragt, woran es gelegen haben könnte. Antippen und „Im Profil merken“ trägt sie bei der Person unter „Verträgt nicht“ ein, ab dann zählen sie für die Ampel. <!-- spot:/recipe/* -->
- **Deine eigene Verträglichkeit**: In den Einstellungen trägst du pro Person Zutaten ein, die sie trotzdem verträgt, und solche, die sie nicht verträgt. Die Ampel folgt dieser Erfahrung: Eine vertragene Zutat zählt nicht mehr für Histamin oder Laktose, eine unverträgliche immer, und die Rezeptseite sagt warum. Diäten und Allergien gelten weiter. <!-- spot:/profile -->
- **Wo kaufst du ein?**: Auf der Einkaufsliste stehen deine Märkte jetzt offen und nah zuerst. Tipp auf „Hier einkaufen“, dann steht dieser Markt oben auf der Liste, mit euren Notizen, den Eigenmarken und dem Weg, für den ganzen Haushalt, bis die Liste geleert ist. <!-- spot:/shopping -->
- **Einrichten beim ersten Besuch**: Beim ersten Start fragt die Rezeptliste nach deinem
  Namen und danach, was du nicht verträgst. So passt die Ampel sofort zu dir. Erst danach
  kommt der Rundgang. <!-- spot:/profile -->
- **Märkte offen jetzt**: Märkte zeigen jetzt „Offen bis 20:00“, „Schließt in 20 Min.“
  oder „Geschlossen, öffnet morgen 08:00“ statt nur der rohen Öffnungszeiten, die darunter
  stehen bleiben. Für früher geladene Märkte tippst du einmal auf „Märkte in der Nähe laden“. <!-- spot:/shopping/markets -->
- **Akzentfarbe**: Unter „Einstellungen“ → „Darstellung“ wählst du neben Hell und Dunkel
  die Akzentfarbe der App: Salbei (das bekannte Grün), Heidelbeere, Pflaume oder Rote Bete.
  Die Ampel behält ihre Farben. <!-- spot:/profile -->
- **Notizen pro Markt**: Unter „Märkte“ hat jeder deiner Märkte jetzt Notizen für den ganzen
  Haushalt („laktosefreier Rahm: Kühlregal hinten links“), mit Name und Datum.
  Sie stehen auch auf der Einkaufsliste beim Markt. <!-- spot:/shopping/markets -->
- **Eigenes Rezept schreiben**: Unter „Rezept importieren“ öffnet „Eigenes Rezept schreiben“ eine
  leere Seite für ein Familienrezept oder etwas, das du auswendig kochst. Tipp Titel, Zutaten
  und Schritte ein; es wird bewertet wie jedes andere Rezept. Das geht auch ohne Fotos auslesen. <!-- spot:/import -->
- **Datenschutz**: Unter „Einstellungen“ → „Hilfe und Rundgänge“ erklärt eine kurze Seite,
  was die App speichert, was in deinem Browser bleibt, wohin Daten gehen (etwa beim Import
  an Claude) und wie du sie löschst. Keine Werbung, kein Tracking. <!-- spot:/privacy -->
- **Timer auf dem Sperrbildschirm**: Im Kochmodus zeigt jeder laufende Timer jetzt einen
  Ring, der mit der Zeit kleiner wird und sich am Ende mit einem Haken schließt. Auf dem
  iPhone richtest du unter „Timer auf dem Sperrbildschirm“ (in „Hilfe und Rundgänge“ oder
  neben einem laufenden Timer) einmal einen Kurzbefehl ein; danach starten Timer in der
  Uhr-App und erscheinen auf dem Sperrbildschirm. <!-- spot:/guide/timer -->
- **Rezept drucken**: Auf der Rezeptseite gibt „Drucken oder als PDF“ eine ruhige Seite
  ohne Knöpfe: die Bewertung mit ihren Gründen als nummerierte Hinweise, die Zutaten mit dem
  Ersatz für „Heute für“, die Schritte und woher das Rezept stammt. Auf dem Handy wählst du
  im Druckdialog „Als PDF sichern“. <!-- spot:/recipe/* recipe-more -->
- **Kurzbefehle am App-Symbol**: Hast du DAOlicious auf Android oder dem Computer installiert,
  öffnet langes Drücken (oder Rechtsklick) auf das Symbol direkt die Einkaufsliste, den Wochenplan oder den Rezept-Import. <!-- spot:/ -->
- **Woche füllen**: Im Wochenplan plant „Woche füllen“ für jeden freien Abend ein grünes
  Rezept, passend für alle unter „Heute für“. Hauptgerichte kommen zuerst, und nichts aus
  dieser oder der letzten Woche kommt wieder. Was du nicht willst, entfernst du mit dem x. <!-- spot:/week plan-fill -->
- **Das passt stattdessen**: Ein rotes oder gelbes Rezept schlägt jetzt bis zu drei Rezepte
  derselben Kategorie vor, die allen unter „Heute für“ passen. Rot ist so keine Sackgasse mehr. <!-- spot:/recipe/* -->
- **Vertragen? in der Liste**: In der Rezeptliste siehst du bei jedem Rezept, wer von
  „Heute für“ es vertragen hat (Name mit Häkchen) und wer nicht (mit Kreuz). Im Filter
  zeigt „Von allen vertragen“ nur noch Rezepte, die alle am Tisch schon gegessen und
  vertragen haben. <!-- spot:/recipes -->
- **Mengen für deinen Tisch**: Rezeptseite und Einkaufsliste rechnen die Mengen jetzt für
  alle unter „Heute für“ um, Gäste inklusive: Die zählst du mit + und − dazu, ganz ohne
  Person. Steht im Rezept keine Portionenzahl, gibst du sie einmal auf der Rezeptseite an.
  Personen außerhalb des Haushalts warten jetzt unter „Weitere“. <!-- tour:heute-fuer -->
- **Geschmack in der Liste**: In der Rezeptliste steht unter einem Rezept leise, wer am
  Tisch etwas darin nicht mag („Robin mag Oliven nicht“). Der neue Filter „Schmeckt allen“
  zeigt nur Rezepte ohne solche Zutaten. Die Ampel bleibt gleich. <!-- spot:/recipes -->
- **Märkte auf der Karte**: Unter „Einkaufsliste“ → „Märkte wählen“ zeigt eine Karte die
  Märkte. Verschiebe sie irgendwohin, tippe auf „In diesem Bereich suchen“ und markiere einen
  Markt direkt an seiner Nadel. Auch Kaufland, Penny, Netto, Norma, Globus, Manor, Landi und
  weitere Ketten werden gefunden. <!-- spot:/shopping/markets -->
- **Kochmodus**: Auf der Rezeptseite zeigt „Schritt für Schritt kochen“ einen Schritt pro
  Bildschirm in großer Schrift, mit den Zutaten des Schritts und ihrem Ersatz. Tippe auf
  eine Zeit wie „10 Minuten“, um einen Timer zu starten; der Bildschirm bleibt beim Kochen
  an, auch offline. <!-- spot:/recipe/* -->
- **Entwicklung**: Unter „Einstellungen“ → „Hilfe und Rundgänge“ siehst du auf einen Blick,
  welche Funktionen geplant sind, gerade gebaut werden und schon live sind, mit einem
  Hinweis, wo etwas auf eine Entscheidung wartet. <!-- spot:/roadmap -->
- **Anmelden mit Passkey**: Jede Person meldet sich jetzt mit dem eigenen Passkey an
  (Face ID, Fingerabdruck oder Geräte-PIN) statt mit dem gemeinsamen Passwort. Unter
  „Einstellungen“ → „Zugang“ richtest du dein Konto ein, lädst andere per Link ein und
  fügst weitere Geräte hinzu. Dort sagst du auch, welche Person du bist, damit „Heute
  für“ bei dir beginnt, und erstellst dein eigenes Token für die Browser-Erweiterung. Das
  gemeinsame Passwort gibt es nicht mehr. Die Einkaufsliste zeigt, wer was hinzugefügt hat.
  Wer neu dabei ist, landet direkt bei den eigenen Einstellungen zu Unverträglichkeiten. <!-- spot:/profile -->
- **Rezept teilen**: Auf der Rezeptseite schickt der Teilen-Knopf neben dem Herz das Rezept
  als Text an WhatsApp, Nachrichten oder Notizen oder kopiert es. Bei den Zutaten steht der
  Ersatz für die Leute, für die du kochst, gleich dabei, oben die Ampel. <!-- spot:/recipe/* -->
- **Wochenplan**: Der neue Tab „Woche“ zeigt deine Woche Tag für Tag. Tippe bei einem Tag
  auf „+ Rezept“ oder auf einer Rezeptseite auf „In den Wochenplan“; jedes Gericht behält
  die Leute aus „Heute für“ und zeigt ihre Ampel. „Woche auf die Einkaufsliste“ legt alles
  ab heute mit einem Tipp auf die Liste, mit Ersatz und zusammengezählten Mengen. <!-- tour:woche -->
- **Teilen einrichten**: Unter „Rezept importieren“ → „Aus Instagram, TikTok & Co. teilen“
  und in „Hilfe und Rundgänge“ zeigt dir eine bebilderte Anleitung für dein Handy Schritt
  für Schritt, wie du DAOlicious auf den Home-Bildschirm holst und Rezepte aus anderen Apps
  hinschickst. Auf dem iPhone mit dem schnellen Weg über den kopierten Link und einem
  Kurzbefehl fürs Teilen-Menü. <!-- spot:/guide/share -->
- **Einkaufsliste live**: Hakt jemand im Laden etwas ab oder ergänzt die Liste, siehst du es
  auf deinem Handy sofort, ohne neu zu laden. Während du tippst, wartet die Liste kurz. <!-- spot:/shopping -->
- **Fruktose und Sorbit**: In den Einstellungen wählst du pro Person unter „Allergien und mehr“
  jetzt auch Fruktose und Sorbit. Rezepte mit Apfel, Birne, Mango, Honig, Steinobst oder
  Trockenobst zeigen es dann an, und für Honig gibt es Ahornsirup als Ersatz. <!-- spot:/profile -->
- **Vertragen?**: Unten auf der Rezeptseite hältst du nach dem Kochen pro Person fest, ob sie
  das Gericht vertragen hat, auf Wunsch mit kurzer Notiz („halbe Portion ging gut“). Die
  Antwort bleibt beim Rezept; die Ampel bleibt gleich. <!-- spot:/recipe/* -->
- **Rezepte auf Züri- und Berndeutsch**: Spricht die App Züritüütsch oder Bärndüütsch,
  stehen jetzt auch Titel, Zutaten und Zubereitung im Dialekt, mit Schweizer Begriffen wie
  Rahm oder Rüebli. „Original anzeigen“ auf der Rezeptseite zeigt den Ausgangstext. <!-- spot:/profile -->
- **Geschmack**: Unter „Einstellungen“ hältst du pro Person fest, was sie nicht mag, etwa
  Oliven oder Koriander. Die Rezeptseite zeigt dann „Robin mag Oliven nicht“ mit der Zeile
  aus dem Rezept; die Ampel bleibt gleich. <!-- spot:/profile -->
- **Offline**: Rezepte, die du schon geöffnet hast, deine Favoriten und die Einkaufsliste
  gehen jetzt auch ohne Verbindung. Im Laden hakst du ohne Empfang ab, die App gleicht ab,
  sobald du wieder online bist. <!-- spot:/ -->
- **Lieblingsmärkte**: Unter „Einkaufsliste“ → „Märkte wählen“ lädst du Migros, Coop,
  Denner, Aldi, Lidl und weitere Supermärkte in deiner Nähe und markierst deine Märkte mit
  dem Herz. Auf der Einkaufsliste stehen sie dann mit Öffnungszeiten und einem Link für
  den Weg in deiner Karten-App. <!-- spot:/shopping/markets -->
- **Ersatz im Regal**: Steht auf der Einkaufsliste ein Ersatz wie Hafermilch, zeigen
  deine Märkte, in welcher Eigenmarke du laktose- oder glutenfreie Produkte findest, etwa
  „aha!“ bei Migros oder „Free From“ bei Coop. <!-- spot:/shopping -->
- **Teilen**: Auf der Einkaufsliste öffnet das Teilen-Symbol oben rechts alles an einem Ort:
  per WhatsApp, Nachrichten oder jede andere App senden, als Text kopieren oder an Bring!. <!-- spot:/shopping shop-share -->
- **Bring!**: Auf der Einkaufsliste schickst du unter „An Bring! senden“ die offenen
  Einträge in die App Bring!, samt Ersatz statt Original. Dafür erstellt die App einen
  geheimen Link, den du jederzeit beendest. <!-- spot:/shopping shop-share -->
- **Ernährung und Allergien**: Unter „Einstellungen“ wählst du pro Person, was sie isst
  (alles, pescetarisch, vegetarisch, vegan) und was sie nicht verträgt: Gluten,
  Milcheiweiß, Ei, Nüsse und alle weiteren Hauptallergene, auch Schweinefleisch oder
  Alkohol. Ampel und Ersatzvorschläge richten sich danach. Wirkt nach dem nächsten Update. <!-- spot:/profile -->
- **Feedback**: Unter „Einstellungen“ → „Feedback“ meldest du Fehler oder Ideen direkt aus
  der App. Sie landen automatisch in der Aufgabenliste der Entwicklung. <!-- spot:/profile -->
- **Rezepte suchen**: Über der Liste findest du Rezepte nach Titel oder Zutat, schon beim
  Tippen und auch mit Tippfehlern („kartofel“ findet das Kartoffelgratin). <!-- spot:/recipes filter-sheet -->
- **Filter und Sortierung**: Unter „Filter“ zeigst du nur Rezepte bis 30 oder 60 Minuten
  oder deine Favoriten und sortierst nach Passendste, A bis Z oder Schnellste. Aktive Filter
  stehen unter der Suche und verschwinden mit einem Tipp. Jede Zeile zeigt die Gesamtzeit. <!-- spot:/recipes filter-sheet -->
- **Favoriten**: Auf der Rezeptseite markierst du ein Rezept mit dem Herz. In der Liste
  steht es dann mit Herz, und der Filter „Favoriten“ zeigt nur diese. <!-- spot:/recipe/* -->
- **Kategorien**: Beim Import schlägt die App Kategorien wie Suppe, Hauptgericht oder
  Dessert vor. Auf der Rezeptseite änderst du sie und fügst eigene hinzu. Ein Tipp auf eine
  Kategorie zeigt alle Rezepte darin; unter „Filter“ wählst du sie auch und sortierst nach
  „Neueste zuerst“. <!-- spot:/recipes -->
- **Eigene Notiz**: Unter der Zubereitung hältst du fest, was du geändert hast oder beim
  nächsten Mal anders machst. Die Suche findet auch Wörter aus der Notiz. <!-- spot:/recipe/* -->
- **Eigene Fotos und Videos**: Auf der Rezeptseite fügst du unter „Fotos und Videos“ eigene
  Fotos hinzu; die App verkleinert sie vor dem Hochladen. Videos von YouTube oder Vimeo
  spielen direkt im Rezept, erst wenn du tippst; andere Links öffnen sich. <!-- spot:/recipe/* -->
- **Rezepte löschen**: Ganz unten auf der Rezeptseite löschst du ein Rezept. Gleich danach
  holst du es mit „Rückgängig“ zurück, und auf der Rezeptseite geht das noch sieben Tage. <!-- spot:/recipe/* -->
- **Rezepte bearbeiten**: Unten auf der Rezeptseite änderst du unter „Bearbeiten“ Titel,
  Zutaten, Schritte und Zeiten. Danach wird das Rezept neu bewertet; „Neu bewerten“ von der
  Quelle überschreibt deine Änderungen nicht mehr. <!-- spot:/recipe/* -->
- **Nach Ernährung filtern**: Unter „Filter“ → „Ernährung“ zeigst du nur pescetarische,
  vegetarische oder vegane Rezepte, so wie sie geschrieben sind. <!-- spot:/recipes filter-sheet -->
- **Rezepte aus Foto, PDF oder Text**: Unter „Importieren“ → „Foto oder PDF“
  fotografierst du ein Kochbuch, einen Zettel oder eine Handschrift; die App liest das
  Rezept aus. Du prüfst und korrigierst Titel, Zutaten und Schritte, dann wird es bewertet. <!-- spot:/import -->
- **Von Instagram und TikTok**: Einen Link zu einem Post oder dessen Beschreibung unter
  „Text einfügen“ macht die App zum Rezept, mit derselben Prüfseite. <!-- spot:/import -->
- **Teilen an DAOlicious**: Auf Android erscheint die installierte App beim Teilen als
  Ziel. Für das iPhone steht unter „Importieren“, wie ein Kurzbefehl dasselbe tut. <!-- spot:/guide/share -->
- **Rezepte auf Englisch und Spanisch**: Titel, Zutaten und Zubereitung erscheinen in
  deiner Sprache, ebenso Zutaten- und Ersatznamen bei „Warum diese Bewertung?“ und auf der
  Einkaufsliste. Auf der Rezeptseite zeigt „Original anzeigen“ das deutsche Rezept.
  In Schweizer Hochdeutsch und Dialekt heisst es Rahm statt Sahne. Neue Rezepte werden
  beim Import übersetzt, bestehende mit dem nächsten Update. <!-- spot:/profile -->
- **Rezepte von fast jeder Seite**: Unter „Importieren“ nimmt die App jetzt Links von
  Chefkoch und den meisten anderen Rezeptseiten an. Findet sie auf einer Seite kein
  Rezept, sagt sie es. <!-- spot:/recipes import -->
- **Als App installieren**: Im Browser „Zum Startbildschirm hinzufügen“ legt DAOlicious mit
  eigenem Symbol aufs Handy und öffnet es ohne Browserleiste. <!-- spot:/ -->
- **Neuigkeiten**: Nach einem Update zeigt die Rezeptliste kurz, was neu ist; unter
  „Einstellungen“ → „Neuigkeiten“ steht alles und lässt sich der Hinweis abschalten.
  Neue Funktionen kannst du dir in einem kurzen Rundgang zeigen lassen, und beim ersten
  Besuch führt dich ein Rundgang in fünf Schritten durch die App. <!-- spot:/news -->
- **Mehrsprachig**: Die App spricht Deutsch, Englisch und Spanisch und wählt die Sprache
  deines Browsers. Unter „Einstellungen“ → „Sprache“ wählst du selbst, unter
  „Erweitert“ auch Schweizer Hochdeutsch, Züritüütsch oder Bärndüütsch. <!-- spot:/profile -->
- **Einkaufsliste**: Auf der Rezeptseite setzt „Auf die Einkaufsliste“ alle Zutaten auf die
  Liste, passend für „Heute für“. Was jemand nicht verträgt, steht gleich als Ersatz drauf
  („Laktosefreie Sahne statt Sahne, für Robin“). Unter „Einkauf“ abhaken, Eigenes
  ergänzen und die Liste als Text in Bring!, WhatsApp oder die Supermarkt-App kopieren.
  Der Text behält die Hinweise („kein Ersatz bekannt, für Luca“). Rezepte mit alter
  Bewertung zeigen auf der Liste einen Hinweis; setz sie auf der Rezeptseite neu auf die Liste.
  <!-- tour:einkauf -->
- **„Heute für“**: Über der Rezeptliste wählst du mit einem Tipp, wer heute mitisst.
  Ampel, Filter und Ersatzvorschläge richten sich nach genau diesen Personen. <!-- tour:heute-fuer -->
- **Gruppen**: „Haushalt“ und andere Gruppen legst du unter „Einstellungen“ an, eine davon als Standard.
  Die Tagesauswahl gilt bis morgen früh, danach wieder die Standardgruppe. <!-- spot:/profile -->
- **Gäste**: Besuch zum Essen? Unter „Heute für“ legst du mit „+ Gast“ in Sekunden eine weitere
  Person an, die sofort mitzählt. <!-- spot:/ guest -->
- **Dunkelmodus**: Die App folgt automatisch der Einstellung deines Handys; unter
  „Einstellungen“ kannst du Hell oder Dunkel auch fest wählen. <!-- spot:/profile -->
- **Abhaken beim Kochen**: Auf der Rezeptseite tippst du eine Zutat oder einen Schritt an,
  um sie abzuhaken; sie wird durchgestrichen, so siehst du, wo du stehst. Die Häkchen
  bleiben nur auf deinem Gerät und sind weg, sobald du das Rezept verlässt. <!-- spot:/recipe/* -->

### Verbessert
- **Eigene Einträge in der richtigen Abteilung**: Was du selbst auf die Einkaufsliste setzt, bekommt jetzt eine Abteilung. „Automatisch“ errät sie aus den Zutaten deiner Rezepte, oder du wählst eine, damit die Zeile in deinem Laufweg steht. <!-- spot:/shopping shop-add -->
- **Fairer „Was hat … nicht vertragen?“**: Auf der Seite einer Person rutscht eine Zutat, die auch in vielen vertragenen Rezepten war, jetzt weiter nach unten, und die Zeile sagt es („aber auch in 2 von 3 vertragenen“). <!-- spot:/profile -->
- Wenn kein Ersatz für alle am Tisch passt, setzt die Einkaufsliste jetzt den, der am meisten hilft, als eigene Zeile dazu („statt Sahne, für Robin“), neben das Original, das für die anderen markiert bleibt. <!-- spot:/shopping -->
- **Ruhiger Wochenplan**: Eine leere Woche zeigt jetzt eine kleine Zeichnung und den nächsten Schritt, und sind die Rezepte kurz nicht erreichbar, bleibt dein Plan mit einem ruhigen Hinweis sichtbar statt einer Fehlerseite. <!-- spot:/week plan-empty -->
- Eigene Rezepte aus Foto, Text oder deinen Notizen bekommen ihre Zeiten und Portionen jetzt schon beim Prüfen. So passen sich die Mengen an „Heute für“ an, und der Kochmodus kennt die Zeiten von Anfang an. <!-- spot:/import -->
- Unter „Einstellungen“ gehören Personen, Haushalt und Zugang jetzt zusammen: Der Haushalt steht oben, alle anderen unter „Weitere Leute“, und auf der Seite jeder Person findest du, was sie isst, den Schalter „Gehört zum Haushalt“ und ihren Zugang. Einladen kannst du direkt auf ihrer Seite, deine Passkeys und „Abmelden“ sind auf deiner eigenen. <!-- spot:/profile people-list -->
- Vegane Gratins und Aufläufe sind nicht mehr rot: Rahm oder Sahne im Ofen bekommt jetzt Hafer- oder Soja-Kochcreme als Ersatz, wie schon in Saucen. <!-- spot:/recipe/* -->
- Auf der Einkaufsliste steht der Markt vom letzten Einkauf jetzt zuerst unter den offenen und zeigt „Wieder hier einkaufen“, so beginnt der nächste Einkauf mit einem Tipp. <!-- spot:/shopping -->
- Die Rezeptliste öffnet schneller, auch mit vielen Rezepten: Sie wird einmal gelesen und bleibt bereit, bis sich etwas ändert. <!-- spot:/recipes filter-sheet -->
- **Worauf du beim Einkaufen achtest**: Viele Ersatzzutaten haben jetzt einen kurzen Einkaufstipp, zum Beispiel „in der Dose, mindestens 15 % Fett“ bei Kokosmilch. Du siehst ihn auf der Einkaufsliste unter der getauschten Zutat und auf der Rezeptseite unter dem Ersatz. <!-- spot:/shopping -->
- „Woche füllen“ sorgt jetzt für Abwechslung: Es plant dieselbe Hauptzutat nicht an zwei Abenden hintereinander (kein Hähnchen nach Hähnchen), solange andere grüne Rezepte frei sind. <!-- spot:/week plan-fill -->
- Abgehakte Zutaten nimmst du jetzt zwischen Rezeptseite und Kochmodus mit, und im Kochmodus hakst du sie auch in jedem Schritt unter „Dafür brauchst du“ ab. <!-- spot:/recipe/* ingredients -->
- „Verträgt trotzdem“ und „Verträgt nicht“ in den Einstellungen einer Person sind jetzt Chips wie bei „Mag nicht“: Zutat tippen oder einen Vorschlag aus den Rezepten wählen, ein Tipp auf den Chip entfernt ihn. <!-- spot:/profile -->
- „Mag nicht“ versteht jetzt auch Wörter auf Englisch oder Spanisch: „garlic“ oder „aceitunas“ finden die Zutat, wenn das Rezept in dieser Sprache angezeigt wird. <!-- spot:/profile -->
- „Einstellungen“ ist jetzt eine kurze Übersicht: Jede Person und jede Gruppe öffnet sich auf einer eigenen Seite, die Seite scrollt nicht mehr endlos. <!-- spot:/profile -->
- Hilfe, Rundgänge, Neuigkeiten und Feedback findest du jetzt oben rechts beim Fragezeichen statt in den Einstellungen. <!-- spot:/help -->
- „Mag nicht“ gibst du jetzt als Chips ein: Zutat tippen, einen Vorschlag aus den Rezepten wählen oder Enter drücken; ein Tipp auf den Chip entfernt ihn. <!-- spot:/profile -->
- Auf der Einkaufsliste fügst du jetzt auch ohne Verbindung Einträge hinzu: Sie warten auf deinem Handy, markiert mit „Ohne Verbindung hinzugefügt“, und landen auf der Liste, sobald du wieder online bist. <!-- spot:/shopping -->
- Mit sehr großer Schrift (bis 200 % auf dem Handy) rutschen Seiten nicht mehr seitlich weg:
  Knöpfe, Schalter und die Reiter in „Einstellungen“ und „Entwicklung“ brechen um. Im dunklen
  Modus ist der Kartenhinweis unter „Märkte“ wieder lesbar, und Screenreader lesen die Einträge
  der Entwicklungsseite so vor, wie sie dastehen.
- Während die App aktualisiert wird, gehen deine Klicks nicht mehr verloren: Links und Knöpfe warten kurz und kommen dann durch, und eine feine Linie oben zeigt, dass etwas unterwegs ist. Updates warten außerdem auf eine Pause in deiner Nutzung.
- Im Kochmodus werden lange Schritte in kurze Teile mit ein, zwei Sätzen aufgeteilt, jeder
  auf einem eigenen Bildschirm („Schritt 4 von 4 · Teil 2 von 3“). Bemerkungen wie
  „Anmerkung: ergibt 12 Stücke“ stehen als kleine Notiz unter dem Schritt.
- Ein Gast ist jetzt einfach ein Gast: „Gast hinzufügen“ unter „Heute für“ zählt ihn für
  die Mengen. Hat er eine Unverträglichkeit, eine Allergie oder isst er zum Beispiel
  vegetarisch, gibst du das im selben Fenster an; der Name ist freiwillig.
- Die App öffnet nach einer Pause schneller: Statt neu zu starten, wacht sie dort auf, wo sie eingeschlafen ist, und die Prüfung auf veraltete Bewertungen nach einem Update wartet eine Minute und lässt deinen Klicks den Vortritt.
- Auf der Seite „Entwicklung“ zeigt „Geplant“ jetzt alle Ideen: die besten acht offen, den Rest hinter „weitere Ideen“.
- Unter „Einstellungen“ → „Hilfe und Rundgänge“ zeigt die letzte Zeile, welche Version der
  App läuft, und führt zu „Neuigkeiten“.
- Nach einem Update führt dich „Zeigen“ im Hinweis auf der Rezeptliste direkt durch die
  neuen Funktionen; „Alle Neuigkeiten“ ist im Hinweis und in jedem Schritt einen Tipp entfernt.
- Auf großen Bildschirmen nutzt die Rezeptliste die Breite und zeigt mehr Rezepte nebeneinander.
- Eingeklappte Bereiche gleiten auf und zu, Chips und Symbol-Buttons geben beim Antippen
  leicht nach. Mit „Bewegung reduzieren“ bewegt sich nichts.
- Bewertungen ziehen bei jedem Update von selbst nach, deshalb gibt es „Alle neu bewerten“
  nicht mehr. „Neu bewerten“ lädt ein einzelnes Rezept frisch von seiner Quelle und steht
  unauffällig neben „Original“.
- Auf der Rezeptseite steht die Gesamtzeit nur noch einmal, oben. Die Zeile „Bewertet für“
  auf Rezeptseite und Liste ist weg: Die „Heute für“-Chips direkt darunter zeigen es schon.
- Im Kochmodus fragt der letzte Schritt „Vertragen?“ für alle unter „Heute für“, die noch
  nicht geantwortet haben: einmal Ja oder Nein antippen, und du landest mit der Antwort auf
  der Rezeptseite.
- Im Kochmodus öffnet sich ein Timer jetzt groß, wenn er startet oder wenn du ihn antippst:
  ein großer Ring mit der Zeit in der Mitte, lesbar quer durch die Küche, +1 Minute und
  deine anderen Timer darunter. In der letzten Minute wird er warm, am Ende schließt er sich
  mit einem Haken und ein wenig Dampf.
- Leere Seiten und Fehlermeldungen zeigen eine kleine Zeichnung (Topf, Schüssel, Korb,
  Karte), und Abhaken oder ein Schalter landet jetzt mit einem sanften kleinen Federn.
- Beim ersten Besuch zeigen Rezeptliste und Rezeptseite einmal, dass „Passt“ laut Liste
  verträglich heißt und du deine Grenze selbst testest. „Verstanden“ blendet es für immer
  aus; es bleibt unter „So bewerten wir“ neben der Ampel.
- Unter „Neuigkeiten“ stehen Neuerungen mit Rundgang jetzt zuoberst, „Zeigen“ ist also gleich oben.
- Auf der Einkaufsliste reicht für „In Bring! öffnen“ jetzt ein Tipp; den geheimen Link
  erstellt die App unterwegs.
- Nach einem Update bewertet die App gespeicherte Rezepte von selbst neu, wenn sich
  Wissen oder Regeln geändert haben. Du musst dafür nichts mehr antippen.
- Auf der Rezeptseite ist „Auf die Einkaufsliste“ bei nicht passenden (roten) Rezepten
  kein Hauptknopf mehr, sondern ein ruhiger Knopf: Er bleibt da, lädt aber nicht zum Kochen ein.
- Auf der Rezeptseite steht im Ampel-Kasten pro heikler Zutat nur noch eine Zeile:
  warum sie heikel ist und was du tun kannst (Ersatz, weglassen oder kein Ersatz).
- In der Zutatenliste sind heikle Zutaten markiert, mit Ersatz oder Hinweis direkt darunter.
- In den Einstellungen ist „Gruppe hinzufügen“ wie „Person hinzufügen“ eingeklappt, bis du es brauchst.
- Ersatzvorschläge gelten nur noch für das, was sie wirklich lösen: laktosefreie
  Crème fraîche hilft bei Laktose, aber nicht bei Histamin. Wirkt nach dem nächsten Update.
- Milchprodukte werden auch in zusammengesetzten Namen erkannt (Magerquark,
  Butterschmalz, Kaffeesahne), ebenso Zeilen wie „2 TL, gestr. Hühnerbrühepulver“
  oder „0,7 Liter Rotwein“. Wirkt nach dem nächsten Update.
- Histamin wird auch in zusammengesetzten Zutaten erkannt: Gemüsebrühe, Kirschtomaten,
  Trockenhefe, Rotwein und andere alkoholische Zutaten. Wirkt nach dem nächsten Update.
- Gereifte Käse (Parmesan, Gouda, Feta, Camembert …), Tomatenmark, Erdnussbutter und
  Pflanzendrinks (Sojadrink, Haferdrink) bekommen jetzt ihre Histamin-Einstufung laut Liste.
  Bei Rotwein schlägt die App Traubensaft vor. Wirkt nach dem nächsten Update.
- Rezepte importierst du jetzt mit dem „+“ oben in der Rezeptliste. Die Navigation zeigt
  nur noch Orte (Rezepte, Einkauf, Einstellungen) und bleibt auf Rezept- und Importseite aktiv.
- Neues Aussehen wie eine Handy-App: Navigation unten, grosse Titel, ruhige Listen
  mit Rezeptbild und Ampel direkt unter dem Titel.
- Die Ampel spricht Klartext („Passt“, „Mit Anpassung“, „Passt nicht“) und
  zeigt auf der Rezeptseite sofort, welche Zutat du wodurch ersetzt oder woran es scheitert.
- Die Rezeptliste zeigt standardmässig nur Passendes; „Alle“ ist einen Tipp entfernt.
- Verständlichere leere Zustände und Fehlermeldungen mit nächstem Schritt.
- Auf Tablet und Desktop nutzt die App die Breite: Rezepte als Foto-Raster, die
  Rezeptseite zweispaltig mit mitlaufender Zutatenliste.
- Einstellungen aufgeräumt: Pro Person schaltest du „Histaminintoleranz“ und
  „Laktoseintoleranz“ ein; Feineinstellungen erscheinen eingerückt nur, wenn sie zählen,
  und „Person hinzufügen“ ist eingeklappt. Alle Texte der App sind kürzer und einheitlich.
- Der Hinweis zur Bewertung steht nicht mehr unten auf jeder Seite, sondern unter
  „Einstellungen → So bewerten wir“, verlinkt auf jeder Rezeptseite.
- Die Ampel heisst jetzt „Passt“, „Mit Anpassung“ und „Passt nicht“. Das gilt auch für
  vegetarische oder vegane Ernährung, bei der „verträglich“ falsch klang.
- Für Fleisch, Geflügel und Wurst gibt es jetzt Ersatzvorschläge: fester Tofu,
  Kichererbsen, Sojaschnetzel, Seitan oder vegetarische Würstchen. Trägt die Zutat das
  Gericht nicht, reicht Weglassen; bei Fisch sagt die App weiterhin offen, dass das Rezept
  nicht passt. Wirkt nach dem nächsten Update.

### Behoben
- Wochenplan: Der Link „Zu dieser Woche“ ist jetzt unterstrichen und so auch ohne Farbe erkennbar.
- Das Tagebuch und sein Bericht fürs Arztgespräch bleiben offen, wenn die Rezepte kurz nicht lesbar sind: Deine Einträge bleiben, eine Mahlzeit wird als Text eingetragen, und ein ruhiger Hinweis sagt, was fehlt.
- Wochenplan: Vergangene Tage treten jetzt farblich zurück statt zu verblassen, ihr Text bleibt gut lesbar.
- Screenreader lesen den Knopf „Hier einkaufen“ auf der Einkaufsliste jetzt mit denselben Worten vor, die du siehst, gefolgt vom Namen des Markts.
- Die Karte „Neu“ bietet kein vages „Ansehen“ mehr, das nur die Neuigkeiten öffnet: „Zeigen“ führt durch das Neue, „Alle Neuigkeiten“ steht nur noch da, wenn es bloß eine Fehlerbehebung zu lesen gibt.
- „Zeigen“ im Hinweis auf Neues führt jetzt immer durch die neuen Funktionen, einen
  Schritt pro Neuerung, statt nur die Neuigkeiten zu öffnen.
- Im Fenster „Wer isst heute mit?“ schließen + und − (und die anderen Tipps darin) das
  Fenster nicht mehr.
- Schließt du während eines Rundgangs die „Neu“-Karte, beginnt der Rundgang nicht mehr von
  vorn, und Neuladen der Seite beendet einen Rundgang leise, statt ihn zurückzuholen.
- Die Einkaufsliste nennt jetzt denselben Ersatz wie die Rezeptseite: einen, der für alle
  unter „Heute für“ passt. Laktosefreier Rahm landet nicht mehr für jemanden mit
  Milchallergie auf der Liste, und der Hinweis „für …“ nennt nur, wem der Ersatz wirklich hilft.
- Rundgänge laufen weiter, wenn du tust, was ein Schritt sagt: Ein Tipp auf einen „Heute
  für“-Chip startet den Rundgang nicht mehr von vorn. Und nach dem ersten Rundgang aus den
  Einstellungen zeigt die Rezeptliste nach dem nächsten Update wieder, was neu ist.
- Fisch wird jetzt als Fisch bewertet: Ein Lachs- oder Kabeljaufilet zählt nicht mehr als
  Fleischfilet. Thunfisch, Makrele und Hering bleiben histaminreich, egal welches Stück,
  geräucherter, gesalzener und eingelegter Fisch (Räucherlachs, Matjes, Rollmops, Sardellen)
  zählt als histaminreich, und frischer Fisch ohne eigenen Eintrag als „hängt von der
  Frische ab“.
- Der geteilte Link, der die Einkaufsliste in Bring! öffnet, übersteht jetzt auch das
  Wiederherstellen aus der täglichen Sicherung und funktioniert für alle weiter.
- Vegan bleibt vegan: War „Käse mit tierischem Lab ist ok“ von einer früheren vegetarischen
  Einstellung noch an, gelten Rezepte mit tierischem Lab nicht mehr als passend.
- Unter „Einkaufsliste“ → „Märkte wählen“ klappt „Märkte in der Nähe laden“ wieder: Ist
  der Kartendienst überlastet, fragt die App andere Server statt aufzugeben.
- Auf der Rezeptseite zeigt die Bewertung pro Person wieder die richtige Farbe des Punkts.
- Mehr Schutz für das Passwort: Nach zehn falschen Versuchen in 15 Minuten nimmt die
  App von diesem Gerät eine Viertelstunde lang keine weiteren an (auch die Extension).
- Ein Tipp auf „Heute für“ lädt die Seite nicht mehr sichtbar neu.
- Schalter haben wieder einen sichtbaren Knopf und sind klar als An/Aus erkennbar.
- Kein Flackern mehr: Speichern, „Heute für“, Neu bewerten und Import laden die Seite
  nicht mehr neu, die Scrollposition bleibt, und die Importanzeige aktualisiert sich ruhig.
  „Gespeichert.“ erscheint als kurzer Hinweis unten.

## 2026.12.06

### Neu
- **Online**: Die App läuft online unter daolicious.fly.dev und ist per Passwort geschützt.
- **Personen**: Jede Person hat ein eigenes Profil mit ihren Unverträglichkeiten. Oben in der App
  wählst du, für wen die Ampel gilt; „Alle zusammen“ zeigt das strengste Urteil.
- **Import im Hintergrund**: Rezepte laden im Hintergrund, mit Fortschrittsanzeige.
- **Verwendung zählt**: Die Bewertung berücksichtigt, wie eine Zutat verwendet wird (z. B. Butter zum
  Anbraten statt im Teig).
- **Erweiterung online**: Die Chefkoch-Erweiterung spricht direkt mit der Online-App.

### Verbessert
- Grenzfälle, ob eine Zutat ein Gericht trägt, werden beim Import genauer entschieden.

## 2026.06.29

### Neu
- **Bild und Zeiten**: Die Rezeptseite zeigt das Rezeptbild und die Zubereitungszeiten (inkl. Ruhezeit).
- **Laktosefreier Ersatz**: Ersatzvorschläge für alle Frischmilchprodukte.
- **Safari**: Die Browser-Erweiterung läuft auch in Safari.

### Behoben
- Doppelte Mengenangaben bei Zutaten.
- Saure Sahne wird als laktosehaltig erkannt.

## 2026.06.15

### Neu
- **Browser-Erweiterung**: Sie zeigt die Ampel direkt auf chefkoch.de.
- **Zubereitung**: Die Rezeptseite zeigt die Zubereitungsschritte.
