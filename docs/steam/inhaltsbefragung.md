# Steam-Inhaltsbefragung – Vorlage zum Eintragen

Zu Issue [#960](https://github.com/flubby2222/silver-and-ash/issues/960), Fahrplan in [ADR 0013](../entscheidungen/0013-steam-fahrplan-demo-und-vollspiel.md). **Stand: 2026-12-22**, Spielstand `main` 77bab83e. Alle Webseiten gelesen am **2026-12-22**.

**Dies ist keine Rechtsberatung.** Die Vorlage fasst öffentliche Seiten und den Spielstand zusammen. Alles in Steamworks trägt der Mensch selbst ein.

Die **Inhaltsbefragung** (Content Survey) ist Steams Fragebogen zum Inhalt eines Spiels. Ohne sie gehen Shopseite und Build nicht zur Prüfung. Die Kennzeichen unten: **nicht einsehbar** = nur eingeloggt sichtbar, hier wird nichts geraten; **unsicher** = keine offizielle Seite gefunden, die es klar sagt.

## 1. Was der Mensch selbst tun und entscheiden muss

**Entscheiden (vor der Lesebestätigung):**

- [ ] **Wortlaut der KI-Offenlegung** (Abschnitt 3). Er weicht an zwei Stellen vom Urteil in #960 ab, weil zwei Sätze daraus so nicht stimmen:
  - „nichts heruntergeladen“: Eine Klangdatei im Build enthält eine bearbeitete Aufnahme aus einem CC0-Paket (CC0 = gemeinfrei gestellt).
  - „keine fremden Werke als Vorlage eingespeist“: Eine KI hat fremde Fotos als Vorlage **angesehen**.
  - Zum Mitwissen bei dieser Entscheidung: Für das HUD (die Anzeige im Bild) wurden auch Bildschirmfotos fremder Spiele angesehen (Einzelheiten in Abschnitt 3).
- [ ] **Die CC0-Datei entfernen?** Vorschlag: ja, vor dem ersten eingereichten Build (eigenes Issue). `assets/audio/ambiente-katakomben.ogg` wird nach heutigem Code nicht abgespielt, aber mitgeliefert. Danach gilt Variante B.

**Selbst tun:**

- [ ] Dieses Dokument bestätigen (Lesebestätigung), erst dann wird der PR gemergt.
- [ ] Wird [#1267](https://github.com/flubby2222/silver-and-ash/issues/1267) („Mehr Blut und Gore“) umgesetzt, die Blut-Antworten neu prüfen lassen und in Steamworks nachziehen.
- [ ] In Steamworks alle drei Teile der Befragung ausfüllen und absenden, **bevor** Shopseite und Build zur Prüfung gehen. Sie muss auch zum Inhalt der Demo passen.
- [ ] **Keine USK-Einstufung eintragen**, auch keine aus IARC (Abschnitt 5).
- [ ] Nach dem Absenden prüfen, ob das Spiel (und die Demo) auf der [Prüfliste für Deutschland](https://partner.steamgames.com/healthcheck/missingratingforgermany/) (Login) als „ohne Einstufung“ steht.
- [ ] Der Prüfperson bei Steam sagen, wo das Blut zu sehen ist (Text in Abschnitt 4).
- [ ] Screenshots mit Blut **nicht** als „für alle Altersgruppen geeignet“ markieren. Steam rät bei Spielen mit solchen Inhalten zu mindestens fünf Screenshots, die für alle geeignet sind.
- [ ] Termine nach [#955](https://github.com/flubby2222/silver-and-ash/issues/955): Die Shopseite geht laut Fahrplan im **Februar 2027** zur Prüfung, die Befragung gehört also dahin. Vor dem Einreichen des Demo-Builds (bis 10.05.2027) die Antworten gegen den Build neu prüfen lassen. Steam empfiehlt, die Seite mindestens 7 Werktage vor dem Wunschtermin einzureichen.

## 2. Die Befragung

Laut [Content Survey](https://partner.steamgames.com/doc/gettingstarted/contentsurvey) hat sie drei Teile, die alle ausgefüllt sein müssen. Steam vergleicht die Antworten mit Build und Shopseite. **Die einzelnen Fragen und Ankreuzfelder stehen nicht auf den öffentlichen Seiten: nicht einsehbar.** Darum hier die Antworten nach Thema.

### Teil 1: General Content (allgemeine Inhalte)

Aus diesem Teil erzeugt Steam Einstufungen für mehrere Länder. Fragen: nicht einsehbar.

| Falls gefragt nach | Antwort | Grundlage |
|---|---|---|
| Gewalt | ja, Kampf gegen Untote und Monster mit Schuss-, Hieb- und Stichwaffen, aus der Ego-Sicht | Abschnitt 4 |
| Blut | ja, wenig: gemaltes Blut am Endgegner in Phase 2, Blut im Heilfläschchen, dunkle Flecken an seiner Keule; keine spritzenden Blutpartikel bei Treffern an Gegnern | Abschnitt 4 |
| Zerstückelung, Folter, Gewalt gegen Zivilisten | nein | im Code und in den Assets nichts dergleichen gefunden |
| Horror, düstere Themen | ja: Katakomben, Schädel über der Tür zum Bossraum, ausgemergelte Untote | `DoorView.cs`, `assets/models/` |
| Sexuelle Inhalte, sexuelle Nacktheit | nein. Gorm hat einen freien Oberkörper, Ghule tragen Lumpen | Modelle und Texturen |
| Vulgäre Sprache | nein | Stichprobe in den Spieltexten |
| Drogen, Alkohol, Tabak | nein | Stichprobe in den Spieltexten |
| Glücksspiel | kein Echtgeld, keine Käufe im Spiel. Am Brunnen *Sirius' Relief* entscheidet der Zufall (50 %), ohne Einsatz und heute noch ohne Gewinn | `GameWorld.Interaction.cs` (`UseWell`), `balance.json` (`well`); Regeln vorläufig (#438) |
| Online, Chat, Inhalte von Spielern | nein, Einzelspieler ohne Netzverbindung | kein Netzwerk-Code in `src/` |

„Stichprobe“ heißt: per Textsuche geprüft, nicht jeden Text einzeln gelesen.

### Teil 2: Mature Content (Inhalte für Erwachsene)

Steam zeigt das Spiel je nach Vorliebe der Kunden an. Anzugeben ist **alles, was in den hochgeladenen Builds liegt, auch wenn man es im Spiel nicht erreicht**. Das gilt also auch für die Gorm-Texturen in einer Demo ohne Gorm, solange der Build alle Assets mitnimmt (heute so: `SilverAndAsh.Game.csproj`).

Vorschlag: Gewalt angeben, keine sexuellen Inhalte. Die genauen Ankreuzfelder sind **nicht einsehbar**; wählen, was zu „Gewalt gegen Monster, etwas Blut“ passt, und nichts, was sexuelle Inhalte oder Zerstückelung behauptet.

Beschreibung zum Eintragen:

```text
Silver & Ash is a gothic first-person action game. You fight undead creatures with firearms, blades and blunt weapons. Defeated enemies collapse or vanish. The boss Gorm shows painted blood and wounds in the second phase of the fight. There is no dismemberment and no sexual content.
```

### Teil 3: Generative Artificial Intelligence

Laut Steam geht es um Inhalte, die mit dem Spiel ausgeliefert und von Spielern wahrgenommen werden (Bilder, Klang, Erzähltext, Übersetzung), nicht um Arbeitserleichterung durch KI-Werkzeuge.

| Feld | Antwort |
|---|---|
| KI genutzt? | ja |
| **Pre-Generated** (vorab erzeugt, wird mitgeliefert) | ja, Text aus Abschnitt 3 |
| **Live-Generated** (entsteht, während das Spiel läuft) | nein |

Mit „Pre-Generated“ sichert man Valve laut der Seite zu, dass nichts Rechtswidriges oder Rechte Verletzendes enthalten ist und das Spiel zur Werbung passt. Nach der Freigabe lassen sich manche Antworten nur noch über den Steam-Support ändern.

## 3. KI-Offenlegung

Das Urteil in #960 ist eingehalten: als **KI-erzeugter Inhalt**, nicht als „mit KI-Unterstützung“. Ob und wo Steam den Text auf der Shopseite zeigt, sagen die gelesenen Seiten nicht genau; er ist so geschrieben, dass ihn jeder Käufer lesen kann. Eine Längenbegrenzung des Felds ist nicht einsehbar.

**Variante A – gilt für den heutigen Stand:**

```text
The content in this game is AI-generated. AI tools wrote the code and in-game text, and created the 3D models, textures, animations, interface, sound effects, music and store artwork by writing scripts that generate them. A human directs the project, reviews art and sound, and decides what is released. No third-party art was copied or traced. One ambient sound file uses a processed recording from a CC0 sound library. Nothing is generated by AI while you play.
```

**Variante B – erst gültig, wenn die CC0-Datei aus dem Build entfernt ist:** den Satz `One ambient sound file … CC0 library.` streichen und den Satz davor ersetzen durch:

```text
The game includes no downloaded art or audio, and no third-party art was copied or traced.
```

Zum Mitlesen auf Deutsch: Der Inhalt ist KI-erzeugt. KI schrieb Code und Spieltexte und erzeugte Modelle, Texturen, Animationen, Oberfläche, Geräusche, Musik und Shop-Grafik über Skripte. Ein Mensch gibt die Richtung vor, begutachtet Bild und Ton und entscheidet, was erscheint. Nichts Fremdes wurde kopiert oder nachgezeichnet. (A: Eine Umgebungsklang-Datei nutzt eine bearbeitete Aufnahme aus einer CC0-Sammlung.) Beim Spielen erzeugt keine KI etwas.

### Beleg für jede Aussage

| Aussage | Beleg |
|---|---|
| Inhalt KI-erzeugt, Code und Texte von KI | [CLAUDE.md](../../CLAUDE.md) (Rollen), [ADR 0009](../entscheidungen/0009-leitung-designer-auto-merge.md); überwiegend Claude, seit Dezember 2026 für einzelne Stücke auch ein zweites KI-Modell („Astra“, #1201). Anbieter nennt der Text nicht |
| Modelle, Texturen, Animationen, Oberfläche, Klang, Musik, Shop-Grafik per Skript | [`assets/HERKUNFT.md`](../../assets/HERKUNFT.md) nennt je Datei das Skript; Key-Art: [ADR 0012](../entscheidungen/0012-store-auftritt-key-art.md) (KI-Bildgenerator abgelehnt), `store/steam/` |
| Mensch gibt Richtung vor, begutachtet, veröffentlicht | [`docs/design/abnahmen.md`](../design/abnahmen.md); Releases löst nur der Mensch aus (CLAUDE.md) |
| Nichts kopiert oder nachgezeichnet | Vermerke „nur angesehen … nichts nachgezeichnet“ in `design/proben/grafik/gegenstaende-1345/README.md` und `design/proben/steam/schrift-4/merkmale.md`; „Nichts 1:1 übernehmen“ in `docs/design/grundlagen-hud.md`; Geometrie entsteht aus Zahlen in den Skripten |
| CC0-Aufnahmen in einer Datei | `assets/HERKUNFT.md`, Ausnahme vom 2026-11-17: Kenney „Impact Sounds“, CC0 1.0, nur `ambiente-katakomben.ogg` |
| Keine KI beim Spielen | kein Netzwerk-Code in `src/` |

### Bewusst nicht behauptet

- **„Jede Abnahme stammt von einem Menschen“:** Code wird nach Prüfung durch KI-Sitzungen automatisch gemergt, und manche Bildfragen entscheidet die KI-Leitung vorläufig. Darum nur „reviews art and sound, and decides what is released“.
- **„Keine fremden Werke als Vorlage“:** Stimmt nicht. Für die Hand an der Pistole (#1358) hat das zweite KI-Modell sieben fremde Fotos aus dem (nicht veröffentlichten) Ordner `references/` angesehen (`design/proben/grafik/pistole-griff-1358/astra/pruefung_astra.md`). Für Pistole, Gegenstände und Schriftzug wurden öffentliche Museums- und Wikimedia-Bilder oder -Texte angesehen. Für das HUD wurden Bildschirmfotos fremder Spiele aus Wikipedia-Artikeln angesehen (Quake, Blood, Diablo, Castlevania, Bloodborne) und daraus Gestaltungsmuster abgeleitet; laut `docs/design/grundlagen-hud.md` wurde nichts heruntergeladen oder abgelegt und soll nichts 1:1 übernommen werden. Als Stimmung nennt CLAUDE.md bekannte Werke; Welt, Figuren und Namen sind eigene. Ob weitere Bilder aus `references/` benutzt wurden, ist nicht geprüft.

## 4. Gewalt und Blut: was wirklich zu sehen ist

Geprüft am Code und an den Texturen, nicht durch einen ganzen Spieldurchlauf.

| Was | Zu sehen | Beleg |
|---|---|---|
| Gegner | Ghul und starker Ghul (ausgemergelte, kriechende Menschengestalt), Fledermaus, Gruftwächter, Endgegner Gorm. Das Armbrust-Skelett steht nur als Ausstellungsstück da und kämpft nicht | `assets/models/`, `ShowroomExhibits.cs` |
| Treffer an Gegnern | je nach Gegner: Ghul zuckt und blitzt auf, bei Kopf- oder kritischem Treffer blutrot; Gorm blitzt auf, bei kritischem Treffer rot; die Fledermaus blitzt immer weiß; der Gruftwächter zeigt keine Trefferreaktion. Bei keinem Blutpartikel oder Wunden | `GhoulViews.cs`, `ModelGormView.cs`, `BatViews.cs`, `CryptWardenViews.cs` |
| Treffer an Wänden | Funken, Staub, Splitter, Einschusslöcher | `BulletStrikeView.cs` |
| **Gemaltes Blut** | Gorm, Phase 2: Blutläufe und Wunden an Kopf und Rumpf. Phase 2 beginnt, nachdem Gorm etwa ein Drittel seines Lebens verloren hat, mit dem Höhepunkt der Bossmusik | `gorm_body_phase2.png`, `tools/models/gorm_base.py` (`blood_streaks`), `gorm_heads.py`, `balance.json` (`tensionHealth`) |
| Weiteres gemaltes Blut | Blut im Glas des Heilfläschchens; dunkle, fast schwarze Flecken an Gorms Keule in beiden Phasen | `tools/models/beute_modelle.py`, `tools/models/gorm_base.py` (Kommentar „altes Blut braun“) |
| Tod eines Gegners | Ghul sackt zusammen und kippt auf die Seite, Körper nach 2 s weg; Fledermaus trudelt herab; Gruftwächter verschwindet sofort; Gorm fällt auf den Rücken und bleibt liegen | `GhoulViews.cs`, `BatViews.cs`, `CryptWardenViews.cs`, `ModelGormView.cs`, `balance.json` (`corpseTime`) |
| Schaden und Tod der Spielfigur | roter Bildrand bei wenig Leben; beim Tod wird das Bild dunkelrot, dann „YOU DIED“. Kein Körper | `ScreenEffectsView.cs`, `DamageFeedback.cs` |
| Blut als Motiv | *Blood Vial* (Heilfläschchen mit rotem Inhalt), „Blutgeschoss“ der Fledermaus (leuchtende rote Kugel mit kurzem Spritzer), Seltenheitsstufe *Vampiric* in Blutrot, Blutmond in der Shop-Grafik | `PickupView.cs`, `ProjectileView.cs`, `store/steam/` |
| Geräusche | Treffer ins Fleisch, Sterbelaute der Gegner | `assets/audio/` |
| Einstellungen dazu | **keine** Option für Blut oder Gewalt. Nur „Camera shake“ und „Enemy health bars“ betreffen die Kampfdarstellung | `MenuLayout.cs` |

Hinweis für die Prüfperson bei Steam (Stand heute; vor dem Einreichen an den Demo-Build anpassen, denn ob die Demo Gorm enthält, ist laut ADR 0013 offen):

```text
The only painted blood on a character is on the boss Gorm, in the second phase of the fight, which starts after he has lost about a third of his health. His club has dark stains, and the healing item is a glass vial of blood. Regular enemies show no blood or dismemberment when hit or killed.
```

## 5. Altersfreigabe in Deutschland

### Was Steam verlangt

Quelle: [Content Survey – Germany](https://partner.steamgames.com/doc/gettingstarted/contentsurvey/germany).

- Jedes Spiel, das deutschen Kunden angeboten wird, braucht eine Alterseinstufung. Seit dem 15.11.2024 zeigt Steam Spiele ohne gültige Einstufung Kunden in Deutschland nicht mehr an.
- Zwei Wege: eine Einstufung der **USK** (Unterhaltungssoftware Selbstkontrolle) oder **Steams eigene**, die Valve aus der Inhaltsbefragung, Kundenrückmeldungen und eigener Prüfung bildet. Ohne ausgefüllte Befragung keine Steam-Einstufung.

### Was der Mensch dafür tun muss

1. Die Befragung vollständig und wahrheitsgemäß ausfüllen und absenden. Laut Steam wird die Einstufung dann beim Absenden vergeben, sofern Prüfteams oder Community nichts Gegenteiliges melden. Kosten nennt die Seite nicht.
2. Ergebnis auf der [Prüfliste](https://partner.steamgames.com/healthcheck/missingratingforgermany/) ansehen.
3. **Kein USK-Feld ausfüllen.** Nur eintragen, wenn das USK-Team selbst genau diese Fassung geprüft hat; eine Einstufung aus IARC (dem automatischen Fragebogen anderer Stores) darf laut Steam nicht eingetragen werden. Die USK nennt Steam als nicht an IARC angeschlossen ([Jahresstatistik 2025](https://usk.de/usk-jahresstatistik-2025-usk-alterskennzeichen-auf-nahezu-allen-grossen-plattformen/)).

Ein klassisches USK-Verfahren ist für den Steam-Verkauf nach diesen Seiten nicht nötig. Es ist kostenpflichtig ([Kostenordnung](https://usk.de/fuer-unternehmen/kostenordnung/), gültig ab 01.01.2025; 1.500 EUR für das Regelverfahren im großen Prüfgremium: Vollversion, 20 Werktage, je Plattform, zuzüglich Umsatzsteuer).

### Folgen, wenn nichts eingetragen ist

- Die Shopseite bzw. das Spiel wird Kunden in Deutschland nicht angezeigt. Wer schon eine Lizenz hat, behält den Zugang.
- **Folgerung, nicht wörtlich belegt:** Dann könnten deutsche Spieler das Spiel vor dem Next Fest auch nicht auf die Wunschliste setzen.
- Manche Inhalte dürfen in Deutschland gar nicht verkauft werden; auch eine ausgefüllte Befragung garantiert die Sichtbarkeit nicht.

### Rechtlicher Hintergrund (zur Einordnung)

- [§ 14a JuSchG](https://www.gesetze-im-internet.de/juschg/__14a.html): Spielplattformen dürfen Spiele nur mit deutlich sichtbarem Alterskennzeichen anbieten (Ausnahme u. a. für Plattformen mit nachweislich unter 1 Million Nutzern in Deutschland); das gilt auch für Anbieter mit Sitz im Ausland. Die Pflicht trifft nach dem Wortlaut die **Plattform**. Verstöße sind Ordnungswidrigkeiten ([§ 28 JuSchG](https://www.gesetze-im-internet.de/juschg/__28.html)).
- Die Kennzeichen nach [§ 14 JuSchG](https://www.gesetze-im-internet.de/juschg/__14.html): ohne Altersbeschränkung, ab 6, ab 12, ab 16, keine Jugendfreigabe. Welche Stufe Steam für Silver & Ash vergibt, ist offen.
- **Unsicher:** Ob Steams eigene Einstufung ein anerkanntes System im Sinn von § 14a ist, sagt keine der gelesenen offiziellen Seiten. Die USK nennt als anerkanntes automatisches System IARC, nicht Steam ([Pressemitteilung vom 25.04.2025](https://usk.de/starker-digitaler-kinder-und-jugendschutz-automatisiertes-system-der-usk-fuer-alterskennzeichen-auf-online-spieleplattformen-ueberzeugt-jugendschutzbehoerden-der-bundeslaender/), [Pflichten für Anbieter](https://usk.de/fuer-unternehmen/pflichten-fuer-anbieter/)). Wer eine rechtssichere Antwort braucht, fragt die USK oder eine Anwaltskanzlei.

## Quellen (alle gelesen am 2026-12-22)

| Seite | URL |
|---|---|
| Steamworks: Content Survey | https://partner.steamgames.com/doc/gettingstarted/contentsurvey |
| Steamworks: Content Survey, Deutschland | https://partner.steamgames.com/doc/gettingstarted/contentsurvey/germany |
| Steamworks: Review Process (Screenshots, Hinweise für die Prüfung, 7 Werktage) | https://partner.steamgames.com/doc/store/review_process |
| Steamworks: Demos (Befragung muss zur Demo passen) | https://partner.steamgames.com/doc/store/application/demos |
| JuSchG §§ 14, 14a, 28 | https://www.gesetze-im-internet.de/juschg/__14.html, https://www.gesetze-im-internet.de/juschg/__14a.html, https://www.gesetze-im-internet.de/juschg/__28.html |
| USK: Pflichten für Anbieter | https://usk.de/fuer-unternehmen/pflichten-fuer-anbieter/ |
| USK: Kostenordnung | https://usk.de/fuer-unternehmen/kostenordnung/ |
| USK: Kennzeichen online | https://usk.de/die-usk/arbeit-der-usk/kennzeichen-online/ |
| USK: Jahresstatistik 2025 (17.03.2026) und Pressemitteilung (25.04.2025) | Links in Abschnitt 5 |
