# What's new in DAOlicious (German)

<!-- German user changelog shown on the app's "News" page. Source of versions and entry keys;
     CHANGELOG.md (English) and es.md follow it entry by entry (CI checks it). No "Technical" group here:
     purely technical changes are listed under "Technical" in CHANGELOG.md only.
     New entries go into changelog.d/ (one file per change, ADR 0023), not here. -->

## 2026.12.07

### Neu
- **Einrichten beim ersten Besuch**: Beim ersten Start fragt die Rezeptliste nach deinem
  Namen und danach, was du nicht verträgst. So passt die Ampel sofort zu dir. Erst danach
  kommt der Rundgang. <!-- spot:/profile -->
- **Märkte offen jetzt**: Märkte zeigen jetzt „Offen bis 20:00“, „Schließt in 20 Min.“
  oder „Geschlossen, öffnet morgen 08:00“ statt nur der rohen Öffnungszeiten, die darunter
  stehen bleiben. Für früher geladene Märkte tippst du einmal auf „Märkte in der Nähe laden“. <!-- spot:/einkauf/maerkte -->
- **Akzentfarbe**: Unter „Einstellungen“ → „Darstellung“ wählst du neben Hell und Dunkel
  die Akzentfarbe der App: Salbei (das bekannte Grün), Heidelbeere, Pflaume oder Rote Bete.
  Die Ampel behält ihre Farben. <!-- spot:/profile -->
- **Notizen pro Markt**: Unter „Märkte“ hat jeder deiner Märkte jetzt Notizen für den ganzen
  Haushalt („laktosefreier Rahm: Kühlregal hinten links“), mit Name und Datum.
  Sie stehen auch auf der Einkaufsliste beim Markt. <!-- spot:/einkauf/maerkte -->
- **Eigenes Rezept schreiben**: Unter „Rezept importieren“ öffnet „Eigenes Rezept schreiben“ eine
  leere Seite für ein Familienrezept oder etwas, das du auswendig kochst. Tipp Titel, Zutaten
  und Schritte ein; es wird bewertet wie jedes andere Rezept. Das geht auch ohne Fotos auslesen. <!-- spot:/import -->
- **Datenschutz**: Unter „Einstellungen“ → „Hilfe und Rundgänge“ erklärt eine kurze Seite,
  was die App speichert, was in deinem Browser bleibt, wohin Daten gehen (etwa beim Import
  an Claude) und wie du sie löschst. Keine Werbung, kein Tracking. <!-- spot:/datenschutz -->
- **Timer auf dem Sperrbildschirm**: Im Kochmodus zeigt jeder laufende Timer jetzt einen
  Ring, der mit der Zeit kleiner wird und sich am Ende mit einem Haken schließt. Auf dem
  iPhone richtest du unter „Timer auf dem Sperrbildschirm“ (in „Hilfe und Rundgänge“ oder
  neben einem laufenden Timer) einmal einen Kurzbefehl ein; danach starten Timer in der
  Uhr-App und erscheinen auf dem Sperrbildschirm. <!-- spot:/anleitung/timer -->
- **Rezept drucken**: Auf der Rezeptseite gibt „Drucken oder als PDF“ eine ruhige Seite
  ohne Knöpfe: die Bewertung mit ihren Gründen als nummerierte Hinweise, die Zutaten mit dem
  Ersatz für „Heute für“, die Schritte und woher das Rezept stammt. Auf dem Handy wählst du
  im Druckdialog „Als PDF sichern“. <!-- spot:/recipe/* recipe-more -->
- **Kurzbefehle am App-Symbol**: Hast du DAOlicious auf Android oder dem Computer installiert,
  öffnet langes Drücken (oder Rechtsklick) auf das Symbol direkt die Einkaufsliste, den Wochenplan oder den Rezept-Import. <!-- spot:/ -->
- **Woche füllen**: Im Wochenplan plant „Woche füllen“ für jeden freien Abend ein grünes
  Rezept, passend für alle unter „Heute für“. Hauptgerichte kommen zuerst, und nichts aus
  dieser oder der letzten Woche kommt wieder. Was du nicht willst, entfernst du mit dem x. <!-- spot:/woche plan-fill -->
- **Das passt stattdessen**: Ein rotes oder gelbes Rezept schlägt jetzt bis zu drei Rezepte
  derselben Kategorie vor, die allen unter „Heute für“ passen. Rot ist so keine Sackgasse mehr. <!-- spot:/recipe/* -->
- **Vertragen? in der Liste**: In der Rezeptliste siehst du bei jedem Rezept, wer von
  „Heute für“ es vertragen hat (Name mit Häkchen) und wer nicht (mit Kreuz). Im Filter
  zeigt „Von allen vertragen“ nur noch Rezepte, die alle am Tisch schon gegessen und
  vertragen haben. <!-- spot:/ -->
- **Mengen für deinen Tisch**: Rezeptseite und Einkaufsliste rechnen die Mengen jetzt für
  alle unter „Heute für“ um, Gäste inklusive: Die zählst du mit + und − dazu, ganz ohne
  Person. Steht im Rezept keine Portionenzahl, gibst du sie einmal auf der Rezeptseite an.
  Personen außerhalb des Haushalts warten jetzt unter „Weitere“. <!-- tour:heute-fuer -->
- **Geschmack in der Liste**: In der Rezeptliste steht unter einem Rezept leise, wer am
  Tisch etwas darin nicht mag („Robin mag Oliven nicht“). Der neue Filter „Schmeckt allen“
  zeigt nur Rezepte ohne solche Zutaten. Die Ampel bleibt gleich. <!-- spot:/ -->
- **Märkte auf der Karte**: Unter „Einkaufsliste“ → „Märkte wählen“ zeigt eine Karte die
  Märkte. Verschiebe sie irgendwohin, tippe auf „In diesem Bereich suchen“ und markiere einen
  Markt direkt an seiner Nadel. Auch Kaufland, Penny, Netto, Norma, Globus, Manor, Landi und
  weitere Ketten werden gefunden. <!-- spot:/einkauf/maerkte -->
- **Kochmodus**: Auf der Rezeptseite zeigt „Schritt für Schritt kochen“ einen Schritt pro
  Bildschirm in großer Schrift, mit den Zutaten des Schritts und ihrem Ersatz. Tippe auf
  eine Zeit wie „10 Minuten“, um einen Timer zu starten; der Bildschirm bleibt beim Kochen
  an, auch offline. <!-- spot:/recipe/* -->
- **Entwicklung**: Unter „Einstellungen“ → „Hilfe und Rundgänge“ siehst du auf einen Blick,
  welche Funktionen geplant sind, gerade gebaut werden und schon live sind, mit einem
  Hinweis, wo etwas auf eine Entscheidung wartet. <!-- spot:/entwicklung -->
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
  Kurzbefehl fürs Teilen-Menü. <!-- spot:/anleitung/teilen -->
- **Einkaufsliste live**: Hakt jemand im Laden etwas ab oder ergänzt die Liste, siehst du es
  auf deinem Handy sofort, ohne neu zu laden. Während du tippst, wartet die Liste kurz. <!-- spot:/einkauf -->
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
  den Weg in deiner Karten-App. <!-- spot:/einkauf/maerkte -->
- **Ersatz im Regal**: Steht auf der Einkaufsliste ein Ersatz wie Hafermilch, zeigen
  deine Märkte, in welcher Eigenmarke du laktose- oder glutenfreie Produkte findest, etwa
  „aha!“ bei Migros oder „Free From“ bei Coop. <!-- spot:/einkauf -->
- **Teilen**: Auf der Einkaufsliste öffnet das Teilen-Symbol oben rechts alles an einem Ort:
  per WhatsApp, Nachrichten oder jede andere App senden, als Text kopieren oder an Bring!. <!-- spot:/einkauf shop-share -->
- **Bring!**: Auf der Einkaufsliste schickst du unter „An Bring! senden“ die offenen
  Einträge in die App Bring!, samt Ersatz statt Original. Dafür erstellt die App einen
  geheimen Link, den du jederzeit beendest. <!-- spot:/einkauf shop-share -->
- **Ernährung und Allergien**: Unter „Einstellungen“ wählst du pro Person, was sie isst
  (alles, pescetarisch, vegetarisch, vegan) und was sie nicht verträgt: Gluten,
  Milcheiweiß, Ei, Nüsse und alle weiteren Hauptallergene, auch Schweinefleisch oder
  Alkohol. Ampel und Ersatzvorschläge richten sich danach. Wirkt nach dem nächsten Update. <!-- spot:/profile -->
- **Feedback**: Unter „Einstellungen“ → „Feedback“ meldest du Fehler oder Ideen direkt aus
  der App. Sie landen automatisch in der Aufgabenliste der Entwicklung. <!-- spot:/profile -->
- **Rezepte suchen**: Über der Liste findest du Rezepte nach Titel oder Zutat, schon beim
  Tippen und auch mit Tippfehlern („kartofel“ findet das Kartoffelgratin). <!-- spot:/ filter -->
- **Filter und Sortierung**: Unter „Filter“ zeigst du nur Rezepte bis 30 oder 60 Minuten
  oder deine Favoriten und sortierst nach Passendste, A bis Z oder Schnellste. Aktive Filter
  stehen unter der Suche und verschwinden mit einem Tipp. Jede Zeile zeigt die Gesamtzeit. <!-- spot:/ filter -->
- **Favoriten**: Auf der Rezeptseite markierst du ein Rezept mit dem Herz. In der Liste
  steht es dann mit Herz, und der Filter „Favoriten“ zeigt nur diese. <!-- spot:/recipe/* -->
- **Kategorien**: Beim Import schlägt die App Kategorien wie Suppe, Hauptgericht oder
  Dessert vor. Auf der Rezeptseite änderst du sie und fügst eigene hinzu. Ein Tipp auf eine
  Kategorie zeigt alle Rezepte darin; unter „Filter“ wählst du sie auch und sortierst nach
  „Neueste zuerst“. <!-- spot:/ -->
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
  vegetarische oder vegane Rezepte, so wie sie geschrieben sind. <!-- spot:/ filter -->
- **Rezepte aus Foto, PDF oder Text**: Unter „Importieren“ → „Foto oder PDF“
  fotografierst du ein Kochbuch, einen Zettel oder eine Handschrift; die App liest das
  Rezept aus. Du prüfst und korrigierst Titel, Zutaten und Schritte, dann wird es bewertet. <!-- spot:/import -->
- **Von Instagram und TikTok**: Einen Link zu einem Post oder dessen Beschreibung unter
  „Text einfügen“ macht die App zum Rezept, mit derselben Prüfseite. <!-- spot:/import -->
- **Teilen an DAOlicious**: Auf Android erscheint die installierte App beim Teilen als
  Ziel. Für das iPhone steht unter „Importieren“, wie ein Kurzbefehl dasselbe tut. <!-- spot:/anleitung/teilen -->
- **Rezepte auf Englisch und Spanisch**: Titel, Zutaten und Zubereitung erscheinen in
  deiner Sprache, ebenso Zutaten- und Ersatznamen bei „Warum diese Bewertung?“ und auf der
  Einkaufsliste. Auf der Rezeptseite zeigt „Original anzeigen“ das deutsche Rezept.
  In Schweizer Hochdeutsch und Dialekt heisst es Rahm statt Sahne. Neue Rezepte werden
  beim Import übersetzt, bestehende mit dem nächsten Update. <!-- spot:/profile -->
- **Rezepte von fast jeder Seite**: Unter „Importieren“ nimmt die App jetzt Links von
  Chefkoch und den meisten anderen Rezeptseiten an. Findet sie auf einer Seite kein
  Rezept, sagt sie es. <!-- spot:/ import -->
- **Als App installieren**: Im Browser „Zum Startbildschirm hinzufügen“ legt DAOlicious mit
  eigenem Symbol aufs Handy und öffnet es ohne Browserleiste. <!-- spot:/ -->
- **Neuigkeiten**: Nach einem Update zeigt die Rezeptliste kurz, was neu ist; unter
  „Einstellungen“ → „Neuigkeiten“ steht alles und lässt sich der Hinweis abschalten.
  Neue Funktionen kannst du dir in einem kurzen Rundgang zeigen lassen, und beim ersten
  Besuch führt dich ein Rundgang in fünf Schritten durch die App. <!-- spot:/neuigkeiten -->
- **Mehrsprachig**: Die App spricht Deutsch, Englisch und Spanisch und wählt die Sprache
  deines Browsers. Unter „Einstellungen“ → „Sprache“ wählst du selbst, unter
  „Erweitert“ auch Schweizer Hochdeutsch, Züritüütsch oder Bärndüütsch. <!-- spot:/profile -->
- **Einkaufsliste**: Auf der Rezeptseite setzt „Auf die Einkaufsliste“ alle Zutaten auf die
  Liste, passend für „Heute für“. Was jemand nicht verträgt, steht gleich als Ersatz drauf
  („Laktosefreie Sahne statt Sahne, für Robin“). Unter „Einkauf“ abhaken, Eigenes
  ergänzen und die Liste als Text in Bring!, WhatsApp oder die Supermarkt-App kopieren.
  Der Text behält die Hinweise („kein Ersatz bekannt, für Marvin“). Rezepte mit alter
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
