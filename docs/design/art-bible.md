# Art Bible – wie Silver & Ash aussieht

Dieses Dokument liest der Grafikdesigner vor jeder Aufgabe. Es hat zwei Teile: den **gewünschten Stil** und die **gelernten Regeln**. Jede Ablehnung eines Probestücks wird unten zu einer Regel, damit derselbe Fehler nicht zweimal vorkommt (siehe [ADR 0009](../entscheidungen/0009-leitung-designer-auto-merge.md)). Begriffe wie Probestück, Probenblatt und Fassung erklärt das [Glossar](../glossar.md).

**Stand:** zweite Fassung vom 2026-11-16. Die erste war geschätzt und hat zu einem Ghul geführt, den der Mensch ablehnte. Diese Fassung beruht auf der Recherche des Grafikdesigners ([Grundlagen Grafik](grundlagen-grafik.md)) und auf den Urteilen des Menschen. Den Stil hat er am zweiten Ghul-Entwurf bestätigt („Ja, Richtung stimmt“). Die Entscheidung dazu steht in [ADR 0010](../entscheidungen/0010-stil-ps1-nah-texturen.md).

**Maßstab** für alle weiteren Figuren ist der Ghul aus Probestück 3 (Ordner `design/proben/grafik/ghul-2/` auf dem Branch des Grafikdesigners, `claude/design-probe-ghul-45a8c4`), in der nachgearbeiteten Fassung.

**Die Art Bible hat Vorrang vor der Recherche.** Wo [Grundlagen Grafik](grundlagen-grafik.md) etwas anderes sagt, gilt dieses Dokument. Bekannte Abweichungen dort: Abschnitt 5 rechnet noch ohne Texturen; die Sichtgrenze per Punktmuster aus Nachtrag b ist verworfen (ADR 0010: Körnung ja, Nebel bleibt); „400 Dreiecke am oberen Rand der PS1“ ist falsch gerechnet (400 liegt im unteren Drittel von 250 bis 750); Verweise auf `ghul-2` und einzelne Bilder zeigen auf den Branch des Designers, nicht auf `main`.

## Leitbild

Ein Vampirjäger steigt mit einer Laterne durch Katakomben, Kerker und Schlosshalle hinab. Man sieht nur, was die Laterne erreicht. Die Welt ist alt, kalt und aus Stein. Farbe ist selten und bedeutet immer etwas: Gefahr, Beute, Leben.

Der Look ist **PS1-nah**: um die tausend Dreiecke je Figur, kleine ungefilterte Texturen mit sichtbaren Pixeln, weiche Schattierung über die Ecken. Das Bild darf körnig und etwas unscharf wirken. Die Bildfehler der PS1 – wackelnde Ecken, verzogene Texturen – bauen wir **nicht** nach; sie stören beim Zielen.

**Alles im selben Stil:** Figur, Waffe, Kiste, Wand und Boden folgen denselben Regeln. Ein texturierter Gegner in einem einfarbigen Raum ist ein Stilbruch.

Stimmung als Anhaltspunkt: Castlevania, Devil May Cry, Vampire Hunter D, Hellsing. **Nichts daraus wird übernommen** – keine Figur, kein Name, keine erkennbare Form.

## Was der Mensch gesagt hat

Wörtlich aus dem Gespräch mit der Leitung (Tippfehler berichtigt); ADR 0010 und die Recherche geben dieselben Sätze sinngemäß wieder:

- Zum ersten Ghul (einfarbige Flächen, etwa 350 Dreiecke): „besser als vorher, ja. Allerdings überhaupt nicht, was ich mir vorgestellt habe.“ Falsch waren Gestalt und Proportionen, zu klotzig und zu wenig Detail, flächige Farben ohne Textur, Gesicht und Ausdruck.
- Zum Stil: „Kann gerne einen unscharfen Eindruck machen. Wenn PS1-Style einfacher ist, dann gerne so.“
- Zur Sichtgrenze: Er überlegt, sie „mit einem Dithering-Effekt zu beschränken, statt des schwarzen Mantels … Wenn, dann aber alles im selben Stil.“
- Zum Ghul: ein ausgemergelter Mensch, kriechend.
- Zum zweiten Entwurf (Textur, 1 024 Dreiecke): „Ja, Richtung stimmt.“
- Zum Vergleich der vier Bild-Varianten aus dem Spiel: „2: Körnung mit Nebel“.

## Technischer Rahmen

Diese Werte stehen heute im Code ([`LookSettings.cs`](../../src/SilverAndAsh.Game/Rendering/LookSettings.cs), [`level.fs`](../../assets/shaders/level.fs)):

| Was | Wert | Folge für Modelle |
|---|---|---|
| Bildgröße der 3D-Welt | 854 × 480, hart hochskaliert | Ein Pixel ist bei 4 m etwa 1 cm, bei 10 m etwa 3 cm groß; Details unter zwei Pixeln gehen verloren |
| Nebel | beginnt bei 3,25 m, ab 18,2 m nur noch Nebel | Bei 10 m ist knapp die Hälfte der Farbe Nebel (Anteil etwa 0,43), ab etwa 14 m bleibt fast nur die Silhouette (Richtwert) |
| Nebelfarbe | RGB 16, 11, 20 (violett-schwarz) | Sehr dunkle Modellfarben verschwinden früh |
| Laterne | volle Helligkeit nah, 35 % in der Ferne | Farben wirken im Spiel dunkler als im Probebild |
| Blickwinkel | 70° vertikal, Ego-Sicht, Augen auf 1,6 m | Den Ghul sieht man von vorn und leicht von oben; die Fledermaus (schwebt über Kopfhöhe) und Gorm (über 3 m) sieht man **von unten** – dort muss das Modell gut aussehen |

Die Formeln aus dem Shader, mit Entfernung `d` in Metern zur Kamera:

- **Laterne:** `helligkeit = 1 − 0,65 · min(d / 18,2; 1)`
- **Nebel:** `anteil = smoothstep(3,25; 18,2; d)`
- **Ergebnis:** `farbe = mischen(grundfarbe · helligkeit, nebelfarbe, anteil)`

**Was das Spiel noch nicht kann:** Es zeichnet heute nur einfarbige Flächen und einfache Körper (Quader, flache Scheiben), meist mit einer Helligkeit je Fläche; es lädt keine Texturen und keine Modelle. Texturierte Modelle laden und weich schattieren muss es erst lernen. Bis dahin entstehen Probebilder in Blender.

**Bild und Sichtgrenze** (ADR 0010, entschieden am 2026-11-16): Das 3D-Bild wird auf 15 Bit (5 je Kanal) mit festem 4 × 4-Punktmuster gerastert; **der Nebel bleibt** die Sichtgrenze; die Auflösung bleibt 854 × 480. Probebilder zeigen deshalb Nebel **mit** dieser Körnung: Muster (Bayer) an der Bildschirmposition, nach Licht, Laterne und Nebel angewendet. Die frühere Fassung „Ausblenden über das Punktmuster“ entfällt.

## Regeln für Modelle

Welche Regeln je Modellart vor dem Einbau zu prüfen sind, steht gesammelt in „Prüflisten vor dem Einbau“ (angenommen am 2026-12-10); die Grenzen stehen weiter in der Tabelle unten.

| Was | Regel |
|---|---|
| Dreiecke | normale Gegner 800 bis 1 200; große Gegner und Bosse 2 000 bis 4 000; Requisiten 100 bis 400; Waffe im Bild bis 1 500 |
| Textur | eine je Figur, 128 × 128, höchstens 32 Farben; die Waffe im Bild zählt wie eine Figur (128 × 128), weil sie immer nah ist; Requisiten und Wandstücke 16 bis 32 Farben, Richtgröße 64 × 64; wie groß die Textur eines Bausteins oder Requisits sein darf, richtet sich nach der Texeldichte (Regel 36) |
| Zusammengesetzte Textur (2026-11-17) | Trägt eine Textur unveränderte vorhandene Kacheln nebeneinander (etwa Wand- und Bodenkachel) und nutzt sonst nur Farben der Hauptpalette, darf sie die Summe der Farben ihrer Teile haben; jede Teilfläche hält die 32 Farben ein. |
| Ausnahme zerbrechende Säule (2026-11-23) | Die beschädigten Stufen der freistehenden Säule (Z1, Z2) dürfen bis 500 Dreiecke haben statt höchstens 400 wie eine Requisite: Ausbruch, Keil und lose Brocken brauchen die Kanten (abgenommen vom Menschen, Issue #594/#601). Das fallende Modell (Z2 in Stücke zerlegt, mit Schnittflächen, heute 588) darf bis 600 haben, nur für die Dauer des Falls (81 Ticks; Leitung nach dem Review von PR #607). |
| Ausnahme Wendeltreppe (2026-11-25, ersetzt die vom 2026-11-24) | Die Wendeltreppe (`stairs_spiral_a/b/c`) darf bis 1300 Dreiecke haben statt höchstens 400 wie eine Requisite (heute 1296): Seit #723 reicht sie bis unter die 6-m-Decke des Bossraums; Entwurf b mit Eisengeländer (zwanzig Stufenplatten, Spindel, Pfosten und eckiger Handlauf als geschlossene Körper) braucht die Kanten (Urteil des Auftraggebers, Issue #765). Ihr Atlas ist 256 × 512, die Obergrenze aus Regel 36 (d), statt der Richtgröße 64 × 64 (Wand- und Bodenkachel, Werkstein, Messing und eine Eisenfläche nebeneinander, Regel „Zusammengesetzte Textur“); das Eisen ist die dunkle Stufe der Reihe Eisen (zu 80 % die zweitdunkelste Stufe, dazu die dunkelste und die dritte), keine neue Farbe. |
| Ausnahme Brunnen (2026-12-23) | Der Brunnen „Sirius' Relief“ (`well_of_sirius_bereit.glb`, `well_of_sirius_verbraucht.glb`) darf über 400 Dreiecken liegen (heute 978 bereit, 662 verbraucht): Das achteckige Becken mit Hundsstern, die Schale auf dem Pfeiler, die Quellstein-Spitze und die vier Speier brauchen die Kanten (abgenommen vom Menschen, Issue #1410, Runde 3: „Ja, übernehmen“; im Spiel seit #1423). |
| Ausnahme Teleporter „Spiegelkreis“ (2026-12-25) | Der Teleporter (`teleporter_locked.glb`, `teleporter_unlocked.glb`, `teleporter_in_use.glb`) darf über 400 Dreiecken liegen und große Spiegelflächen in der Reihe *Eisen* tragen, obwohl P3 Akzente nur auf kleinen Flächen erlaubt: Drei Spiegel in Sargform mit Feuerschalen sind das Stück (abgenommen vom Menschen, Issue #1575, Entwurf B: „b“; das abgenommene Probestück hatte 872 Dreiecke). Im Spiel sind es 698 je Datei, weil die Flammen nicht Teil des Modells sind, sondern als bewegte Bildchen gezeichnet werden. |
| Ausnahme Wandgrab (2026-12-25) | Die hohe Fassung des Wandgrabs (`wall_tile_tomb_foot.glb` mit `wall_tile_tomb_top.glb`) hat zusammen 772 Dreiecke statt höchstens 400 wie eine Requisite (vorher 1072): Die liegende Figur ist weg, das Oberteil (624) bleibt unverändert (Issue #1646, „Passt“ auf die Frage, die Zahl und Richtwert nannte). Die niedrige Fassung hat 324. |
| **Keine Ausnahme, gekürzt:** Props aus Paket 1 (Issue #1443) | Urteil des Menschen vom 2026-12-26 auf die Tabelle der Dreieckszahlen: „Kürzen“. Grenzen: heil höchstens 400 (Kistenstapel 400 je Kiste), zerbrochen höchstens 600. Stand: heil Fass 396, Tisch 400, Kistenstapel 288 + 400 + 300; zerbrochen Eimer 600, Kistenstapel 596, Tisch 592, Urne 584, Fass 576, Kürbis 576, Stuhl 308. Gespart wird in den Körpern (Innenseiten, glatte Enden, Reifen als Blechband), nicht am Umriss; alle bleiben geschlossen (Regel 21). |
| **Keine Ausnahme, gekürzt:** Bauteile der Kerkerzelle (Issue #1475) | Richtwert 400 ohne Ausnahme (Vorgabe der Leitung vom 2026-12-27). Stand: Kettenwand 396 (Probe 868), Kerkerkette 400 (560), Strohbett 400 (568), Eisenkäfig 396 (668), Hängekette 396 (542), Gittertür 396 (428). Gespart wird im Querschnitt des Eisens (drei statt vier Kanten, die breite Seite zum Licht), an verdeckten Flächen und an Halmen, nicht am Umriss. Bausteine: `tools/models/prop_formen.py`, Abschnitt „Schlankes Eisen“ |
| Verteilung der Dreiecke | etwa ein Viertel in Kopf und Hände; Rundungen mit 8 bis 12 Seiten |
| Filterung | keine, auch keine Mipmaps: Texel bleiben harte Quadrate |
| Kopf in der Textur | mindestens ein Achtel der Fläche |
| Dithering in der Textur | keines. Gerastert wird am Ende im Bild, sonst doppelt sich das Muster. Ausnahmen: Frostscheibe, Bodenschein der Beute (Regel 31), Ränder der Schicht auf dem Stein (#1545) |
| Schattierung | weich über die Ecken (Gouraud): Helligkeit je Ecke aus ihrer Richtung, über die Fläche verlaufend. Dazu ist **gebackene Schattierung in der Textur Standard** (Regel 33) |
| Licht in der Textur | nur gemalte Tiefe (Rippen, Höhlen, Falten) und Licht von oben; nie die Richtung der Laterne |
| UVs | entstehen beim Bauen im Skript; Nähte auf die Unterseite; spiegelbildliche Teile dürfen sich Textur teilen |
| Bewegung | getrennte Teile mit sinnvollem Drehpunkt, per Code gedreht; keine Skelett-Animation |
| Waffen ohne sichtbare Hand (2026-11-19) | **Waffen ohne sichtbare Hand knicken am Griff ab, der Ärmel verdeckt den Ansatz.** Der Drehpunkt liegt im Griff innerhalb der Manschette; der Ärmel bleibt, wie er ist. Ein Knick so stark, dass das Griffende vorn aus der Manschette sticht, ist zu viel (Keule: 35 Grad sauber, 50 Grad sticht durch; Prüfung in `ClubBendTests`). Seit #1541 (Axt) und #1379 (Keule, Peitsche) halten die Nahkampfwaffen eine sichtbare Faust, dort gibt es keinen Knick mehr |
| Herkunft | Geometrie, UVs, Textur und Bilder entstehen aus **einem** Skript je Stück; nichts heruntergeladen |
| Werkzeuge | Blender-Python mit den mitgelieferten Modulen (auch NumPy); kein `pip install`, keine weiteren Programme |

**Dreiecks- und Texturgrenzen sind Richtwerte (Urteil vom 2026-12-10).** Die Zahlen oben und in den Prüflisten gelten seitdem als Richtwert. Über einen Richtwert geht ein Stück nur mit vorheriger Zustimmung des Menschen (Absatz darunter). Der Anspruch ist mit dem Schritt vom Lernprojekt zum kommerziellen Spiel gestiegen; es werden eher mehr Dreiecke und genauere Texturen. Bis zur Neubewertung orientieren sich Designer aktiv an den zuletzt entworfenen Modellen ihrer Kategorie; der Jäger (`hunter`) scheidet als Vorlage aus. Neu bewertet wird der Richtwert, nachdem einige Modelle je Kategorie überarbeitet sind. Wörtlich der Mensch (Issue #997, Tippfehler nicht berichtigt):

> Ok, anzahl der dreiecke wird in zukunft wahrscheinlich eher mehr als weniger. Der Grund: Set der aufstellung der Regel hat sich das Projekt von "Lernprojekt" zu "Kommerziellem Spiel" entwickelt. Dieser entwicklung folgt auch ein anspruch in Qualität und die hat ihren preis > Genauere Texturen > Mehr dreiecke. Wir sollten den Richtwert, nachdem Wir einige modelle in den Jeweiligen kathegorien überarbeitet haben neu evaluieren. Bis dahin sollten die Designer sich aktiv an den zuletzt entworfenen Modellen orientieren um ein feeling fürs scope zu bekommen. Der Hunter scheidet dabei als vorlage aus, da er anderen ansprüchen genügen sollte.

**Über einen Richtwert nur mit Zustimmung (Urteil vom 2026-12-25).** „1500 ist bei einem richtwert von 400 zu viel.“ Kein Stück geht über den Richtwert seiner Kategorie (Dreiecke, Textur), ohne dass der Mensch vorher zugestimmt hat; weder Designer noch Leitung vergeben Ausnahmen. Jede Vorlage nennt die Zahl, den Richtwert und den heutigen Stand im Spiel.

## Farben

Die Palette steht in [`assets/palette/hauptpalette.json`](../../assets/palette/hauptpalette.json) (dazu `hauptpalette.gpl` für Bildprogramme); sie entsteht aus [`tools/palette/hauptpalette.py`](../../tools/palette/hauptpalette.py). Sie ist das Ergebnis von drei Vergleichsrunden (Issue [#279](https://github.com/flubby2222/silver-and-ash/issues/279)); der Mensch hat am 2026-11-17 Fassung A aus Runde 3 gewählt. Fertige Texturen und Modelle sollen nur Farben daraus verwenden (Ausnahme: lose Einrichtung, Regel 9 unten).

**Urteile des Menschen, 2026-11-17** (Tippfehler berichtigt):

- Zu Runde 1: „Die Paletten ändern auch Player Model und Waffen (dachte, das machen wir nicht?)“
- Zu Runde 2: „Die ersten drei Paletten sehen sehr bunt aus und bilden ein regenbogenartiges Muster aufgrund der Wiederholung der Texturen. Geht das subtiler, homogener? Verglichen mit den ersten dreien ist der ursprüngliche Stand recht gut. Nur weil man so viele Farben hat, muss man nicht gleich alle nutzen. Man kann sich Kontraste, die nicht so gut ins Leitbild passen, für Akzente aufsparen.“
- Zu Runde 3 (Fassung A, B oder heutiger Stand): „A“.

**Regeln daraus:**

1. **Der heutige Stein ist der Maßstab.** Die Reihe *Stein* ist aus ihm gebildet: 15 Stufen, ein Farbton (violettgrau bis rosagrau), gleichmäßig in der Helligkeit; Stufe 0 ist die Nebelfarbe (16, 11, 20), Stufe 14 die hellste (151, 127, 137). Wände, Böden und Decken bestehen nur aus dieser Reihe. Fassung A bedeutet: der Stein sieht im Spiel praktisch aus wie heute, nur liegen seine Farben jetzt in der Rampe.
2. **Eine Fläche bleibt in einer Rampe.** Abwechslung entsteht über Helligkeit (Stufen) und über die Varianten a/b/c, nicht über eingestreute Farbtöne. Warm und kalt in einer Fläche haben mit der Kachelwiederholung (eine Kachel ist 1 m) ein Regenbogenmuster erzeugt. Neue Bausteine malen ihren Stein mit der Rampe, nie mit einem eigenen Farbton.
3. **Akzente aufsparen.** Die Reihen *Holz*, *Eisen*, *Messing/Gold* und *Blutrot* sind **Akzent**: nur kleine Flächen mit Zweck (Beute, Türen, Gefahr, später Bauteile und Licht), nie Wand, Boden oder Decke. Lose Einrichtung hat eine eigene Palette (Regel 9). Dass die Palette mehr Farben kann, heißt nicht, dass jede Szene sie nutzt. *Grund*-Reihen (Stein, Haut/Knochen, Stoff) dürfen Flächen füllen.
4. **Die Hauptpalette gilt zunächst für die Umgebung.** Spielfigur, Ärmel, Gegner und Kisten bleiben unverändert, bis der Mensch anderes entscheidet. Vergleiche ändern daran nichts. **Waffen haben seit dem 2026-12-25 eine eigene, verbindliche Palette (Regel 10);** die Hauptpalette gilt an Waffen nicht.
5. **Je Ebene eine eigene Stein-Reihe mit demselben Aufbau** (15 Stufen, ein Farbton); Kerker und Schlosshalle folgen später. Die Reihen für Blutrot und die Stufenfarben der Beute sind in allen Ebenen gleich.
6. **Werkstein nur für besondere Portale** (Urteil des Menschen am 2026-11-17, aus dem Bild der Türrahmen-Probe gewählt: das Bosstor in der „blauen“, hellen Fassung; Issue [#303](https://github.com/flubby2222/silver-and-ash/issues/303)). Die Akzent-Reihe *Werkstein* hat 4 Stufen (171, 159, 164 bis 209, 193, 200): der Stein der Mauer, zum Grau gemischt und heller als jede Stein-Stufe – behauener, gesetzter Stein. Sie gehört den Bogenläufen, Kämpfern und Sockeln des Bosstors und künftiger besonderer Portale, **nie einer Wandfläche** und keinem gewöhnlichen Durchgang. Holz- und Eisentür tragen ihre Rahmen in der Stein-Reihe; ihr Werkstein ist nur der hellere Teil der Stein-Rampe (Stufen 4 und mehr über der Mauer).
7. **Die Türflügel behalten ihre Farben** (Urteil des Menschen am 2026-11-21: „Die Türen sind gut so, wie sie sind.“, Issue [#543](https://github.com/flubby2222/silver-and-ash/issues/543)). Holz, Eisen und Messing der drei Türflügel werden nicht auf die Palette umgerechnet; der Test `EnvironmentPaletteTests` führt ihre heutigen Farben als eigene Reihen „Tür“. Eine neue Farbe an einer Tür ist eine bewusste Entscheidung, keine Rundung.
8. **Haarbraun für Figuren** (2026-12-07, vom Menschen angenommen, Issue [#938](https://github.com/flubby2222/silver-and-ash/issues/938), Jäger Runde 17). Die Palette hatte kein kühles, dunkles Braun für Haar: *Holz* ist zu warm und rötlich, *Stein* wirkt als Haar grau. Die Reihe *Haarbraun* hat 5 Stufen: (34, 27, 26), (50, 40, 36), (68, 54, 46), (90, 72, 58), (114, 92, 72). Sie gilt für Haar, Brauen und Bart von Figuren, nicht für Umgebung oder Requisiten. Bis sie in `hauptpalette.json` steht, kennt `tools/models/textur_pruefen.py` sie als Zusatzreihe (eigens gezählt).
9. **Eigene Palette für Props, also lose Einrichtung** (2026-12-22, Issue [#1399](https://github.com/flubby2222/silver-and-ash/issues/1399); der Mensch: „Props bekommen eine Eigene Palette“). Props haben eine eigene Palette (Reihen *Altholz*, *Rusteisen*, *Ton*, *Wachsleinen*, *Tiefe*; Akzente *Kürbis*, *Rost*, *Ranke*). Rot und die Farben der Beutestufen sind tabu. Regel 1 bis 3 der Farben gilt für Props nicht. Das Orange der Reihe *Kürbis* ist eine Körperfarbe, kein Licht; die Regel zum warmen Licht bleibt unverändert. **Abgrenzung (Entscheidung der Leitung, vorläufig):** *Lose Einrichtung* sind Stücke, die im Raum stehen, liegen oder hängen und die man wegnehmen könnte, ohne dass der Bau sich ändert (Fass, Eimer, Kürbis, Kerzenständer und die übrigen Stücke aus #1399). Die Prop-Palette gilt **nicht** für Bauteile (Säulen, Türen, Treppen, Geländer, Emporen), nicht für fest eingebaute Stücke, die wie Bauteile zählen (Altar, Brunnen, Teleporter, Nischen, Fallgitter), und nicht für Beute, Truhen, Waffen und Figuren; für sie alle bleibt alles wie bisher (Farbregeln 1 bis 8, für Waffen Regel 10). Die Farbwerte stehen in [`design/proben/grafik/props-paket1-1399/palette.json`](../../design/proben/grafik/props-paket1-1399/palette.json) auf `main`.
10. **Waffenpalette, verbindlich** (2026-12-25, Issue [#1476](https://github.com/flubby2222/silver-and-ash/issues/1476); der Mensch: „Da müssen wir eine Palette festlegen. Kein plan, wie oft ich das schon geschrieben habe, aber war definitiv zu oft.“ und „Die Agenten sollen immer diese Palette nutzen, wenn sie waffen bauen.“). Waffen – in der Hand, als Beute am Boden und auf der Karte – tragen **nur** Farben aus [`assets/palette/waffenpalette.json`](../../assets/palette/waffenpalette.json) ([Farbtafel](waffenpalette.png), gezeichnet mit `tools/palette/waffentafel.py`). Die Hauptpalette gilt an ihnen nicht, **ihr blaues Eisen ist an Waffen nicht mehr erlaubt**, auch keine ihrer anderen Reihen. Hand und Ärmel gehören nicht zur Waffe und zählen nicht mit. Reihen: *Holz*, *Stahl*, *Silber*, *Messing*, *Feuerstein*, *Schwarz* (vom Menschen am 2026-12-23 mit den Texturen von Gewehr und Donnerbüchse angenommen, [#1378](https://github.com/flubby2222/silver-and-ash/issues/1378): „Ja, Übernehmen“; 21 ihrer 32 Farben sind an der Pistole gemessen, neu gemischt sind die 7 Messingfarben, 2 Holz-, 1 Stahl- und 1 Feuerstein-Stufe) und *Klingensilber* (8 Stufen, an der Silberklinge vor #1583 gemessen) für Silberklingen und silberne Schneiden. **Als feste Regel für alle Waffen angenommen:** Auf die Frage „Passt sie als feste Regel für alle Waffen?“ (gezeigt war die Farbtafel) antwortete der Mensch am 2026-12-25: „Alle 3 Ja“. Die Farbwerte sind damit festgelegt: Keine wird geändert, ergänzt oder gestrichen ohne Urteil des Menschen. Prüfen: `python tools/models/textur_pruefen.py <png> --waffe`; der Test `WeaponPaletteTests` prüft jedes Waffenmodell und führt die Waffen, die die Regel noch nicht erfüllen, namentlich (Liste `NotYet`). **Kartenbilder:** Die Fläche der Waffe trägt nur Farben der Waffenpalette. Zwei Dinge gehören nicht zur Waffe und sind zusätzlich erlaubt: der ein Pixel breite Umriss (150, 153, 158), derselbe wie bei allen Kartenbildern, und der durchsichtige Grund (Deckung 0, gespeichert als 0, 0, 0). Prüfen: `textur_pruefen.py <png> --karte`.
11. **Moos und Erde nur als Schicht auf dem Stein** (2026-12-26, Issues [#1545](https://github.com/flubby2222/silver-and-ash/issues/1545), [#1414](https://github.com/flubby2222/silver-and-ash/issues/1414); aus der angenommenen Probe zu Gorms Halle, [#1585](https://github.com/flubby2222/silver-and-ash/issues/1585)). Die Akzent-Reihen *Moos* und *Erde* haben je 6 Stufen. Sie liegen nur auf Boden, Wänden, Säulen und Nischen, an festen Stellen, und nie auf Türen, Beute, Einrichtung, Waffen oder Figuren. Das ist die Ausnahme von Regel 1 bis 3: Der Stein darunter bleibt in seiner Reihe. Ruß und Wasser haben **keine** eigene Farbe, sie machen den Stein in seiner Reihe dunkler. Wie die Schicht aussieht, steht unter „Effekte“, Abschnitt „Schicht auf dem Stein“.
12. **Eigene Reihe *Erdraum* für einen einzigen Raum** (2026-12-27, Issue [#1416](https://github.com/flubby2222/silver-and-ash/issues/1416); Probe [#1402](https://github.com/flubby2222/silver-and-ash/issues/1402), angenommen mit „Ja, übernehmen“). Wände, Boden und Decke des gegrabenen Geheimraums (`earth_*.png`) bestehen nur aus ihren 15 Stufen (Runde 2, angenommen am 2026-12-27 mit „43 passt“; die 12 Stufen davor liegen mit den alten Kacheln in `design/archiv/modelle/erdraum-vor-r2-1416/`). Sie steht in der Datei unter `raeume`, nicht unter `grund`: Kein anderer Raum nimmt sie, und sie ist matter und kühler als die Akzent-Reihe *Erde*.

**Aufbau der Datei:** `grund` und `akzent` mit je Reihe Name, Farben und Verwendung bzw. Zweck; `raeume` sind Reihen, die nur einem Raum gehören; `katakomben` ist die Auswahl der Katakomben-Texturen (Stein, Holz 1–4, Eisen 1–3, Haut/Knochen 6–7, 24 Farben); `stufenfarben` sind die festen Ankerpunkte der Beute. Die Reihen außer Stein haben 8 Stufen (Werkstein 4, Moos und Erde 6; dunkel nach hell, Farbton-Verschiebung), Methode wie bei Slynyrd „Pixelblog 1: Color Palettes“.

**Stufenfarben der Beute** (Satz B aus Probe [#1311](https://github.com/flubby2222/silver-and-ash/issues/1311), vom Menschen am 2026-12-20 gewählt, eingebaut mit [#1556](https://github.com/flubby2222/silver-and-ash/issues/1556); einzige Quelle ist [`TierLooks.cs`](../../src/SilverAndAsh.Core/Presentation/TierLooks.cs), gezeichnet über [`TierColours.cs`](../../src/SilverAndAsh.Game/Rendering/TierColours.cs); die Palette übernimmt sie genau als `stufenfarben`). Sie färben das Aufleuchten der Beute, Bodenschein, Funken, Karte, Inventar, Waffenbild im HUD, das Licht der sich öffnenden Kiste (vor dem ersten Schlag schon grün) und die Steine der Lebensbalken (Elite = Rare, Elite plus = Legendary):

| Stufe | Farbe | RGB |
|---|---|---|
| Common | Grün | 96, 170, 104 |
| Rare | Blau | 40, 82, 170 (Schrift: 173, 196, 238) |
| Epic | Violett | 174, 119, 209 |
| Legendary | Orange | 234, 128, 38 (noch ohne Ausrüstung) |
| Vampiric | Blutrot | 175, 25, 35 bis 225, 58, 48 (pulsiert) |

**Schrift in Stufenfarbe** (Urteil des Menschen vom 2026-12-25 zu #1556: Satz B übernommen, nur die blaue Schrift heller): Namen im Inventar, die Zeile „Ranged - Rare“ und die Stufenzeile der Karte schreiben Rare in 173, 196, 238, der hellsten Stufe der blauen Reihe (`TierLooks.BrightLettering`; Kontrast auf der dunklen Tafel 9,9 statt 2,4). Die Stufe darunter wäre bei Rot-Grün-Schwäche nicht vom Violett (Epic) zu unterscheiden. Rahmen, Beute und Schein behalten das tiefe Blau.

Bis Issue #1305 hießen die Stufen Worn, Forged, Royal und Vampiric und trugen die Farben ihrer Kisten. **Die Kisten behalten ihre Farben** (`kistenfarben` in der Palette, [`ChestView.cs`](../../src/SilverAndAsh.Game/Rendering/ChestView.cs), Stand des Codes 2026-11-17):

| Kiste (Stufe des Inhalts) | Reihe | Farbe (RGB) |
|---|---|---|
| Beggar (Common) | Holz, Stufe 3 | 110, 76, 46 |
| Guard (Rare) | Eisen, Stufe 4 | 92, 112, 140 |
| King (Epic) | Messing/Gold, Stufe 5 | 214, 170, 64 |
| Vampire (Vampiric) | Blutrot, Stufen 3 und 5 | 150, 20, 30 bis 200, 30, 40 (pulsiert) |

Abweichung: Die dunklen Bänder der Kistenplatzhalter im Code (56, 44, 36; 52, 58, 70; 140, 100, 36; 40, 10, 14) liegen nicht in der Palette. Sie gehören dem Platzhalter ohne Modell; die Kistenmodelle bleiben ohnehin unverändert (Regel 4).

**Figuren und Gegenstände** müssen sich vom Stein abheben:

- Untote: **kränklich, kalt, etwas heller als die Wand** (Haut um 124, 132, 112).
- **Rot ist reserviert** für Blut, Treffer, Gefahr (Blitz bei kritischem Treffer 230, 40, 50; der normale Treffer-Blitz ist fast weiß) und die höchste Stufe *Vampiric* (blutrot, pulsierend). Dazu kommt der Rand des Blitzes, der kurz vor einem Angriff in jedem Auge eines Gegners aufscheint (Blutrot 225, 58, 48 um einen Kern aus Messing/Gold 238, 228, 160; hart, ohne Schein). Kein Rot als bloße Zierde.
- **Warmes Licht** (Gelb, Orange) gehört der Laterne und allem, was der Spieler haben will.
- **Licht hat immer eine sichtbare Quelle** (der Mensch am 24.12.2026, Issue [#1409](https://github.com/flubby2222/silver-and-ash/issues/1409): „Licht sollte immer auch eine Quelle haben.“). *Auslegung der Leitung:* Jede feste Lichtquelle gehört zu einem sichtbaren Stück (Fackel, Kerze, Kohlebecken, Kamin), und das Licht sitzt an dessen Flamme. Kein Licht ohne Modell, auch nicht am Kistenplatz. Geht die Flamme aus oder zerbricht das Stück, geht das Licht aus. Ausnahme ist die Laterne des Jägers: Er trägt sie, sie ist in der Ich-Sicht nicht zu sehen.
- **Silber** – hell, kühl, fast weiß – gehört dem Jäger und seinen Waffen.
- **Die vier Stufen von Ausrüstung und Kisten haben eigene Farben** (Tabelle oben). Lies sie im Code nach, bevor du Kisten oder Beute gestaltest, und verwende sie für nichts anderes.

## Form

- **Silhouette zuerst.** Jede Figur braucht einen Umriss, den man von den anderen unterscheidet.
- **Menschen bleiben Menschen.** Ein Untoter, der einmal ein Mensch war, hat die Proportionen eines Menschen: Schultern, Brustkorb, Becken, Gelenke an der richtigen Stelle. Unheimlich wird er durch Auszehrung, Haltung und Asymmetrie, nicht durch Tierformen.
- **Ausgemergelt heißt Knochen unter Haut, nicht Strichfigur.** Rumpf und Schultern behalten Masse.
- **Kopf klein halten:** bei menschlichen Figuren höchstens ein Sechstel bis ein Siebtel der Körperhöhe. Große Köpfe wirken niedlich.
- **Mindestens zwei Asymmetrien** je Untotem (Kopfneigung, ungleiche Arme, schiefer Kiefer, ungleicher Saum).
- **Lesbarkeit im Kampf geht vor Schönheit.** Der Kopf ist bei Ghul und Gorm eine eigene Trefferzone: Je nach Fernwaffe macht ein Treffer dort mehr Schaden. Die Faktoren stehen in `Balance` und ändern sich mit dem Balancing; heute sind es beim Ghul dreifach für Pistole und Rifle und kein Bonus für die Blunderbuss, bei Gorm 1,5-fach für alle drei. Der Kopf muss deshalb klar abgesetzt und erkennbar sein. Die Fledermaus hat keine Kopfzone.
- **Die Ankündigung ist die wichtigste Haltung.** Zwischen Ruhe und Ausholen muss die Silhouette deutlich wechseln (beim Ghul: von niedrig und breit zu hoch und schmal).
- **Modell und Trefferkörper passen zusammen, und das Spiel gibt vor.** Die Maße stehen in `BodySizes` im Core; die Kopfzone des Ghuls ist dort nach dem heutigen Platzhalter bemessen. Das Modell legt Körper und Kopf in diese Maße. Passt eine Gestalt nicht hinein (zum Beispiel ein Kopf an langem Hals), ändert der Designer nichts stillschweigend, sondern schlägt in den Notizen neue Maße vor. Darüber entscheidet die Leitung, weil es das Spiel verändert; umgesetzt wird es von einer Code-Sitzung.
- **Kein Beschlag auf einer Fuge, die nicht mehr aufgeht** (Urteil des Menschen am 2026-11-21, Issue #543: das eiserne Querband unter dem Kopffeld der Türen stammte aus der Zeit, als nur der untere Teil aufging). Ändert sich, wie ein Teil sich bewegt, fallen Bänder, Leisten und Füllstücke weg, die nur die alte Trennung verdeckt haben; das Material läuft durch.

**Raum-Bausteine:** Bogenarten, Wand in drei Zonen, Profile und die Maße von Wandpfeiler, Säule, Deckenbogen, Nische und Türrahmen stehen in der [Formenlehre Gotik](formenlehre-gotik.md) und sind für alle Bausteine verbindlich.

- **Wandbänder bleiben schlicht; Spitzbögen gehören den Bausteinen** (Urteil des Menschen am 2026-11-21 zur Probe der Wandzonen, Issue [#282](https://github.com/flubby2222/silver-and-ash/issues/282): „Alles a“). Sockel und Abschluss der Wand sind der Quader-Sockel mit Fase und das glatte Gesims; der Spitzbogenfries wird nicht gebaut. Spitzbögen tragen Türrahmen, Deckenbogen und Nische, nie die Wandfläche.

Hintergrund mit Quellen: [Grundlagen Grafik](grundlagen-grafik.md), Abschnitte 3 und 4 und der Nachtrag d. Verbindlich sind nur die Regeln in diesem Dokument.

## Vom Modell ins Spiel

Vorschlag des Grafikdesigners, von der Leitung angenommen; der Einbau im Code steht noch aus und kann Einzelheiten ändern:

- **Format:** glTF binär (`.glb`). Raylib lädt es ohne Zusatzpaket.
- **Achsen und Einheit:** in der Datei wie im Spiel – x seitlich, y oben, z vorn, eine Einheit ist ein Meter.
- **Ursprung:** zwischen den Füßen auf dem Boden. Jedes bewegliche Teil trägt seinen Drehpunkt.
- **Ablage:** `assets/models/<name>.glb`, Erzeuger-Skript `tools/models/<name>.py`, Namen auf Englisch.
- **Einbau:** wie Raylib die Teile und Drehpunkte lädt und wie die Farben ankommen (sRGB-Werte der Textur unverändert, Licht als Faktor darauf), steht in [`docs/modelle.md`](../modelle.md). Jedes bewegliche Teil ist ein eigener, nicht verschachtelter Knoten mit einem Mesh aus einem Primitiv.

Figuren hängen im Spiel hinter einer austauschbaren Schnittstelle (z. B. `IGhoulView` in [`GhoulViews.cs`](../../src/SilverAndAsh.Game/Rendering/GhoulViews.cs)). Jede Datei unter `assets/` bekommt eine Zeile in `assets/HERKUNFT.md` (Datei, Skript, Datum); die Datei wird mit dem ersten integrierten Stück angelegt.

## Breite Waffen in der Ich-Sicht

Regel aus der Pflockarmbrust (Issue #793, Abnahme der Probe „A Eisenwinde“ aus Issue #203). Die Probe backt ihre Maße für die Probe-Ansicht ein (1,8 × 0,72 = 1,3); in der Ich-Sicht war die Armbrust damit größer als das Bild und rechts angeschnitten.

- **Eine Waffe, die breiter ist als die Pistole, wird beim Backen verkleinert.** Der Erzeuger wählt einen eigenen Maßstab (`SHRINK`, bei der Armbrust 0,42 statt 0,72), die Form bleibt die der abgenommenen Probe. Die Probe selbst wird nicht verändert, das Skript prüft sie weiter Byte für Byte.
- **Maßstab nach dem Bild, nicht nach der Zahl:** Die Waffe liegt mit allen Teilen im Bildrand (bei Ruhe, Schuss und Nachladen), die Spitzen eines breiten Bogens dürfen nicht angeschnitten sein. Der Test `StakeCrossbowPoseTests` prüft die Reichweite aller Dreiecke, das Foto `--photo crossbow-loaded` den Rand.
- **Die Hand rückt nach innen, nicht die Waffe nach vorn:** Der Griff sitzt weiter links (x = 0,125); die Waffe wird nicht tiefer ins Bild geschoben, damit sie nicht in Wände schneidet.
- **Zwei Haltungen statt einer Verformung:** gespannt und entspannt sind zwei Dateien mit denselben Knoten; das Spiel tauscht sie, statt ein Netz zu biegen. Bewegliche Teile (Kurbel, Pflock) sind eigene Knoten.
- Maßstab, Griff und Haltung sind vorläufig, bis der Mensch im Spieltest urteilt.

## Waffen in der Ich-Sicht: Richtlinien für die Platzierung

**Vorläufig bis zum Urteil des Menschen im Spieltest.** Regeln aus den sieben Runden der Hunting Axe (Issue #986, Urteile in [`abnahmen.md`](abnahmen.md)); sie gelten **nur für Waffen, die aufrecht in der Faust gehalten werden**, denn alle Urteile des Menschen stammen von einer solchen Nahkampfwaffe. Für die anderen Halteklassen (siehe unten) sind sie nicht belegt: Der Check gibt dort den Messwert aus und schreibt „nicht belegt – Urteil offen“, das ist kein Durchfall. Die Grenzen liegen so, dass jede vom Menschen abgelehnte Stufe an der Regel scheitert, die er genannt hat, und die angenommene Stufe G1 besteht. Der Check ist `python tools/waffenhaltung_pruefen.py` (Issue #1067): Er misst am Foto, in der Mitte des Bildes liegt das Fadenkreuz (427, 240) im Bild von 854 × 480. Die Szenen `rest-*` liefern die Fotos ([`foto-skript.md`](../foto-skript.md)), die Waffe wird als Unterschied zum Foto `rest-world` (ohne Hände) und zu einem Referenzfoto derselben Hand herausgelöst. Bei Nahkampfwaffen ist das Referenzfoto die eigene Szene `rest-sleeve-*` (gleicher Ärmel, gleiche Lage, aber ohne Waffe; Issue #1077), sodass die Messwerte einer Waffe nie vom Foto einer anderen abhängen; bei den Fernwaffen ist es weiter das Foto einer anderen Fernwaffe in der rechten Hand.

| Nr. | Regel | Messgröße | Grenze | Herkunft (Stufe, Urteil sinngemäß) |
|---|---|---|---|---|
| 1 | Die Waffe ist nicht zum Fadenkreuz geneigt. | Abstand des nächsten Waffenpixels zur Bildmitte | mindestens 12 px | Runde 2, Stufe A (0,7 px): Axt zeigt zum Fadenkreuz. G1: 84,8 px. Dieselbe Grenze wie `AxeInFistTests` |
| 2 | Die Waffe wird wie in der Faust gehalten, der Stiel steht aufrecht. | Oberkante der Waffe im Bild (y von oben) | höchstens y = 80 | Runde 3, Stufe C3 (y = 114): „Jetzt noch 90 Grad nachoben anwinkeln (als hielte man sie in der Faust)“. Ab D1 reicht der Kopf bis y = 0 |
| 3 | Die Waffe sitzt weit genug vorn: Sie ist nicht von der oberen Bildkante abgeschnitten. | Breite der Waffe in der obersten Pixelzeile | höchstens 120 px | Runde 4, D2 (412 px) und D1 (193 px): „die axst muss aber weiter nach vorne“; E1 (351 px) nicht gewählt. E2: 28 px, G1: 35 px. Dieselbe Grenze wie in `AxeInFistTests` (Überstand oben unter 120 px) |
| 4 | Die Bildmitte bleibt frei. | Abstand des nächsten Waffenpixels zur Mittelspalte (x = 427) | mindestens 15 px (vorläufig) | Runde 5, E2 (0,5 px): „die axt ragt mir in der einstellung aber u weit in die mitte des bildes“. Runde 6, F1 (15,5 px): „Der abstand bei F1 ist besser“. Die Urteile tragen nur eine Grenze zwischen 0,5 px (E2 abgelehnt) und 15,5 px (F1 gelobt); die 15 px sind eine vorläufige Festlegung der Leitung, kein Urteil des Menschen. G1 wurde bei 61,5 px angenommen |
| 5 | Der Stiel läuft in Linie mit der Hand. | Neigung der Achse vom untersten zum obersten Waffenende gegen die Senkrechte, positiv = Spitze nach rechts | −15 bis 0 Grad | Runde 6, F1 (+7,0): „der Griff ist allerdings nicht in line mit wo die hand wäre“; Runde 7, G1 (−6,5) angenommen, G2 (−19,4) nicht gewählt |
| 6 | Die Waffe ragt nicht in Wände. | Reichweite des Modells vor dem Auge in Metern | höchstens 0,299 m | nur als Core-Test (`FirstPersonReachTests`, G1: 0,2987 m), im Bild nicht messbar |

**Ausnahme Jagdaxt mit Faust (Issue #1541):** Der Mensch hat die Ruhehaltung mit der echten Hand abgenommen (#1064, Runde 13 und 14: „Bin sehr zufrieden damit, wie die hand die axt hält“, „Bis auf das überschüssige glied am daumen passt alles“). Sie verletzt Regel 2 (Oberkante bei y = 115 statt höchstens 80) und Regel 5 (+6,4 Grad statt −15 bis 0). Die Abnahme geht vor: Für die Jagdaxt gelten y ≤ 125 und −15 bis 10 Grad (Tabelle `ABGENOMMEN` in `tools/waffenhaltung_pruefen.py`), für jede andere Waffe bleiben 80 und −15 bis 0. Grund: Die beiden Grenzen stammen aus der Zeit ohne Hand; „in der Faust gehalten“ und „in Linie mit der Hand“ sieht man jetzt an der Hand selbst.

Was die Regeln nicht leisten:

- **Regel 5 ist die dünnste:** Eine angenommene Stufe (G1) und zwei abgelehnte beiderseits legen nur das Band −15 bis 0 Grad fest, und die Hand war damals noch kein Modell. Seit #1541 gibt es für die Axt eine echte Faust; dass der Stiel durch sie läuft, prüft `AxeInFistTests`.
- **Geltung:** Alle Regeln 1 bis 5 gelten nur für die Klasse „aufrecht“. Regel 2 und 5 beschreiben ausdrücklich den aufrechten Stiel. Bei Regel 1, 3 und 4 ist belegt: Axt E2 abgelehnt (0,5 px), G1 angenommen (61,5 px); die Grenzen 12 px und 120 px stammen aus der Axt und den Core-Tests dazu, die 15 px aus der vorläufigen Festlegung der Leitung (die Core-Tests verlangen weiter 50 px, siehe unten) und sind für andere Klassen nicht belegt. Eine mittig angelegte Fernwaffe liegt naturgemäß unter dem Fadenkreuz: Für die Klasse „mittig“ gilt Regel 4 nicht. Das ist eine Festlegung der Leitung aus dem Urteil vom 2026-12-09, kein Urteil über die Klasse: Der Mensch hat nur die quer über die Bildmitte reichende Armbrust beurteilt („Die armbrust ist unproblematisch“, zum Bild „Passt so“). Der Check schreibt dort „gilt nicht (Festlegung der Leitung nach Urteil 2026-12-09)“. Die Wurfmesser (Klasse seitlich) nannte er am selben Tag „zu weit in der mitte“, die Korrektur kommt erst mit der Überarbeitung der Waffenmodelle (#998); der Check lässt sie bei „nicht belegt“, kein Durchfall. Die Armausrichtung insgesamt (die Arme zeigen in der Ruhehaltung zu stark auf die Bildmitte) ist Sache von Issue #1069; an Armen und Waffen ändert dieser Abschnitt nichts. Regel 6 ist technisch und gilt für alle Waffen.
- **Regel 4 ist eine Festlegung der Leitung:** Der Mensch nannte den Abstand bei F1 (15,5 px) „besser“ als bei E2 (0,5 px), nahm F1 aber wegen des Griffs nicht an. Seine Urteile tragen daher nur eine Grenze zwischen 0,5 und 15,5 px; die Leitung hat 15 px gesetzt, damit F1 an Regel 4 besteht und nur an Regel 5 scheitert. Angenommen wurde G1 mit 61,5 px. Ob 15 px dem Menschen reichen, entscheidet der Spieltest.
- **Abweichung von den Core-Tests:** Die Tests messen die Projektion der Dreiecke ohne Hand und Ärmel (Abstand 84,7 px, Mittelspalte 61,4 px, Überstand 118 px nur an der Spitze), der Check misst die gerenderten Pixel, also auch den Griff. Die Messwerte für G1 (84,8 und 61,5 px) liegen deshalb um etwa 0,1 px daneben (Pixelmitte statt Ecke); die Oberkante zählt hier als Breite in der obersten Zeile (35 px) statt als Überstand der Spitze (118 px), die Grenzen 12 px und 120 px sind gleich. Bei Regel 4 weicht die Grenze ab: `AxeInFistTests` verlangt an der Mittelspalte weiter mindestens 50 px (die Axt hat 61,1 px), der Check nur die vorläufigen 15 px.
- **Stufe R1** (30 Grad, Kopf links) ist als Gegenprobe nur ungefähr nachgestellt (Drehung −30 Grad), die Konstanten der ersten Runde sind nicht mehr bekannt; der Mensch hat dort die Richtung bemängelt, was keine der Regeln misst.

### Armnorm: Der Arm steht fest, die Hand dreht sich (Issue #1661)

Urteile des Menschen: „Der arm selbst soll eine Ähnliche, wenn nicht die Gleiche haltung wie in der Vorherigen version haben. Dafür müssen wir auch irgendwie eine Norm festlegen.“ und „Die Position der Hand sollte am besten so bleiben“; schon zur Axt (2026-12-09, #1064): „Die hand drehen. Nicht den arm...“.

- **Wer Hand oder Waffe ändert, dreht die Hand, nicht den Arm.** Das Handgelenk beugt sich in der Manschette; Richtung des Unterarms, Drehung des Ärmels und die Stelle, an der er das Bild verlässt, bleiben.
- **Eine neue Armhaltung braucht die Abnahme des Menschen**, erst danach einen neuen Eintrag in der Norm. Die Toleranz wird nie für eine Waffe geweitet.
- **Eine Quelle:** [`armnorm.json`](armnorm.json) nennt je Waffe Richtung (Gier, Nick), Drehung (Rolle), Lage der Manschette und Austritt am Bildrand, dazu das Urteil, auf dem der Wert beruht. Daran messen der Core-Test `ArmNormTests` (alle Waffen, eine Waffe ohne Eintrag ist rot) und `python tools/waffenhaltung_pruefen.py --ordner <fotos>` (am Foto: Austritt am Bildrand, bei Nahkampfwaffen auch der Kasten der Manschette).
- **Toleranz: 2 Grad und 4 px** (im Bild von 854 × 480). Beim Gehen wippen die Hände ohnehin um etwa 6 px; 2 Grad verschieben den Rand der Manschette (rund 110 px vom Drehpunkt) um knapp 4 px.
- **In der Bewegung** hat der Ärmel der Silberklinge eine eigene Haltung je Phase (`BladeThrust`); `BladeSleeveTests` prüft jeden Tick des Stichs auf Durchstiche, Beugung und Sprünge.

### Halteklassen

Benannt nach dem, was die Fotos der Ruhehaltung (`rest-*`) zeigen; die Tabelle `ALLE` in `tools/waffenhaltung_pruefen.py` ordnet jede Waffe zu.

| Klasse | Was das Foto zeigt | Waffen | Urteile des Menschen |
|---|---|---|---|
| aufrecht | Nahkampfwaffe links, Stiel steht aufrecht in der Faust, Kopf oben | Hunting Axe, Club, Whip | Axt: ja, sieben Runden; Club und Whip: Haltung in der Faust am 2026-12-23 abgenommen („Ja, beide passen“, #1379) |
| schraeg | Nahkampfwaffe links, schräg nach oben zur Bildmitte geführt | Silver Blade | keine |
| seitlich | Fernwaffe rechts, waagerecht an der rechten Seite geführt | Pistol, Rifle, Blunderbuss, Throwing Knives | keine |
| mittig | Fernwaffe rechts, quer angelegt, reicht über die Bildmitte | Stake Crossbow | ja, nur zur Lage der Armbrust (2026-12-09): „Passt so“; Regel 4 gilt hier nicht (Festlegung der Leitung daraus) |

Alle Waffen in der Ruhehaltung (Messwert je Regel; „ok“ = Messwert innerhalb der Grenze, bei den Klassen ohne Beleg nur zur Information; „n.b.“ = nicht belegt, Urteil offen; „gilt nicht“ = Festlegung der Leitung aus dem Urteil vom 2026-12-09, dass die Regel für die Klasse nicht gilt (der Mensch hat nur die Armbrust beurteilt); „bestanden“ = Regel gilt und ist erfüllt). Verletzt ist bei keiner der neun Waffen eine geltende Regel:

| Waffe | Klasse | 1 Fadenkreuz (px) | 2 Oberkante y | 3 Breite oben (px) | 4 Mittelspalte (px) | 5 Achse (Grad) |
|---|---|---|---|---|---|---|
| Hunting Axe (mit Faust, #1541) | aufrecht | 62,9 bestanden | 115 bestanden (eigene Grenze 125) | 0 bestanden | 61,5 bestanden | +6,4 bestanden (eigene Grenze 10) |
| Silver Blade | schraeg | 48,4 n.b. | 222 n.b. | 0 n.b. | 47,5 n.b. | +9,8 n.b. |
| Club (mit Faust, #1379) | aufrecht | 117,1 bestanden | 84 bestanden (Ausnahme, eigene Grenze 90) | 0 bestanden | 99,5 bestanden | +6,1 bestanden (Ausnahme, eigene Grenze 10) |
| Whip (mit Faust, #1379) | aufrecht | 108,5 bestanden | 57 bestanden | 0 bestanden | 97,5 bestanden | +6,8 bestanden (Ausnahme, eigene Grenze 10) |
| Pistol | seitlich | 72,7 n.b. | 278 n.b. | 0 n.b. | 56,5 n.b. | −30,9 n.b. |
| Rifle | seitlich | 68,8 n.b. | 257 n.b. | 0 n.b. | 63,5 n.b. | −47,9 n.b. |
| Blunderbuss | seitlich | 48,7 n.b. | 241 n.b. | 0 n.b. | 40,5 n.b. | −40,2 n.b. |
| Throwing Knives (Hand B, #1459) | seitlich | 33,4 n.b. | 143 n.b. | 0 n.b. | 7,5 n.b. | −35,8 n.b. |
| Stake Crossbow | mittig | 100,3 n.b. | 281 n.b. | 0 n.b. | 0,5 gilt nicht | +33,2 n.b. |

**Ausnahmen für Keule und Peitsche (#1379), vorläufig von der Leitung.** Beide gehören zur Klasse „aufrecht“, überschreiten aber je eine allgemeine Grenze, wie die Axt vor ihnen: Die Oberkante der Keule liegt bei y = 84 (Regel 2: höchstens 80, für sie gilt 90), und beide neigen sich mit der Faust nach rechts, die Keule um 6,1 und die Peitsche um 6,8 Grad (Regel 5: höchstens 0 Grad, für beide gilt 10 wie bei der Axt). Beleg: Der Mensch hat genau diese Haltung am 2026-12-23 abgenommen („Ja, beide passen“). Die Ausnahmen gelten nur für die beiden genannten Waffen (`ABGENOMMEN` in `tools/waffenhaltung_pruefen.py`).

### Offene Urteile für den Spieltest

Für diese Fälle misst der Check, hat aber keine Grenze, die ein Urteil des Menschen trägt (Messwerte der Ruhehaltung im aktuellen Stand):

- **Regel 1 (Fadenkreuz), 3 (Oberkante) und 4 (Mittelspalte) für schraeg, seitlich und mittig.** Kritisch sind Regel 4 bei Silver Blade (47,5 px), Blunderbuss (40,5), Throwing Knives (7,5; der Griff eines Vorratsmessers) und Stake Crossbow (0,5 px, kreuzt die Mittelspalte; Urteil 2026-12-09 zur Armbrust: „Passt so“; Regel 4 gilt für die Klasse nach Festlegung der Leitung nicht); ob die Mitte bei den übrigen Klassen frei bleiben muss, ist offen, nur die Wurfmesser nannte der Mensch „zu weit in der mitte“.
- **Regel 2 und 5 für schraeg, seitlich, mittig:** Ob es für diese Klassen eine eigene Regel zur Neigung gibt (Achse Silver Blade +9,8 Grad, Pistol −30,9, Rifle −47,9, Blunderbuss −40,2, Stake Crossbow +33,2, Throwing Knives −5,1), ist offen.
- Die Klassen selbst sind eine Einteilung des Codes nach den Fotos, kein Urteil des Menschen.

Gegenprobe der Axt-Stufen (Messwerte der Regeln 1 bis 5 mit Grenze 15 px für Regel 4; fett = Regel verletzt). Herkunft der Messung: **neu** = in dieser Runde mit dem Check am Foto der Stufe gemessen (C3, D2 und E2 auch vom Tester, F1 und G1 auch vom Reviewer und vom Tester, jeweils mit denselben Werten); **erste Messung** = nur beim Bau des Checks gemessen, seither nicht wiederholt (F2 und G2 hat der Reviewer nachgemessen); **nachgestellt** = die Konstanten der Stufe sind nicht mehr bekannt, das Foto ist ein Nachbau:

| Stufe | 1 Fadenkreuz | 2 Oberkante y | 3 Oberkante Breite | 4 Mittelspalte | 5 Achse | Herkunft der Messung | Urteil des Menschen |
|---|---|---|---|---|---|---|---|
| A | **0,7** | **123** | 0 | **0,5** | −9,0 | nachgestellt (der Designer meldete damals 0,0 px, der Check misst am Nachbau 0,7 px) | geneigt zum Fadenkreuz (Regel 1) |
| C3 | 47,8 | **114** | 0 | 33,5 | −11,4 | neu | 90 Grad aufrichten (Regel 2) |
| D1 | 25,5 | 0 | **193** | **0,5** | **+19,1** | erste Messung | keine von beiden |
| D2 | 42,1 | 0 | **412** | **0,5** | **+12,8** | neu | weiter nach vorn (Regel 3) |
| E1 | 28,5 | 0 | **351** | **0,5** | −10,7 | erste Messung | nicht gewählt |
| E2 | 21,5 | 0 | 28 | **0,5** | **+11,5** | neu | ragt in die Mitte (Regel 4) |
| F1 | 55,8 | 0 | 30 | 15,5 | **+7,0** | neu | Griff nicht in Linie (Regel 5) |
| F2 | 97,3 | 0 | 36 | 66,5 | **+7,5** | erste Messung, vom Reviewer bestätigt | nicht gewählt |
| G2 | 111,7 | 0 | 38 | 100,5 | **−19,4** | erste Messung, vom Reviewer bestätigt | nicht gewählt |
| G1 | 84,8 | 0 | 35 | 61,5 | −6,5 | neu | angenommen |

Beim Abgleich hängen mehrere Stufen an mehr als einer Regel (A an 1, 2 und 4 zugleich; D2 an 3, 4 und 5); jede genannte Regel greift an der Stufe, die der Mensch dazu geäußert hat. Ausnahme ist F1: Mit der vorläufigen Grenze von 15 px besteht F1 Regel 4 und scheitert nur an Regel 5, wie es dem Urteil entspricht. Neue Waffen messen sich mit dem Check, bevor ein Probestück zum Menschen geht; ein Wert außerhalb der Grenze ist ein Grund zur Rückfrage, kein Beweis eines Fehlers.

## Prüflisten vor dem Einbau (angenommen am 2026-12-10, Issue #997)

**Angenommen am 2026-12-10** (Urteil des Menschen, wörtlich unter „Regeln für Modelle“). Die Listen ersetzen keine Regel, sie sammeln sie je Modellart an einer Stelle. **Eine Grenze steht nur einmal:** Wo sie schon in „Regeln für Modelle“, „Farben“, „Form“ oder in einer gelernten Regel steht, nennt die Liste die Quelle und wiederholt den Wert nicht; wer eine Grenze ändert, ändert sie dort. Dreiecks- und Texturgrenzen darin sind **Richtwerte** (Absatz unter „Regeln für Modelle“); die als „Wert offen“ und „Vorschlag, keine Regel“ gekennzeichneten Stellen bleiben Vorschläge. Ein Modell kommt erst ins Spiel, wenn **jede Zeile seiner Liste** mit Ja beantwortet ist oder die Abweichung mit Grund im PR steht (wie bei den Ausnahmen in „Regeln für Modelle“); über einen Richtwert hinaus genügt der Grund nicht, dafür braucht es die vorherige Zustimmung des Menschen.

Spalte *Messung*: ein Skript aus `tools/` (mit Namen), **von Hand** (Bild ansehen, Datei lesen) oder **Werkzeug fehlt** (kein Skript gefunden; Vorschlag am Ende dieses Abschnitts). *Wert offen* heißt: Weder Art-Bible noch ein Urteil des Menschen nennt eine Grenze; der Vorschlag steht dann getrennt darunter und ist **keine Regel**. Alle Zahlen zum Bestand sind am 2026-12-10 an den Dateien in `assets/models/` nachgemessen (Dreiecke aus den Indexlisten der `.glb`, Farben mit `textur_pruefen.py`); Gesamtmaße von Dateien mit mehreren Knoten sind so nicht messbar (die Netze liegen um ihren Drehpunkt), deshalb stehen für sie keine Maße da.

### Gilt für jede Modellart

| Nr. | Punkt (Ja/Nein oder Zahl) | Grenze | Quelle | Messung |
|---|---|---|---|---|
| A1 | Rundum geschlossen: jede Kante gehört zu genau zwei Dreiecken, keine Lücke zwischen Teilen | ja | Regel 21 | `python tools/models/check_closed.py <datei.glb>` (Exit 1 bei offener Kante); Kanten mit mehr als zwei Flächen meldet das Skript in der Ausgabe, lässt sie aber durch (Exit 0), geprüft ist „genau zwei“ also nur für offene Kanten, nicht nach oben (Bestand: Bosstor-Rahmen, Türflügel) |
| A2 | Bewegliche Teile sind eigene, nicht verschachtelte Knoten mit einem Mesh aus einem Primitiv, nicht gedreht oder skaliert; der Knoten trägt den Drehpunkt; keine Vertex-Farben | ja | „Vom Modell ins Spiel“, [`docs/modelle.md`](../modelle.md) | Der Lader `TexturedModel` lehnt Abweichungen ab (beim Laden im Spiel); sonst von Hand |
| A3 | Format `.glb`, Achsen x seitlich, y oben, z vorn, Einheit Meter; Figuren blicken nach +z | ja | „Vom Modell ins Spiel“ | von Hand (Werkzeug fehlt) |
| A4 | Textur ungefiltert, ohne Mipmaps, kein Dithering in der Textur (Ausnahmen: Frostscheibe, Bodenschein der Beute; die Schicht auf dem Stein rechnet der Shader, sie steht in keiner Textur) | ja | „Regeln für Modelle“ (Filterung, Dithering) | von Hand; den Filter stellt das Spiel auf `Point` |
| A5 | Textur nutzt nur Farben der Hauptpalette (die Zusatzreihe Haarbraun zählt dazu); **Waffen nur die Farben der Waffenpalette** (Palettenregel 10), nicht die der Hauptpalette | 0 fremde Farben; gilt für neue und überarbeitete Modelle. Ausnahmen: Palettenregel 4 (Spielfigur, Ärmel, Gegner und Kisten bleiben unverändert), Palettenregel 7 (Türflügel behalten ihre Farben), Regel 27 (Fallgitter, Kisten und die Katakomben-Auswahl „Eisen 1–3“ bleiben, wie sie sind), Palettenregel 9 (lose Einrichtung nimmt die Prop-Palette, vorläufig; prüfen mit `--palette <palette.json>`). Waffen ohne die Waffenpalette stehen namentlich im Test `WeaponPaletteTests` | Regel 33, „Farben“ | `python tools/models/textur_pruefen.py <png> --groesse <n> --max-farben <n>`, Waffen mit `--waffe` (Exit 1 bei Verstoß) |
| A6 | Eine Fläche bleibt in einer Rampe; Akzentreihen nur auf kleinen Flächen mit Zweck | ja; nicht für lose Einrichtung (Palettenregel 9, vorläufig) | „Farben“, Regeln 2 und 3 | von Hand (Werkzeug fehlt) |
| A7 | Gebackene Schattierung (AO, Schlagschatten, Lichtkanten, dunklere Säume), keine Körnung unter 2 × 2 Texel; das Vergleichsbild ohne und mit Schattierung liegt dem PR bei | ja | Regel 33 | von Hand am Vergleichsbild; Bausteine `ao_ecken`, `schlagschatten_ecken`, `schattieren` in `tools/models/textur_bausteine.py` |
| A8 | Keine sichtbare Durchdringung: Teile überlappen sich dort, wo sie zusammenstoßen (Regel 21); hinter dem Deckel der Manschette dürfen die Stümpfe eines Handmodells ineinanderstecken (Regel 30). Kein Teil sticht durch Manschette oder Ärmel; Stücke in einer Hand durchdringen sich vor dem Deckel nicht (Regel 30). Ausnahme: Kontaktfläche zwischen Hand und gehaltenem Gegenstand | belegt nur: 0 Dreieckspaare für Stück gegen Ärmel (Deckel ausgenommen) und für Stücke in einer Hand vor dem Deckel; für die Teile einer Figur **Wert offen** (siehe unten) | Regel 21, Regel 30, Urteil zum Jäger Runde 18 („Auchte auf Clipping“, Tippfehler im Original) | `tools/models/durchdringung_pruefen.py`, `abstand_pruefen.py`, gesammelt `figur_pruefen.ps1` (Figuren mit Paarliste); nach dem Bau bewegte Teile: `durchdringung_check.py`. Exit-Codes: `durchdringung_pruefen.py` und `abstand_pruefen.py` enden auch bei „durchdringt“ mit Exit 0, das Urteil steht nur in der Zeile ERGEBNIS; nur `figur_pruefen.ps1` endet dann mit Exit 1 |
| A9 | Kein Beschlag auf einer Fuge, die nicht mehr aufgeht; kein Bauteil ragt ohne Zweck in eine Öffnung | ja | „Form“ (Urteil 2026-11-21), Regel 26 | von Hand |
| A10 | Das Skript erzeugt Geometrie, UVs, Textur und Bilder allein (Vorschlag, keine Regel: ein zweiter Lauf gibt dasselbe Ergebnis) | **Wert offen** (Vorschlag unten) | „Regeln für Modelle“ (Herkunft: ein Skript je Stück, nichts heruntergeladen); keine Regel verlangt einen gleichen zweiten Lauf | `python tools/models/glb_vergleichen.py lauf1.glb lauf2.glb` vergleicht den Binärteil (Ecken, Indizes, UVs) Byte für Byte und das JSON ohne Bildnamen, nicht die ganze Datei (Exit 0 = gleich) |
| A11 | Eintrag in `assets/HERKUNFT.md` (Datei, Skript, Datum) für `.glb` und `.png` | ja | „Vom Modell ins Spiel“ | von Hand; nur die Look-Tests mancher Bausteine (etwa `DoorFrameLookTests`) prüfen den Eintrag, für Gegner, Waffen und Drops **Werkzeug fehlt** |
| A12 | Vor dem ersten Entwurf den Bestand angesehen; das Probeblatt zeigt das Stück im selben Maßstab neben mindestens zwei Bestandsmodellen derselben Art; verglichen wird mit den zuletzt entworfenen Modellen der Kategorie, der Jäger scheidet als Vorlage aus (Richtwert-Absatz unter „Regeln für Modelle“) | ja | Regel 29 | von Hand; `tools/rundum-blatt.py --vergleich` rendert alt neben neu |
| A13 | Probeblatt nach „Was ein Probestück zeigen muss“ (vier Ansichten, Spielbedingungen aus 2, 4 und 10 m, Textur als Bild, Notizen) | ja | dieses Dokument | von Hand; `tools/rundum-blatt.py` liefert die Ansichten |
| A14 | Bewegung und Effekt dem Menschen als Film zeigen, nicht nur als Standbild | ja | Regel 31 | von Hand; `tools/models/drehfilm.py` |

**Wert offen (A8, A10):** A8: Für die Teile einer Figur nennt weder Art-Bible noch ein Urteil eine Zahl an Dreieckspaaren; Regel 21 verlangt das Überlappen an Stoßstellen, also sind Paare dort gewollt (am Ghul gemessen am 2026-12-10, `durchdringung_pruefen.py`: Kopf gegen Rumpf 12 Dreieckspaare, Kopf, Kiefer, Oberarm und Oberschenkel gegen Rumpf 190; der Ghul ist angenommen). *Vorschlag, keine Regel:* keine sichtbare Durchdringung; geprüft werden die Paare, die nicht zusammenstoßen sollen (Haar gegen Kragen, Stück gegen Ärmel), nicht die Stoßstellen. A10: *Vorschlag, keine Regel:* Ein zweiter Lauf des Skripts ergibt dasselbe Ergebnis, belegt mit `glb_vergleichen.py` (Exit 0).

### Gegner

Maßstab laut Art-Bible: der Ghul aus Probestück 3; seither angenommen sind starker Ghul, Fledermaus, Gorm, Armbrust-Skelett und Gruftwächter.

| Nr. | Punkt | Grenze | Quelle | Messung | Bestand (nachgemessen) |
|---|---|---|---|---|---|
| G1 | Dreiecke, normaler Gegner | Richtwert: 800 bis 1 200 | „Regeln für Modelle“ | `blender --background --python tools/models/dreiecke_zaehlen.py -- <glb>` | Ghul 1 024, starker Ghul 1 096, **Fledermaus 680**, **Armbrust-Skelett 1 288** (beide außerhalb, siehe PR-Text) |
| G2 | Dreiecke, großer Gegner und Boss | Richtwert: 2 000 bis 4 000 | „Regeln für Modelle“ | wie G1 | Gorm 2 400, Gruftwächter 2 992 |
| G3 | Etwa ein Viertel der Dreiecke in Kopf und Hände | „etwa ein Viertel“ | „Regeln für Modelle“ | `dreiecke_zaehlen.py` mit Gruppen nach Namensanfang (`… -- figur.glb head hand`) | nicht nachgemessen |
| G4 | Textur: eine je Figur, 128 × 128, höchstens 32 Farben | Richtwert: ja | „Regeln für Modelle“ | `textur_pruefen.py <png> --groesse 128 --max-farben 32` | alle Gegner 128 × 128; **Gorm hat drei Texturen** (`gorm_body`, `gorm_body_phase2`, `gorm_limbs`); **Armbrust-Skelett und Gruftwächter haben je zwei** (`*_rest`, `*_announce`) |
| G5 | Kopf mindestens ein Achtel der Texturfläche | 1/8 | „Regeln für Modelle“ | von Hand am UV-Bild (`textur_bausteine.py` gibt das UV-Layout als Bild aus); Werkzeug zum Messen fehlt | nicht nachgemessen |
| G6 | Kopf bei menschlichen Figuren höchstens ein Sechstel bis ein Siebtel der Körperhöhe | 1/6 bis 1/7 | „Form“ | von Hand (Werkzeug fehlt) | nicht nachgemessen |
| G7 | Mindestens zwei Asymmetrien bei Untoten | 2 | „Form“ | von Hand am Rundum-Blatt | – |
| G8 | Rundungen mit 8 bis 12 Seiten | 8 bis 12 | „Regeln für Modelle“ | von Hand (Werkzeug fehlt) | – |
| G9 | Körper und Kopf liegen in den Maßen von `BodySizes` (Core); passt die Gestalt nicht, schlägt der Designer neue Maße vor und ändert nichts still | ja | „Form“ | **Werkzeug fehlt:** kein Skript misst das Modell gegen `BodySizes`; von Hand mit den Zahlen aus dem Code | – |
| G10 | Kopf klar abgesetzt und erkennbar (Trefferzone), außer bei der Fledermaus | ja | „Form“ (Lesbarkeit im Kampf) | von Hand am Bild | – |
| G11 | Aus 10 m ist die Figur als Masse mit erkennbarer Haltung lesbar, jede Gliedbreite mindestens 2 bis 3 Bildpunkte; aus 4 m ein Gesicht mit dunklen Formen | Gliedbreite 2 bis 3 Bildpunkte **aus 10 m** | Regeln 2 und 7 | von Hand am Bild 854 × 480 (Foto-Skript `--photo`, [`docs/foto-skript.md`](../foto-skript.md)); **Werkzeug fehlt** zum Messen der Breite im Bild | – |
| G12 | Von vorn als das erkennbar, was die Figur ist; aus der Sicht des Spielers geprüft (Fledermaus und Gorm von unten) | ja | Regel 6, „Technischer Rahmen“ | von Hand | – |
| G13 | Ankündigung als eigenes Bild: Die Silhouette wechselt zwischen Ruhe und Ausholen deutlich | ja | Regel 3, „Form“ | von Hand (Datei `*_announce.glb` oder Haltung im Skript) | – |
| G14 | Keine große Fläche im Farbton von Boden, Wand oder Decke; Untote kränklich, kalt, etwas heller als die Wand (Haut um 124, 132, 112); Rot nur im Augenblitz vor dem Angriff (das Spiel zeichnet ihn, das Modell bleibt ohne) | ja | Regel 1, „Farben“, Regel 22 | von Hand; die Farben der Textur gibt `textur_pruefen.py` aus | – |
| G15 | Figur blickt nach +z, Ursprung zwischen den Füßen auf dem Boden | ja | „Vom Modell ins Spiel“ | **Werkzeug fehlt:** Maße in der Lage (mit Knoten-Verschiebung) misst kein Skript | – |
| G16 | Bewegliche Teile haben sinnvolle Drehpunkte, keine Skelett-Animation | ja | „Regeln für Modelle“ (Bewegung) | von Hand; `tools/models/simulation.py` und die Pose-Tests des Modells | – |

**Wert offen:** Höhe und Breite eines Gegners in Metern (steht nur im Code in `BodySizes`); Dateigröße. *Vorschlag, keine Regel:* Dateigröße bei Gegnern bis 130 KB (Bestand: Ghul 57 KB, Gruftwächter 103 KB, Gorm 128 KB).

### Waffe in der Ich-Sicht

Gilt für Waffen mit und ohne sichtbare Hand. Die Lage zur Bildmitte folgt „Waffen in der Ich-Sicht: Richtlinien für die Platzierung“ (vorläufig).

| Nr. | Punkt | Grenze | Quelle | Messung | Bestand (nachgemessen) |
|---|---|---|---|---|---|
| W1 | Dreiecke je Datei | Richtwert: höchstens 1 500 | „Regeln für Modelle“ | `dreiecke_zaehlen.py` | Peitsche 966 in Ruhe und 950 im Schlag (mit der Faust, 528, höchstens 1 494), Axt 580, Pistole 626, Gewehr 622, Donnerbüchse 496, Armbrust 416 und 428, Keule 368, Wurfmesser 196 (mit Hand und drei Messern im Bild 1 474, #1459), Klinge 270 |
| W2 | Textur 128 × 128, höchstens 32 Farben | Richtwert: ja | „Regeln für Modelle“ | `textur_pruefen.py` | alle gemessenen 128 × 128 |
| W3 | Nur Farben der Waffenpalette (kein Eisen und keine andere Reihe der Hauptpalette) | 0 fremde in den Flächen der Waffe; Hand und Ärmel zählen nicht | Palettenregel 10 (gilt für jede neue und überarbeitete Waffe) | `textur_pruefen.py <png> --waffe`, Kartenbild mit `--karte` (Umriss und durchsichtiger Grund erlaubt); Test `WeaponPaletteTests` | erfüllt (Modell, Beute, Karte): Silberklinge, Gewehr, Donnerbüchse, Pflockarmbrust, Keule, Peitsche, Wurfmesser, Jagdaxt; **noch nicht erfüllt** (Stand 2026-12-27, Liste `NotYet` im Test): Pistole (11,5 % der Fläche, zwei Töne), auch ihre Karte (Liste `CardsNotYet`) |
| W4 | Stiel und Kopf (Griff und Klinge, Schaft und Lauf) liegen ohne Hand auf einer Achse | Soll 0°, Toleranz `TOLERANZ` im Skript | Regel 21, Issue #841 | `python tools/models/achsen.py` (Tabelle `WAFFEN`; neue Waffe dort eintragen) | – |
| W5 | Ohne sichtbare Hand: Knick am Griff, Drehpunkt im Griff innerhalb der Manschette; kein Griffende sticht vorn aus der Manschette | Keule: 35° sauber, 50° sticht | Regel 23, „Regeln für Modelle“ | `ClubBendTests` (Core); von Hand am Bild | – |
| W6 | Ohne sichtbare Hand: mindestens die hintere Hälfte des Griffs steckt im Ärmel | ja | Regel 30 | von Hand an der Ich-Sicht; das Skript nennt das Maß (Klingenansatz zum Haltepunkt) | – |
| W7 | Kein Dreieck sticht durch Manschette oder Ärmel (Deckel ausgenommen); mehrere Stücke in einer Hand sind gestaffelt und überdecken sich im Bild nicht | 0 Dreieckspaare | Regel 30 | `mathutils.bvhtree` im Skript des Stücks; als Test bei Wurfmessern (`ThrowingKnivesPoseTests`), Keule (`ClubBendTests`) und Peitsche (`ClubAndWhipInFistTests`), sonst **Werkzeug fehlt** | – |
| W8 | Waffe breiter als die Pistole: eigener Maßstab beim Backen (`SHRINK`); alle Teile liegen im Bildrand bei Ruhe, Schuss und Nachladen | ja | „Breite Waffen in der Ich-Sicht“ | `StakeCrossbowPoseTests` (Core), Foto `--photo crossbow-loaded` | – |
| W9 | Zwei Haltungen als zwei Dateien mit denselben Knoten statt eines verformten Netzes | ja | „Breite Waffen in der Ich-Sicht“ | von Hand | – |
| W10 | Lage zur Bildmitte (Fadenkreuz-Abstand, Oberkante, Breite oben, Mittelspalte, Achse) | Regeln 1 bis 5 der Platzierungstabelle; belegt nur für die Klasse „aufrecht“, sonst steht der Messwert da und zählt nicht | „Waffen in der Ich-Sicht“ | `python tools/waffenhaltung_pruefen.py --ordner <fotos>` | – |
| W11 | Reichweite vor dem Auge: ragt nicht in Wände | höchstens 0,299 m | Platzierungsregel 6 | `FirstPersonReachTests` (Core) | – |
| W12 | Der Ärmel bleibt, wie er ist: Richtung, Drehung und Austritt am Bildrand nach der Armnorm | höchstens 2 Grad und 4 px Abweichung von `armnorm.json` | Regeln 23, 30 und 41, Urteil zur Silberklinge („Hand bleibt wie heute“) | `ArmNormTests` (Core), `python tools/waffenhaltung_pruefen.py --ordner <fotos>` | alle neun Waffen erfüllt |
| W13 | Für das Bild im HUD und in der Ausrüstung gibt es eine ganze Datei ohne Hand, die als Modell lesbar dreht | ja | Regel 32 | von Hand; Beispiel `blade_whole.glb` | – |

**Wert offen:** Länge und Höhe der Waffe in Metern (keine Grenze; Bestand der einknotigen Dateien 0,38 bis 0,56 m lang); die Lage-Regeln für die Klassen schraeg, seitlich und mittig (siehe „Offene Urteile für den Spieltest“); Dateigröße. *Vorschlag, keine Regel:* im Probeblatt neben zwei Bestandswaffen zeigen (Regel 29), statt eine Länge festzulegen; Dateigröße bis 110 KB (Bestand 17 bis 107 KB).

### Drop (Beute am Boden, Modell ohne Hand)

„Drop“ meint hier das Modell, das ein Gegenstand am Boden und im Bild zeigt: ganze Waffe ohne Hand (`blade_whole.glb`, `throwing_knife.glb`) und die Kisten der vier Stufen. Die Regeln stammen aus den Wurfmessern als Beute (Issues #819 bis #825) und den Kisten.

| Nr. | Punkt | Grenze | Quelle | Messung | Bestand (nachgemessen) |
|---|---|---|---|---|---|
| D1 | Dreiecke | Richtwert: Waffe bis 1 500, Kiste 100 bis 400 | „Regeln für Modelle“ | `dreiecke_zaehlen.py` | Messer 196, Klinge 270, Kisten 120 bis 188 |
| D2 | Textur 128 × 128 (Waffe); Kiste: Größe nach Regel 36 | Richtwert: ja | „Regeln für Modelle“, Regel 36 | `textur_pruefen.py`, `texeldichte.py` | Messer, Klinge 128 × 128; Kisten 128 × 128 (81 px/m) |
| D3 | Die ganze Waffe liegt auf einer Achse, auch wenn die Handdatei geknickt ist | Soll 0° | Regel 21, Issue #841 | `python tools/models/achsen.py` | – |
| D4 | Schwebt frei, keine Platte, kein Sockel | ja | Regel 31 (Urteil „ohne die unterlage, frei schwebend“) | von Hand | – |
| D5 | Die Stufe zeigt das Spiel (Aufleuchten, Bodenschein, Funken in der Stufenfarbe), nicht das Modell: weder Knoten noch Band noch Farbe am Stück | ja | Regel 31 | von Hand | – |
| D6 | Stufenfarben (Grün, Blau, Violett, Orange, Blutrot; seit Issue #1305, vorläufig) nur für ihre Stufe | ja | „Farben“, Tabelle der Stufenfarben | von Hand; `textur_pruefen.py` zeigt die Farben | – |
| D7 | Lesbar aus Wurfweite und aus Sicht des Werfers (im Flug von hinten, im Ziel); bei Geschossen werden beide Ansichten gezeigt | ja | Regel 29 | von Hand am Bild; **Werkzeug fehlt** für die Pixelbreite | – |
| D8 | Lage am Boden: Breitseite zum Werfer; in Stein nur eine Kerbe von 3 cm | vorläufig | Regel 30 | von Hand | – |
| D9 | Als HUD-Bild lesbar in 32 × 24 (35° geneigt, 5,2 s je Drehung) | ja | Regel 32 | von Hand; Probe im HUD | – |
| D10 | Kleine Gegenstände sind am Umriss erkennbar | ja | Regel 25 | von Hand | – |
| D11 | Eine liegende Waffe zeigt mit Spitze bzw. Lauf nach oben (35° angehoben); nichts steckt im Boden. Ausnahme: Die Wurfmesser („Dreistich“) behalten ihre abgenommene Form mit den Spitzen nach unten | ja | Regel 39 | Tests in `WeaponLootTests` | alle neun Waffen (2026-12-25) |

**Wert offen:** Größe des Drops in Metern (Bestand: Messer 0,39 m, Klinge 0,40 m lang); Dreiecke für Gegenstände, die weder Waffe noch Kiste sind (Flasche, Auge, Stiefel, Rosenkranz, Halfter, Parade, Egel, Aschenherz; Modelle fehlen, Stand Regel 32). *Vorschlag, keine Regel:* wie Requisit 100 bis 400, bis das erste Modell etwas anderes zeigt.

### Prop (Requisit, Wand-, Boden- und Raumstück)

Kisten, Türen, Säulen, Nischen, Treppen, Altar, Brunnen, Teleporter, Fallgitter.

| Nr. | Punkt | Grenze | Quelle | Messung | Bestand (nachgemessen) |
|---|---|---|---|---|---|
| P1 | Dreiecke | Richtwert: 100 bis 400, außer den Ausnahmen in „Regeln für Modelle“ | „Regeln für Modelle“ | `dreiecke_zaehlen.py` | in der Grenze: Türflügel 388 bis 400 und Türrahmen 312 bis 356 (seit #1574), Wandpfeiler 196 und 238, Nischen 264 bis 392, Fallgitter 174; **über 400 mit Ausnahme:** Teleporter 698, Brunnen 662 (verbraucht) und 978 (bereit), Wandgrab (hohe Fassung) 772; **über 400 ohne dokumentierte Ausnahme:** Deckenbogen 516 |
| P2 | Textur mit 16 bis 32 Farben, Richtgröße 64 × 64, Größe nach Regel 36; zusammengesetzte Atlanten dürfen die Summe ihrer Teile haben, jede Teilfläche hält 32 ein | Richtwert: ja | „Regeln für Modelle“ (Textur, Zusammengesetzte Textur), Regel 36 | `textur_pruefen.py`, `texeldichte.py` | 64 × 64: Fallgitter; 256 × 256: Teleporter; 128 × 256: Brunnen; 128 × 64: Wandpfeiler; 128 × 128: Kisten, Deckenbogen, `cracked_wall_*`, `door_cracked`; Türen (seit #1574): Holz-, Eisen-, Händler-, Beuteraum- und Gittertür 256 × 256, Bosstor 512 × 256, alle Türrahmen 512 × 256; kleiner als 64 in einer Richtung nur die Nischen `wall_niche_candles` und `wall_niche_skulls` mit 96 × 48 (in der Höhe; sie sind breiter als 64), `wall_niche_bottles` 96 × 72 ist in keiner Richtung kleiner; größer: Nischen 256 × 232 (und 256 × 240), Säule 280 × 384, Treppe 256 × 512 (Ausnahme) |
| P3 | **Bauteile und fest eingebaute Stücke** (Altar, Brunnen, Teleporter, Nischen, Fallgitter): Stein nur aus der Reihe Stein der Ebene; Akzente (Holz, Eisen, Messing, Blutrot) nur auf kleinen Flächen mit Zweck; Werkstein nur an besonderen Portalen. **Lose Einrichtung** (vorläufig): nur die Prop-Palette, kein Rot und keine Farben der Beutestufen | ja | „Farben“: Bauteile und fest Eingebautes wie bisher (Regeln 1 bis 3 und 6), lose Einrichtung Regel 9 | von Hand; `textur_pruefen.py` zeigt die Farben | – |
| P4 | Türflügel behalten ihre Farben; das Eisen des Treppengeländers nimmt die dunklen Stufen der Reihe Eisen | ja | Regeln 7 und 27 | von Hand | – |
| P5 | Maße und Profile der Bausteine nach der Formenlehre Gotik; Wandbänder schlicht, Spitzbögen nur an Rahmen, Deckenbogen und Nische | ja | [Formenlehre Gotik](formenlehre-gotik.md), „Form“ (Urteil 2026-11-21) | je Baustein ein Look-Test (`WallPillarLookTests`, `DoorFrameLookTests` und andere); für neue Bausteine von Hand | – |
| P6 | Platten und Sockel am Rahmen sitzen bündig in der Wandebene; nichts ragt ohne Zweck in die Öffnung | ja | Regel 26 | von Hand; Look-Test | – |
| P7 | Stücke, die man von nahem sieht, sind geschlossene Körper; eine Treppe hat eine lesbare Führung (Geländer als Schraubenlinie, auch aus 10 m) | ja | Regeln 21 und 27 | `check_closed.py`; Treppe von Hand am 10-m-Bild | – |
| P8 | Texturübergänge zwischen Bausteinen stimmen | ja | Urteil zu #247 („es müssen Texturübergänge bei allen Bausteinen beachtet werden“) | von Hand | – |
| P9 | Kleine Gegenstände (Flaschen, Kerzen, Schädel) am Umriss erkennbar; Vorräte geordnet in eine Ecke geschoben | ja | Regel 25 | von Hand | – |
| P10 | Zustände (heil, beschädigt, fallend, benutzt) sind eigene Dateien mit denselben Knoten | ja | „Ausnahme zerbrechende Säule“, „Breite Waffen“ | von Hand; `GratePoseTests` und Verwandte | – |

**Wert offen:** Maße in Metern je Requisit (nur die Bausteine der Formenlehre haben welche; Kisten, Altar, Brunnen, Teleporter nicht); Dateigröße; Dreiecke für den Deckenbogen. *Vorschlag, keine Regel:* Dateigröße bis 135 KB (Bestand 10 bis 132 KB ohne Bosstor und Gegner); für den Deckenbogen (über 400 Dreiecke) eine eigene Ausnahme-Zeile wie bei der Wendeltreppe, mit der heutigen Zahl.

### Was die Listen nicht abdecken (Vorschlag für Werkzeuge)

Kein Skript gefunden für: Gesamtmaße eines Modells in Lage (mit Knoten-Verschiebung, Fußhöhe, Blickrichtung) gegen `BodySizes`; Breite von Gliedern aus 10 m und Gesicht aus 4 m im Spielbild; Anteil der Dreiecke in Kopf und Hände; Kopfanteil an der Textur; Prüfung des `HERKUNFT.md`-Eintrags für jede `.glb` unter `assets/models/`; ein allgemeiner Test „Dreieck des Stücks gegen Dreieck des Ärmels“ (heute nur für Wurfmesser); eine **Sammelprüfung**, die je Modellart alle Zeilen mit Messung auf einmal ausführt und eine Tabelle ausgibt (wie `figur_pruefen.ps1` es für Figurenpaare tut).

## Was ein Probestück zeigen muss

Alle Bilder entstehen in Blender, mit dem Skript des Probestücks, ohne Fenster:

1. **Vier Ansichten** (vorn, Seite, hinten, schräg oben) vor der Nebelfarbe, mit Textur und Schattierung. Dazu ein **Vergleichsbild** derselben Ansicht ohne und mit gebackener Schattierung (Regel 33).
2. **Bilder unter Spielbedingungen** in 854 × 480 mit 70° vertikalem Blickwinkel aus Augenhöhe 1,6 m: Ruhehaltung aus 2 m, aus 4 m und aus 10 m, bei Gegnern zusätzlich die Ankündigung aus 4 m. Alle mit Nebel und 15-Bit-Körnung (siehe „Technischer Rahmen“).
3. **Der Gang im Bild ist texturiert**, im selben Stil wie das Stück.
4. **Die Textur** selbst als Bild.
5. **Notizen:** Dreiecke je Teil, Texturgröße und wie sie erzeugt ist, Farben, Drehpunkte, angewendete Regeln, und wo der Designer unsicher ist.
6. **Je nach Stück:** Trägt ein Motiv den Entwurf, in der ersten Runde auch ein Entwurf ohne dieses Motiv (Regel 37). Bei Wasser die Ansicht genau von der Seite in Spielauflösung (Regel 38).

Das ist eine Annäherung an das Spiel, kein Ersatz. Sobald das Spiel Modelle laden kann, zählt das Bild aus dem Foto-Skript des Spiels ([#224](https://github.com/flubby2222/silver-and-ash/issues/224)).

## Abnahme

- Die Leitung nimmt jedes Probestück an oder lehnt es mit Begründung ab. Jede Ablehnung wird unten zur Regel.
- **Ins Spiel** kommt ein Stück erst, wenn **drei Stücke in Folge ohne Nacharbeit** angenommen wurden. Stand für Modelle und Bilder: gilt als erreicht. Das ist eine Einschätzung der Leitung vom 2026-12-23, keine belegte Folge. Für Effekte siehe unten; für Audio gilt die Hörprobe je Geräusch-Kategorie.
- Das Urteil des Menschen geht vor und wird ebenfalls zur Regel.

## Effekte

Effekte sind Flammen, Funken, Staub, Blut, Treffer und Licht, das sich bewegt. Den Effektdesigner beschreibt Issue [#352](https://github.com/flubby2222/silver-and-ash/issues/352); das erste Stück ist die Fackel ([#353](https://github.com/flubby2222/silver-and-ash/issues/353)).

### Stilregeln

- **Wenige, grobe Teilchen.** Lieber vier Funken, die man sieht, als vierzig, die im Punktmuster verschwinden. Aus 2 bis 4 m sind Teilchen mindestens zwei bis drei Pixel groß, im Bild nachgemessen.
- **Harte Pixel.** Teilchen und gemalte Effekt-Texturen haben keine Kantenglättung und keine weichen Ränder.
- **Nur Farben aus der Hauptpalette** (siehe „Farben“). Feuer und Glut nehmen die Reihe *Messing/Gold*, das Licht einer Fackel ist Messing 5.
- **Mitgekörnt.** Effekte werden vor der 15-Bit-Körnung gezeichnet und bekommen dasselbe Punktmuster wie die Wand dahinter (siehe „Technischer Rahmen“).
- **Kein weiches Glühen.** Kein Bloom, kein Leuchtschein um Flammen und Funken. Was hell sein soll, ist hell, weil das Licht die Umgebung aufhellt.
- **Rot an Gegnern nur als Rand eines kurzen Blitzes in den Augen, direkt vor dem Angriff; weiterhin keine roten Umrisse oder anderen Warnzeichen.** Es blitzt in jedem Auge einzeln auf, wenn sich das Zeitfenster für den Konter öffnet: kleiner heller Kern, wenige dünne Zacken nach außen, harte Kanten, kein Schein oder Halo (Urteile 22, 42 und 43). Nah bleiben Nase und Mund frei. Auf 8 m und bei hellem Kerzenlicht muss er erkennbar sein; dort fällt er durch Helligkeit und das plötzliche Aufblitzen auf, nicht durch Größe.
- **Ein geglückter Konter sieht anders aus als ein gewöhnlicher Treffer:** kleiner, unregelmäßig gezackter Einschlag mit wenigen Funken in Silber und Gold (Messing/Gold 7 und 5, Eisen 7 und 5), kein Rot, kein gleichmäßiger Stern. Aufleuchten, Einschlag, Zoom und Flug beginnen im selben Tick, wenn die Waffe im Bild ankommt.
- **Kamera beim Konter: leichter Zoom hinein** (12 %, in 0,05 s da, 0,07 s gehalten, 0,28 s zurück; Urteil 43). Waffe und Hand zoomen nicht mit. Der Zoom gehört dem Konter; andere Treffer wackeln nur. Feuer und Glut sind Gold und Messing, nicht Rot. Wo Rot erlaubt ist, steht unter „Farben“.

### Format der Probestücke

Effekt-Probestücke entstehen außerhalb des Spiels, im Ordner `design/proben/effekte/<stück>/`, mit einem Skript, das alles neu erzeugt:

1. **Drei Varianten** in derselben Szene unter Spielbedingungen (854 × 480, 70°, Augenhöhe 1,6 m, Texturen, Laterne, Nebel, Körnung). Zwischen den Varianten ändert sich nur das, was beurteilt wird.
2. **Ein Streifen je Variante:** 8 bis 12 Einzelbilder aus einer Sekunde, als Ausschnitt um den Effekt. Ein Balken unter jedem Bild zeigt, wie hell das Licht gerade ist; so lässt sich Flackern auch im Standbild beurteilen.
3. **Ein Blatt** mit allen Streifen untereinander, beschriftet.
4. **Ein GIF je Variante** im vollen Bild, als nahtlose Schleife.
5. **Eine README** mit Dateien, Varianten, Szene, Aufruf und Grenzen.

### Fackel: Wahl und Ablehnungen (Runde 1 und 2, 2026-11-18)

Regel für Feuer an der Wand (Fackel, Kohlebecken und Ähnliches):

- **Flamme:** eine kleine gemalte Textur mit wenigen Bildern, als Daumenkino (Runde 1, Variante A). Dazu nur wenige einzelne Funken.
- **Licht:** Es flackert unruhig, und seine Mitte wandert, sodass sich der Lichtfleck an der Wand bewegt (Runde 1, Variante B). Die Stärke ist mittel: Die Helligkeit schwankt um etwa ±25 %, die Mitte wandert bis etwa 3,5 cm zur Seite und 2,7 cm in der Höhe (Runde 2, Variante B).
- **Nicht gewählt:**
  - Eine Flamme aus groben Quadraten als Teilchen (Runde 1, B): Sie war auf den Bildern klein und unförmig.
  - Licht in harten Stufenringen (Runde 1, C): Die Kreise an der Wand wirkten künstlich.
  - Ruhiges Flackern mit ±15 % und einer Mitte, die bis 2,1 / 1,6 cm wandert (Runde 2, A).
  - Starkes Flackern mit ±32 % und einer Mitte, die bis 4,5 / 3,5 cm wandert (Runde 2, C).

Die Proben liegen in `design/proben/effekte/fackel/` (Runde 1) und `design/proben/effekte/fackel/runde2/`.

### Mündungsfeuer: Wahl und Ablehnungen (2026-11-18)

Stand der Effekt-Probestücke: **2 von 3 Treffern in Folge** (Fackel, Mündungsfeuer); mit dem Kugeleinschlag (siehe unten) sind es **3 von 3**. Ins Spiel kommt ein Effekt erst nach drei angenommenen Stücken ohne Nacharbeit.

Regel für den Schuss einer Fernwaffe in der Ich-Sicht (Pistole; für Rifle und Blunderbuss noch nicht geprüft):

- **Blitz:** ein breiter, flacher Kegel aus zwei Polygonen in Messing/Gold, 3 Bilder (Variante C).
- **Rauch:** eine dicke Wolke aus 10 groben Quadraten in Stein, die in den ersten 5 Ticks entsteht, wächst und etwa 0,6 s steht. Frischer Rauch ist in den ersten Bildern vom Blitz gold gefärbt.
- **Funken:** keine.
- **Aufleuchten:** zurückhaltend, etwa +50 % an der Mündung über 4 Bilder (67 ms), in groben Stufen, mitgekörnt.
- **Nicht gewählt** (der Mensch nannte keinen Grund):
  - Sternblitz aus 5 und dann 3 Spitzen mit 4 Funken und Rauchfaden, Licht +80 % (Variante A).
  - Funkenstoß: winziger Blitz, 10 Funken als Kegel, kein Rauch, Licht +75 % in einem Bild (Variante B).
- **Hinweis der Leitung** (kein Urteil des Menschen) für den späteren Einbau: Die Wolke steht 0,6 s. Bei schneller Schussfolge prüfen, dass sie das Ziel nicht verdeckt.

Die Probe liegt in `design/proben/effekte/muendungsfeuer/`.

### Kugeleinschlag an der Wand: Wahl (2026-11-30, Issue #852)

Der Mensch wählte per Rückfragefenster **„C Funkenschlag (Empfohlen)“**, ohne Anmerkung und ohne Nacharbeit. Damit hat der Stil **drei Treffer in Folge** (Fackel #353, Mündungsfeuer #361, Kugeleinschlag #852): Effekte dürfen ins Spiel. Einbau-Issue: [#858](https://github.com/flubby2222/silver-and-ash/issues/858).

Regel für den Einschlag einer Kugel an einer ebenen Wand (schräge Treffer, Ecken und Boden sind nicht geprobt), gemessen bei 4 m Abstand (85,7 Bildpunkte je Meter):

- **Blitz:** breite, flache Raute, die quer liegt, 2 Bilder.
- **Funken:** 9 Funken, 4 bis 5 cm, als flacher Fächer seitlich an der Wand entlang (Querschläger), bis 0,5 s; kleinste Kante 3,4 bis 4,3 Bildpunkte.
- **Splitter:** 2, je 5 cm (4,7 Bildpunkte).
- **Staub:** 4 graue Quadrate, wachsen von 8 auf 16 cm (6,9 auf etwa 14 Bildpunkte), 0,37 s.
- **Einschussloch:** bleibt (3 dunkle Quadrate); im Spiel eine Dauer-Marke mit eigener Lebenszeit und Obergrenze.
- **Aufleuchten der Wand:** +75 % in warmem Messing (Palettenfarbe 5), 4 Ticks, Radius 1,5 m, weicher Abfall ohne Stufenringe (Regel 10), mitgekörnt.
- **Gesamt:** 15 Teilchen (4 Staub, 2 Splitter, 9 Funken), 29 Ticks = 0,48 s, größte Teilchenfläche in einem Bild 492 Bildpunkte, 10 Palettenfarben (Messing/Gold 3, 5, 6, 7; Stein 1, 2, 8, 11, 13, 14).
- **Nicht gewählt** (der Mensch nannte keinen Grund; die Zahlen sind Messwerte aus der Probe, keine Deutung des Menschen):
  - Pulverschlag (A): 17 Teilchen, 41 Ticks = 0,68 s, größte Teilchenfläche 2505 Bildpunkte, Staubquadrate wachsen auf etwa 34 Bildpunkte, kein Einschussloch.
  - Splitterregen (B): 17 Teilchen, 52 Ticks = 0,87 s, größte Teilchenfläche 841 Bildpunkte, 11 Splitter, die weit fliegen und am Boden liegen bleiben.

Die Probe liegt in `design/proben/effekte/kugeleinschlag/`.

### Frost von Grave Chill (Issue #775, nach Probe #616 Variante A)

Regel für die Grabeskälte an einem Gegner, im Spiel seit Issue #775 (gewählt am 2026-11-23 als „Chill A“):

- **Körper:** um 40 % zur Kälte (Stoff 6) getönt. Ein Treffer-Blitz und das rote Aufglühen vor einem Angriff gehen vor; das Glühen von Gorms Keule und Haken bleibt sichtbar.
- **Reifflecken:** 14 Würfel von 3 cm in Reif hell (Stoff 7) auf der Seite, die zum Betrachter zeigt, immer dieselbe Verteilung. Die Verteilung kommt aus einem eigenen festen Seed; das Muster der Probe ist es nicht, nur Zahl und Größe stimmen.
- **Flecken nur auf Körper (Issue #785):** Je Gegnerart liegen ein paar Stäbe im Modell, kleiner als die Figur: beim Ghul der Rumpf von der Hüfte zu den Schultern und der Kopf, beide drehen beim Ausholen mit dem Rumpf; bei der Fledermaus Körper und Kopf; bei Gorm der Rumpf. Ein Fleck sitzt auf der dem Auge zugewandten Seite eines Stabs und rückt entlang der Sichtlinie um den Körperradius zum Auge (höchstens die halbe Strecke). So liegt er im Bild immer über dem Körper, von oben, von unten und von der Seite, und nie daneben. Ein neuer Gegner bekommt einen eigenen Eintrag in der Tabelle (`FrostCore`); ohne Eintrag nimmt er einen Stab in der Mitte seines Körpers.
- **Bodenscheibe:** ein Kreis flach auf dem Boden unter dem Gegner. Seine Größe richtet sich nach dem Körper: Der Radius ist 1,55-mal der Körperradius (0,62 m beim Ghul wie in der Probe, 1,4 m bei Gorm, 0,54 m bei der Fledermaus). Grund ist das Urteil der Leitung vom 2026-11-25, vorläufig: Bei fest 0,62 m verschwand die Scheibe zwischen Gorms Beinen. Den Rand bildet ab 85 % des Radius Reif hell. Innen liegt ein Punktmuster aus Stoff 6 und Stoff 5, je zur Hälfte. Bei einer Fledermaus liegt die Scheibe auf dem Boden unter ihr, nicht an ihr.
- **Scheibe an Stufen (Issue #785):** Jedes Stück der Scheibe liegt auf dem Boden der Zelle, über der es liegt. Steht ein Gegner an der Kante einer Stufe, reicht seine Scheibe auf den tieferen Boden hinunter, statt darüber zu schweben. Wände und Böden, die höher sind als der Boden unter dem Gegner, schneiden die Scheibe ab; sie steckt nie in einer Stufe vor ihm. Der Boden unter dem Gegner ist der höchste Boden, den sein Körper berührt und der nicht über seinen Füßen liegt (`FrostDisc`).
- **Unbeleuchtet, aber im Nebel:** Flecken und Scheibe hellt die Laterne nicht auf und dunkelt sie nicht ab; nur der Nebel deckt sie zu.
- **Kein Verlauf:** Der Frost sieht im ersten und im letzten Tick gleich aus und ist mit dem Ende des Effekts sofort weg.
- **Farben nur aus Stoff:** kein Violett (das gehört Leech), kein Rot.
- **Ausnahme vom Punktmuster in der Textur:** Das Muster der Scheibe ist am Bildpixel festgemacht, wie die Körnung, und wandert deshalb nicht mit. Es ist eine von drei Ausnahmen von „Dithering in der Textur: keines“ (vorläufig, die Probe zeichnet es so; Urteil der Leitung offen); die zweite ist der Bodenschein der Beute (Regel 31), die dritte sind die Ränder der Schicht auf dem Stein (#1545).
- **Neue Formen** (etwa Stun) kommen als eigener Eintrag in die Tabelle der Formen (`StatusForm` in `StatusLooks`, Zeichnung in `StatusView`), nicht als Zweig in der Frost-Zeichnung.

Die Probe liegt im Branch `feat/statuseffekte-probe-616`, Ordner `design/proben/grafik/statuseffekte-616/`.

### Funken von Stun (Issue #778, nach Probe #616 Variante A)

Regel für die Betäubung an einem Gegner, im Spiel seit Issue #778 (abgenommen als „Stun A“):

- **Form statt Farbe:** drei Plus-Funken kreisen **über dem Kopf**, nie auf dem Körper und nie am Boden. Damit unterscheidet sich Stun von Grave Chill (Flecken auf dem Körper, Scheibe am Boden) und von Flamme und Markierung (kreisende Punkte um den Körper) durch Form und Ort, obwohl Eisen 6 und Stoff 7 fast gleich hell sind.
- **Funke:** ein Plus, das zum Betrachter zeigt. Die Mitte ist Eisen 7 (198, 205, 210), die vier Arme sind Eisen 6 (163, 175, 187). Beim Ghul ist ein Arm 7,5 cm lang und 3 cm dick, wie in der Probe. Bei 4 m ist ein Funke etwa 6 Pixel breit, bei 10 m etwa 3 Pixel.
- **Ring:** waagerecht, über der Mitte des Kopfes (beim Ghul 0,33 m vor den Füßen, weil sein Kopf vorne hängt), 0,10 m über dem Scheitel, Radius 0,30 m beim Ghul. Ring und Abstand wachsen mit dem Körperradius wie die Frostscheibe: bei Gorm 0,675 m Radius und 0,225 m über dem Kopf. Der Ring ist nie breiter als der Körperradius. Die Funken wachsen mit Gorm mit, werden bei der kleineren Fledermaus aber nicht kleiner als beim Ghul.
- **Bewegung:** eine Umdrehung je Sekunde, die drei Funken ein Drittel auseinander. Das ist vorläufig, weil die Probe ein Standbild ist.
- **Kein Körperton:** Stun tönt den Körper nicht. Beim gleichzeitigen Grave Chill bleibt der Kälteton.
- **Restzeit über den Funken:** Hat ein Gegner Stun, steht die Restzeit so weit höher, wie die Funken über den Kopf reichen. Das ist vorläufig: In der Probe teilen sich Funken und Zahl den Platz, im Spiel verdeckte die Zahl einen Funken. Ohne Stun steht sie wie bisher.
- **Unbeleuchtet, aber im Nebel**, wie der Frost. **Kein Verlauf:** Die Funken sind vom ersten bis zum letzten Tick der Betäubung da und mit ihrem Ende sofort weg. Bei Gorm ist das seit #1594 dieselbe Zeit wie bei allen (1,5 s); er geht dabei weiter.

### Schicht auf dem Stein: Moos, Erde, Ruß und Wasser (Issues #1545, #1414)

Vorlage ist die angenommene Probe zu Gorms Halle (#1585). Der Level-Shader zeichnet alle Arten; Formeln und Zahlen stehen doppelt, im Shader und in `SurfaceLayerLook` (`Core`), Tests vergleichen sie.

- **Nur auf Stein.** Boden, Wände, Decken, Säulen, Nischen und die Modelle aus Mauerstein. Alles andere bleibt frei: Türen, Gitter, Treppen, Beute, Einrichtung, Figuren, Waffen. Und nur im eigenen Raum samt seinen Türen: Eine Schicht wächst nicht durch die Wand (#1585).
- **Feste Stellen, kein Zufall im Bild.** Jede Stelle ist ein Eintrag im Level (Art, Ort, Reichweite, Stärke). Das Muster rechnet der Shader aus dem Ort in der Welt; es schwimmt und flackert nicht.
- **Im Texel des Steins.** 64 Texel je Meter, harte Ränder. Moos sitzt zuerst in den Fugen, hängt höchstens 5 Texel (8 cm) herunter und wird am Wandfuß dicker. Erde verweht an Wand und Säule und liegt sonst dünn in den Fugen.
- **Ruß und Wasser sind dunklerer Stein,** 1 bis 4 Stufen in der Reihe Stein. Ruß steigt über einer Flamme auf, Wasser läuft an der Wand herunter oder liegt als **feuchter Fleck** auf Boden und Decke. Der Mensch zu den Pfützen der Probe: „Weniger Blau. Flecken, keine Pfützen“. Also kein Glanz, keine Spiegelung, kein heller Rand; die Fugen bleiben sichtbar.
- **Aus der Ferne ruhig.** Wo mehr als 0,8 Texel auf einen Bildpunkt kommen, geht das Muster in ruhige Flächen über, in zwei Stufen: bis 1,5 Texel zu 60 %, der Rest zwischen 1,8 und 3,6. In einer Stufe verschwimmt Moos am Boden schon ab rund 5 m. Die Fugen bleiben dabei stärker bewachsen als die Steine, sonst wirkt Moos wie grüner Nebel.
- **Der Rand nutzt das 4×4-Punktmuster,** am Stein festgemacht statt am Bildpunkt (Ausnahme von „Dithering in der Textur: keines“).

## Gelernte Regeln

| Nr. | Datum | Stück | Was war falsch | Regel |
|---|---|---|---|---|
| 1 | 2026-11-16 | Ghul, erste Fassung | Die Lumpen lagen fast auf der Bodenfarbe; aus 10 m verschwand der Rumpf, und die Figur zerfiel in Kopf und Arme | Keine große Fläche einer Figur liegt im Farbton auf Boden, Wand oder Decke. Abstand entsteht über den Farbton, nicht nur über die Helligkeit |
| 2 | 2026-11-16 | Ghul, erste Fassung | Von vorn – der Richtung, aus der man Gegner fast immer sieht – war der Kopf ein heller Klumpen ohne Gesicht; helle Augen auf hellem Schädel sah man nicht | Ein Kopf braucht von vorn dunkle Formen, die ihn als Gesicht lesbar machen, aus 4 m mindestens zwei bis drei Pixel groß |
| 3 | 2026-11-16 | Ghul, erste Fassung | Die Ausholen-Haltung fehlte als Bild | Bei Gegnern gehört die Ankündigung zu jedem Probestück |
| 4 | 2026-11-16 | Ghul, zweite Fassung | Zwei quadratische Augen über einem breiten, geraden Mund lasen sich als Grinsen | Münder unregelmäßig, nach unten gezogen oder gezackt; Augenhöhlen nicht quadratisch |
| 5 | 2026-11-16 | Ghul, erste und zweite Fassung | Urteil des Menschen: „überhaupt nicht, was ich mir vorgestellt habe“ – Gestalt, Detailgrad, Farbflächen ohne Textur, Gesicht | Der ganze Stil wurde ersetzt (ADR 0010). Lehre für die Leitung: Stilvorgaben herleiten und früh am Bild beim Menschen prüfen, statt sie zu schätzen |
| 6 | 2026-11-16 | Ghul, zweiter Entwurf | Von vorn standen die Oberschenkel als zweites Paar langer Säulen hinter den Armen; die Figur las sich als Stelzenwesen | Eine Figur muss auch von vorn als das erkennbar sein, was sie ist; jede Haltung wird in der Ansicht geprüft, aus der der Spieler sie sieht |
| 7 | 2026-11-16 | Ghul, zweiter Entwurf | Aus 10 m waren die Glieder ein bis zwei Pixel breit und die Figur fast weg | Aus 10 m ist eine Figur als Masse mit erkennbarer Haltung lesbar; Glieder mindestens zwei bis drei Pixel breit, im Bild nachgemessen |
| 8 | 2026-11-17 | Hauptpalette, Runde 1 und 2 | Runde 1 färbte auch Spielfigur und Waffen um (nicht gewollt); Runde 2 mischte warme und kalte Töne in die Flächen, und mit der Kachelwiederholung entstand ein Regenbogenmuster | Ein Vergleichsblatt ändert nur die eine Sache, die beurteilt wird; alles andere bleibt wie in `main`. Eine Fläche bleibt in einer Rampe, kräftige Reihen sind Akzente (siehe Farben) |
| 9 | 2026-11-18 | Fackel, Runde 1, Variante B | Die Flamme aus groben Quadraten war auf den Bildern klein und unförmig | Eine Flamme ist eine kleine gemalte Textur mit wenigen Bildern, kein Haufen Teilchen. Teilchen nur für einzelne Funken, Staub und Ähnliches |
| 10 | 2026-11-18 | Fackel, Runde 1, Variante C | Das Licht fiel in harten Stufenringen ab; die Kreise an der Wand wirkten künstlich | Licht fällt weich ab und ist nicht in Stufen geteilt. Die Pixel-Härte entsteht durch die Körnung, nicht durch Ringe |
| 11 | 2026-11-18 | HUD, Runde 3 | Urteil des Menschen: Layout A gefällt, aber Steintextur nein, Farbe Silber, „so viel vom Spiel sichtbar wie möglich“; Runde 3 A verdeckte 23,2 % des Bildes | HUD-Metall ist Silber aus der Hauptpalette (Reihe IRON): harte Helligkeitsstufen, Körnung, 1 px helle Kante oben und dunkle unten, kein Chrom-Glanz, kein weiches Leuchten. Keine Steintextur im HUD. Das HUD verdeckt so wenig Bild wie möglich; der verdeckte Anteil wird aus dem Bild gemessen und auf dem Blatt genannt. Leben und Ausdauer ohne Zahl im HUD; die Zahlen stehen auf der Tab-Seite (Issue #347, Urteil des Menschen: „Die Zahlen nehmen wir doch raus und ins Tab Menü auf“; ersetzt die Zwischenregel „Zahlen drin“). Zahlen, die man zum Spielen braucht (Munition, Silber, Stufe, Schlüssel), bleiben |
| 12 | 2026-11-18 | HUD, Schrift | Die Vorlagen nutzen Cinzel (Windows-Schrift) | Cinzel kommt nicht ins Spiel; der Mensch will eine eigene Pixelschrift (Issue #355). Für die Vorlagen reicht Cinzel |
| 13 | 2026-11-18 | Mündungsfeuer, Variante A | Urteil des Menschen: Sternblitz mit Funken und Rauchfaden nicht gewählt; einen Grund nannte er nicht | Beim Schuss kein Sternblitz aus Spitzen mit wenigen Funken; Blitz als Kegel, siehe „Mündungsfeuer: Wahl und Ablehnungen“ |
| 14 | 2026-11-18 | Mündungsfeuer, Variante B | Urteil des Menschen: Funkenstoß mit winzigem Blitz und ohne Rauch nicht gewählt; einen Grund nannte er nicht | Beim Schuss keinen Funkenkegel statt Blitz und Rauch; siehe „Mündungsfeuer: Wahl und Ablehnungen“ |
| 15 | 2026-11-18 | Pixelschrift, B Textura (Issue #355) | Urteil des Menschen: „Schrift a ists“, B Textura nicht gewählt (ohne genannten Grund). Einschätzung der Leitung: B war in HUD-Größe schwer lesbar (n/u, „Gorm“) | Eine gebrochene Schrift mit dicken Stämmen verklebt auf 7 px Versalhöhe; Lesbarkeit der Zahlen und Namen geht vor Zierform |
| 16 | 2026-11-18 | Pixelschrift, C Schmal (Issue #355) | Urteil des Menschen: C Schmal nicht gewählt (ohne genannten Grund). Einschätzung der Leitung: C wirkte neutral statt gotisch | Eine schmale Schrift ohne Serifen genügt dem gotischen Stil nicht; die Schrift trägt zur Stimmung bei |
| 17 | 2026-11-18 | Pixelschrift, Ziffer 0 und Buchstabe O (Issue #355) | Der Tester fand in Schrift A „O“ und „0“ mit demselben Bitmuster; in HUD-Zahlen (Munition, Silber) wäre das ein Lesefehler | **Verbindlich:** Ziffer 0 und Buchstabe O müssen sich unterscheiden (Befund des Testers). In einer gewählten Pixelschrift darf kein Zeichen einem anderen gleichen; `check()` in `schrift.py` prüft das für A und bricht sonst ab. **Vorläufig:** Die Form mit Schrägstrich ist eine Entscheidung der Leitung vom 2026-11-18 und gilt bis zum Urteil des Menschen im Spieltest. |
| 18 | 2026-11-18 | Menüs (#351) | Urteile des Menschen: Runde 1 wählte C, aber „noch was eleganter“; Runde 2 wählte C2 Schlank (mehr hat er nicht gesagt) | **Überholt seit dem 25.12.2026 (#1631, #1632):** Menüs und Fenster folgen der gotischen Tafel ([neue-menues.md](neue-menues.md)); C2 gilt nur noch für die Kartenseite und die Reiter, siehe Abschnitt „Menüs“. Davor galt: Menüs folgen C2. Abgelehnt: A schlicht, B gefasst, C in der ersten Fassung (nicht elegant genug), C1 Fein, C3 Geordnet. Ein Zierelement, das bei 1× kaum zu sehen ist (Giebel), wird größer gezogen |
| 19 | 2026-11-18 | HUD im Spieltest (Issue #387) | Urteile des Menschen nach dem Spieltest: die kleinen grauen Innenrahmen und der senkrechte rote Strich im Lebensbalken stören; die Teile stehen ungleich weit auseinander; Erfahrung soll golden sein; der Hinweis zum Aufsteigen soll unter Stufe und Erfahrung stehen | Kein Doppelrahmen innen in HUD-Fassungen, keine Markierung auf dem Lebensbalken; ein Abstand für alle HUD-Teile; siehe „Feinschliff nach dem Spieltest“ im Abschnitt HUD |
| 20 | 2026-11-18 | HUD und Menü in höherer Auflösung, B geglättet (#393) | Urteil des Menschen: A harte Pixel gewählt, B abgelehnt; Schrift und Zeichen werden weich | Kein Glätten von Schrift und Zeichen im HUD; Pixel bleiben sichtbar, siehe „HUD und Menü in höherer Auflösung“. HUD-Gegenstände und Waffen zeigen am Ende Renderings ihrer Modelle |
| 21 | 2026-11-19 | Keule (Issue #403, Nacharbeit #414) | Urteil des Menschen im Schauraum: „Die Keule ist nicht fertig“ – Lücke zwischen Griff und Kopf, offene Seite am Kopf (die Kappen von Griff, Kopf und Bändern fehlten), Kopf um 25 Grad geknickt. Schauraum, Schlagbewegung und liegende Waffen zeigen jede Seite | **Verbindlich: 3D-Modelle sind rundum geschlossen.** Kein Modell hat offene Seiten, fehlende Rück- oder Unterflächen oder Lücken zwischen seinen Teilen, auch nicht dort, wo man in der Ich-Sicht „nie hinsieht“. Teile sind geschlossene Körper (Kappen an beiden Enden) und überlappen sich dort, wo sie zusammenstoßen. Ein Stiel mit Kopf ist gerade, wenn nicht ausdrücklich anders gewollt. Prüfung: `python tools/models/check_closed.py` (jede Kante gehört zu genau zwei Dreiecken, Ecken gleicher Lage zusammengelegt); jedes neue oder geänderte Modell besteht sie vor dem Probenblatt |
| 22 | 2026-11-19 | Ghul-Augen vor dem Schlag (#447) | Wunsch des Menschen: „Wäre cool, wenn eines ghoul augen kurz rot aufleuchtet, kurz bevor sie zuschlagen.“ Auf Rückfrage Rot gewählt; die Regel „Kein Rot als Signalfarbe an Gegnern“ wird dafür geändert | Rot an Gegnern nur als kurze Angriffs-Ankündigung in den Augen (während des Ausholens, harte Blutrot-Stufen, kein Schein); weiterhin keine roten Umrisse oder Warnzeichen. Dauer und Stärke vorläufig bis zum nächsten Spieltest |
| 23 | 2026-11-19 | Keulen-Haltung (Issue #417) | Runde 1: Die Keule lag wie die Klinge in der Bildtiefe und las sich als Stoßwaffe; ein schräger Griff mit gekipptem Ärmel zeigte einen Knick zwischen Manschette und Unterarm. Urteil des Auftraggebers in Runde 2: Variante B, Ärmel bleibt, nur die Keule knickt am Griff ab (35 Grad hoch, 10 Grad auswärts). Variante C (50 Grad) stach mit dem Griffende vorn durch die Manschette | Waffen ohne sichtbare Hand knicken am Griff ab, der Ärmel verdeckt den Ansatz (siehe „Regeln für Modelle“). Im Treffer-Moment ist der Knick 0 Grad, auch wenn das Ausholen nach einem aufgeladenen Schlag noch abklingt; beim vollen Ausholen 20 Grad / -10 Grad. Das Ausholen verschiebt den Knick linear, der Schlag schrumpft den ganzen Knick auf 0 |
| 24 | 2026-11-20 | HUD-Rahmen ohne Schmuck (Issue #412) | Urteil des Menschen: die glatten Silberrahmen von Feldern, Reitern und Lebensbalken wirken nackt. Probe mit drei Schmuckformen: S1 Nieten gewählt, S2 Eckwinkel und S3 Giebel verworfen (der Giebel nur als Schmuck der HUD-Rahmen; die Menütafel behält ihren Giebel) | **Keine glatten Rahmen ohne Schmuck.** Jeder Rahmen trägt Nieten als Relief: an den Ecken (Radius 4 px bei Seite ab 40 px, sonst 3 px), auf Reitern zusätzlich etwa alle 80 px auf Ober- und Unterkante, am Lebensbalken auf dem unteren Rand, je eine mittig zwischen zwei langen Strichen (bei 50, 150 ... Lebenspunkten, unter dem Strich in der Mitte; Issue #1058); alle Pixelmaße im doppelten Atlas (Raster 1708 × 960, im einfachen halb so groß). Die Nieten des Lebensbalkens sind nicht in die Fassung eingebrannt: Seine Länge wächst mit dem Logarithmus des Lebensmaximums (Issue #973), die Striche wandern mit, also setzt das Spiel das Teil `life_rivet` selbst unter die Mitte zwischen zwei langen Strichen; eine Niete kann so nie angeschnitten werden (Prüfung: `tools/hud/hud_nieten_pruefen.py`). Nur die sechs Silberstufen des Rahmens, harte Pixel, keine neue Farbe. Sie entstehen im Atlas-Skript (`tools/hud/hud_nieten.py`), nie von Hand, für alle Rahmen gleich. Neue Rahmen bekommen sie im selben Zug |
| 25 | 2026-11-23 | Füllungen der tiefen Wandnische (#553) | Abnahme der Probe (Kopf `ea5109d`): Die Flaschen-Pyramide wurde nicht gewählt. Gewählt: liegender Flaschenstapel 3-2-2, in die Ecke aus linker Laibung und Rückwand geschoben, verstaubt, Hälse mit Korken nach vorn | **Kleine Gegenstände müssen am Umriss erkennbar sein.** **Vorräte liegen geordnet wie in einem Lager, in eine Ecke geschoben, nicht mittig verstreut.** |
| 26 | 2026-11-24 | Rechtecke am Türrahmen (#715) | Spieltest 0.12.0: „Was stört sind nicht die Wandpfeiler sondern diese überstehenden, in die Tür ragenden Rechtecke, die dort keinen Sinn ergeben.“ Es waren die Kämpfer- und Sockelplatten des Türrahmens, eine Achtelmeter vor der Wandebene | **Kein Bauteil ragt ohne erkennbaren Zweck in eine Öffnung.** Platten und Sockel am Rahmen sitzen bündig in der Wandebene; was in der Öffnung steht, muss etwas tragen, halten oder schließen. |
| 27 | 2026-11-25 | Wendeltreppe neu (#765) | Urteil des Auftraggebers über die drei Entwürfe: Entwurf b, Eisengeländer, aber das Eisen dunkler und weniger blau; der Handlauf bleibt eckig. Die alte Treppe war ein Stapel gleicher Stufen um eine Säule, ohne Geländer, und las sich im Nebel nicht als Treppe | **Eine Treppe braucht eine lesbare Führung.** Ein Geländer aus dunklem Eisen gibt der Silhouette eine Schraubenlinie, auch auf 10 m; Das Eisen des Treppengeländers nimmt die dunklen Stufen der Reihe Eisen, nicht die mittleren (zu blau neben dem warmen Stein; Urteil des Auftraggebers „dunkler, weniger blau“ gilt nur diesem Geländer, auch für neues Eisen unmittelbar neben warmem Stein). Fallgitter (neutrales K2), Türflügel (Regel 7), Kisten (Forged: Stufe 4) und die Katakomben-Auswahl „Eisen 1–3“ bleiben, wie sie sind. Teile, die man von nahem sieht, sind geschlossene Körper. Vorläufig: Das Geländer endet zwei Stufen früher als auf dem gewählten Blatt (bei 5,655 m statt 5,905 m, weil der Stein dort enden muss, wo die Lampe beginnt, `StairsLookTests`); das Urteil fällt im Spieltest. |
| 28 | 2026-11-26 | Pflockarmbrust, Einbau (Issue #793, Probe #203 Entwurf A „Eisenwinde“) | Die Probe backt für ihre Ansicht ein; in der Ich-Sicht ist die Armbrust zu groß und rechts angeschnitten | Breite Waffen werden in der Ich-Sicht kleiner gebacken, siehe Abschnitt „Breite Waffen in der Ich-Sicht“. Der Pflock ist ein eigener Knoten, die Waffe hat zwei Haltungen (gespannt, entspannt), das HUD-Zeichen ist ein kleines Rendering des Modells und größer als bei den schmalen Waffen (`SCALE` 1,7), damit der Bogen lesbar bleibt (vorläufig) |
| 29 | 2026-11-28 | Throwing Knives, Probe (Issue #204, Entwurf a „Aderlass“ und b „Kreuzblatt“) | Urteil des Auftraggebers: „3 wurfmesser sind ok. Das Design stimmt überhaupt nicht. Der agent soll sich einmal die gesamte bibliothek anschauen und sich an den Modellen, die es ins Spiel geschaft haben orientieren.“ Dazu später: „Die designer sollen im Grunde nicht das vorhandene als benchmark nutzen, sondern sich stetig selbst verbessern. Sie können sich an den Dateien, die bereits gebaut sind orientieren, sollen aber eigene Stile entwickeln und fortlaufend besser werden.“ a und b waren ohne Blick auf den Bestand entstanden: dunkle Klinge mit durchlaufendem hellem Saum, Blutrot auf 12–20 % der Ansicht (Bestandswaffen: 0 %), kein brauner Griff | **Vor jedem neuen Modell den Bestand ansehen, als Orientierung, nicht als Vorlage:** Der Designer kennt die Welt, in die das Stück kommt, baut aber nichts nach und entwickelt eine eigene Handschrift. **Das Probeblatt zeigt das neue Stück in einem Bild und Maßstab neben mindestens zwei Bestandsmodellen derselben Art,** damit man sieht, ob es in dieselbe Welt gehört (nicht, ob es gleich aussieht). **Geschosse werden zusätzlich aus Sicht des Werfers gezeigt** (im Flug von hinten und im Ziel aus Wurfweite): dort bleiben nur wenige Bildpunkte, Seitenansichten täuschen |
| 30 | 2026-11-28 | Throwing Knives, Probe Runde 2 (Issue #204, Entwurf e „Schwarzrücken“) | Urteil des Auftraggebers: „E ist gut, das Modell soll aber etwas weiter in den Ärmel Ragen. Sieht grade aus, als würde er alle drei messer am untersten Ende halten.“ Die ganze Griffwicklung stand vor der Manschette (Klingenansatz 70 mm vor dem Haltepunkt des Ärmels, Skriptmaß), nur der Ringknauf steckte im Ärmel | **Die Manschette steht für die Faust: Bei Stücken ohne sichtbare Hand steckt mindestens die hintere Hälfte des Griffs im Ärmel.** Sichtbar bleibt höchstens die vordere Griffhälfte, also das Stück zwischen Faust und Klinge; steht der ganze Griff frei, sieht es aus, als hielte die Figur die Waffe am letzten Ende. Bei den Wurfmessern: Klingenansatz 40 mm vor dem Haltepunkt bei 42 mm Wicklung (Stand Runde 3; abgenommen sind 12 mm, siehe Schluss dieser Regel) (Bestand zum Vergleich: bei der Silberklinge sitzt die Parierstange an der Manschette, der Griff ist ganz verdeckt). Mehrere Stücke in einer Hand fächern um einen Punkt im Ärmel auf, nicht davor. Geprüft wird in der Ich-Sicht 854 × 480, nicht in der Seitenansicht. **Kein Teil des Stücks sticht durch Manschette oder Ärmelstoff** (Auftraggeber 2026-11-28: „40mm und etwar 25 mm nach links, damit das Modell nicht in den Ärmel clipt“): durch den Deckel der Manschette darf der Griff eintreten, jede andere Wand des Ärmels bleibt heil, auch für Teile, die im Ärmel verborgen sind (Ring, Band). Geprüft wird an der Geometrie, nicht am Standbild: jedes Dreieck des Stücks gegen jedes Dreieck des Ärmels (`mathutils.bvhtree`, Deckel ausgenommen, Ergebnis null), dazu ein Bild aus einer zweiten Kamera. Ein Versatz wird in kleinen Schritten abgetastet und nahe der Mitte des freien Fensters gelegt, nicht nach Augenmaß gesetzt: der Ärmel knickt hinter der Manschette ab, wer vorn Platz schafft, sticht hinten durch (Wurfmesser bei 40 mm: frei nur von 1,5 bis 5,5 mm nach links; bei 25 mm stehen Griffe, Ringe und Bänder aus der linken Ärmelwand). **Ist das freie Fenster zu schmal, um das Stück sichtbar mittig in die Öffnung zu setzen, wird zuerst das Fenster geweitet** (Fächer im Ärmel enger, verborgene Teile kürzer), und es wird gemessen, wo das Stück im Bild durch die Öffnung tritt. Variante 4b (8 mm nach links, Drehpunkt 70 statt 85 mm, kürzere Bandenden; frei von 0 bis 13,5 mm) war am 2026-11-28 zunächst gewählt und kam zurück, weil sich die drei Griffwicklungen im Bild um bis zu 14 Bildpunkte überdeckten und als ein Bündel lasen (Auftraggeber: „Messer Staffeln, ist wichtig für das Drop modell. außerdem könnten sie noch 10cm weiter in den Ärmel ragen. Muss dann natürlich schauen, dass kein sichtbares clipping vorhanden ist.“). **Mehrere Stücke in einer Hand werden gestaffelt, bis sie sich im Bild nicht überdecken und sich vor dem Deckel der Manschette nicht durchdringen** (gemessen in Bildzeilen und Dreieckspaaren, nicht geschätzt). Hinter dem Deckel dürfen die abgeschnittenen Stümpfe eines Handmodells ineinanderstecken, weil sie aus keiner Richtung zu sehen sind (s12: 86 Dreieckspaare Messer gegen Messer am Blatt der Runde 5, 108 an der geschriebenen Datei `messer-e-hand-s12.glb`, alle hinter dem Deckel); gegen den Ärmel bleibt das Ergebnis auch dort null. **Ein Stück, das schräg durch den Ärmel läuft, geht tiefer nur als Handmodell, das hinter dem Deckel der Manschette abgeschnitten ist** (der Schnitt wird geschlossen, Regel 21); Geschoss und Beute bleiben das ganze Stück, und das Handmodell wird in keiner Bewegung aus der Manschette gezogen. Abgenommen ist Variante s12 aus Runde 5 (2026-11-28): Staffel 0 / 6 / 12 mm entlang der Dicke, Klingenansatz 12 mm vor dem Haltepunkt, Drehpunkt 62 mm, 8 mm nach links (frei von 6 bis 12 mm am Blatt, von 5 bis 14 mm an der Datei), ganze Klinge und Stahlhals sichtbar, Wicklung fast ganz im Ärmel. **Einbau ins Spiel (Issue #821):** Handmodell `assets/models/throwing_knife_hand.glb`, ganzes Messer `assets/models/throwing_knife.glb` (Flug, Ziel und HUD-Zeichen `icon_knives`), beide aus `tools/models/throwing_knives.py`, Byte für Byte die Dateien der Runde 5. Die Haltung steht in `ThrowingKnivesPose` (`SilverAndAsh.Core`); die Dreiecksprüfung dieser Regel läuft dort als Test bei jedem Lauf (`ThrowingKnivesPoseTests`: jedes Dreieck der Messer gegen jedes des Ärmels, Deckel ausgenommen, in Ruhe und Tick für Tick durch drei Würfe und das Nachladen; Ergebnis null), nicht mehr nur als Blender-Skript. Beim Nachladen schließt der Fächer auf 16° statt der 15° der Bewegungsprobe: bei 15° schneiden sich die Griffe vor dem Deckel, bei 16° nicht (eigener Test). Das Handmodell bleibt in jeder Bewegung in der Manschette; im Tick des Loslassens verschwindet es, und das ganze Messer fliegt aus dem Weltzustand. Außerhalb der Hand liegt das Messer mit der Breitseite zum Werfer, im Flug und im Ziel (hochkant ist es aus 3 m ein Strich von 4 mm; vorläufig, Entscheidung beim Einbau). In Stein hinterlässt es nur eine Kerbe von 3 cm statt des Einschussflecks von 12 cm, der das Messer verdeckte |
| 31 | 2026-11-28 | Throwing Knives als Beute, Probe Runde 1 bis 4 (Issue #819) | Urteile des Auftraggebers: „Mir gefällt A, aber bitte ohne die unterlage, frei schwebend.“ Zur Stufenanzeige als Knoten oder Band: „Das system sollten wir nochmal überarbeiten. Ein pulsierender schimmer effekt in der jeweiligen farbe wäre sinnvoll.“ Zur Vorlage der drei Bauarten: „A, B und C. A mit etwas flüssigerem übergang zwischen den stufen. Der schimmer (B) ist bei Gold etwas zu stark. Den effekt C etwas Subtiler, kleinere partikel, vllt. ein paar mehr.“ | **Beute mit Seltenheitsstufe schwebt frei, ohne Platte. Ihre Stufe zeigt ein Schimmer in der Stufenfarbe aus drei Teilen:** Aufleuchten des Stücks in 8 Stufen (Puls 1,73 s), ein gerasterter Bodenschein (Puls 2,6 s) und 9 kleine Funken (Kante 3 cm, die oberen 2 cm). Münzen und Schlüssel haben keine Stufe und bleiben, wie sie sind. Der Bodenschein verstößt nicht gegen „Kein weiches Glühen“, weil er ein hartes Punktraster ist, am Bildpixel festgemacht und gezeichnet wie die Frostscheibe; er ist damit die zweite Ausnahme von „Dithering in der Textur: keines“. Seine Stärke wird je Stufe gemessen und angeglichen (Faktoren Worn 1,25, Forged 0,98, Royal 0,40, Vampiric 0,76), nicht geschätzt. Die Funken der Beute liegen bewusst an der unteren Grenze von „Wenige, grobe Teilchen“ (3,4 Pixel in 3 m, 1,3 Pixel in 8 m): kleiner oder mehr wird es nicht, und für andere Effekte gilt die Stilregel unverändert. **Effekte und Bewegungen werden dem Auftraggeber als Film vorgelegt, nie nur als Standbild** (Urteil an #204: „Erst als Film zeigen“); das Blatt mit Einzelbildern und Messwerten bleibt daneben Pflicht. |
| 32 | 2026-11-29 | Waffen-Bild als drehendes Modell (Probe #836, Einbau #838) | Urteil des Auftraggebers an der Probe #836: Bauart A „Kreisel“ gewählt, nur das Aufleuchten in der Stufenfarbe; Bodenschein und Funken im Feld nicht. Die flachen Waffen-Zeichen entfallen | **Überall, wo eine Waffe als Bild erscheint (HUD-Felder, Ausrüstungsseite), dreht sich ihr 3D-Modell:** 35° geneigt, eine volle Drehung in 5,2 s wie die Beute am Boden, dazu nur das Aufleuchten in der Stufenfarbe (8 Stufen, Puls 1,73 s); kein Bodenschein, keine Funken. Jedes Feld dreht mit eigener Phase. Das Bild ist 32 × 24 groß (bei 854 × 480), die Feldgröße des HUD bleibt; es wird vierfach fein gerendert und hart verkleinert (kein Glätten, Regel 20), damit dünne Teile nicht flimmern. Die Wurfmesser stehen als drei Messer im Fächer, Spitzen unten. Eine Waffe ohne Modell (heute Gewehr und Donnerbüchse) behält ihr flaches Zeichen, bis ihr Modell da ist. Die Rechnung steht in `WeaponPicture` (Core). **Vorläufig (bis zum Urteil am Film):** Das Aufleuchten ist im Bild schwächer als an der Beute (0,10 bis 0,45 statt 0,20 bis 0,70), weil die Waffe bei vollem Schimmer in 32 × 24 fast einfarbig wird; die Werte stehen bei `LootShimmer`. Damit ersetzt diese Regel den Satz aus #393 über kleine Renderings mit fester Kamera; für Gegenstände gilt er weiter. |
| 33 | 2026-12-07 | Jäger für die Key-Art, Runde 17 bis 19 (Issue #938) | Urteile des Auftraggebers: „Konnte noch etwas kontrastreicher werden. Schattierungen könnten auch helfen“ und „Das untere Ende des Mantels darf ruhig auch etwas schattierter und verschmutzter sein“. Die Figur wirkte mit flachen Texturflächen kahl und statisch; erst gebackene Schattierung gab ihr Tiefe. Danach: „Schattierungen sollten als Standard für den Grafikdesigner aufgenommen werden.“ | **Jedes neue oder überarbeitete Modell trägt gebackene Schattierung in der Textur bzw. den Eckenfarben**, zusätzlich zum Licht beim Rendern: (1) **Verdeckung je Ecke** (Umgebungsverdeckung, englisch *ambient occlusion*, kurz AO): Fugen, Achseln, Falten, Übergänge zwischen Teilen werden dunkler. (2) **Schlagschatten von Überhängen** (Krempe, Kragen, Schulterstück, Gürtel) auf die Teile darunter; auf Gesichtern nur halb so stark, damit das Gesicht lesbar bleibt (Regel 2). (3) **Lichtkanten** an oberen, vorstehenden Kanten. (4) **Säume und Enden** (Mantelsaum, Stiefel, Fuß einer Säule) werden zum Boden hin dunkler und tragen Schmutz in der Farbe des Untergrunds. Alle Stufen kommen **nur aus der Palette** (bei loser Einrichtung aus der Prop-Palette, Farbregel 9, vorläufig; je Reihe eine Stufe dunkler oder heller), es entsteht keine neue Farbe, und die Farbgrenze der Textur gilt weiter. **Keine feine Körnung**: Rauschen von einem Texel wirkt aus der Nähe wie Kratzer; Verläufe und Flecken sind mindestens 2 × 2 Texel groß. Licht von oben, nie aus einer Laternenrichtung (Zeile „Licht in der Textur“). Vorbild sind die Bausteine `ao_ecken`, `schlagschatten_ecken` und `schattieren` in `tools/models/textur_bausteine.py` (#938); wer sie braucht, nutzt und erweitert sie statt neu zu bauen. Bestehende Modelle im Spiel werden nicht nachträglich geändert, nur bei einer Überarbeitung. |
| 34 | 2026-12-20 | Ghul kriecht, Probe #981 Runde 1 und Einbau (Issue #1293) | Urteil des Auftraggebers: „Die ellenbogen knicken in die falsche richtung.“ Die Rechnung für Arm und Bein (zwei Gelenke, ein Ziel) hat zwei Lösungen; die Probe nahm in manchen Phasen die falsche, und der Ellbogen knickte nach vorn | Ein Gelenk mit zwei Lösungen behält die Beugerichtung der Ruhehaltung, in jeder Phase und auch beim Einblenden und Ausblenden: beim Arm der Ellbogen nach hinten, beim Bein das Knie nach vorn. Ein Test prüft das Vorzeichen der Beugung über den ganzen Schritt (`GhoulPoseTests`), mit Gegenprobe |
| 35 | 2026-12-20 | Ghul kriecht, Probe #981 Runde 1 und 2 (Issue #1293) | Urteil des Auftraggebers: „Wär auch cool, wenn er die hüfte etwas höher hat und auf den füßen kriecht“, dann zu Runde 2: „Etwas höher“. Die erste Fassung lag mit Knien und Unterarmen am Boden | Vierbeiner kriechen auf Hand und Fuß, das Knie bleibt frei: Hände und Zehen tragen, die Hüfte liegt um 0,55 bis 0,6 m (Ghul), die Gelenke kommen nicht auf den Boden. Auflagepunkte stehen in der Welt still, solange sie tragen |
| 36 | 2026-12-22 | Texturgröße der Bausteine und Requisiten (Issue #610) | Die Regel nannte 64 × 64 für Requisiten und Wandstücke; angenommene Säulen (280 × 384), Wandnischen (256 × 232 und 256 × 240) und Treppen (256 × 512) lagen weit darüber, ohne dass eine Regel sie deckte (Review PR #607). Eine Pixelzahl sagt nicht, wie grob ein Stück im Spiel aussieht | **Texturgröße nach Texeldichte (Richtwert wie alle Texturgrenzen).** Gemessen in Pixeln je Meter (px/m) mit `python tools/models/texeldichte.py`: je Dreieck die Wurzel aus UV-Fläche in Pixeln durch Fläche in der Welt, je Modell der flächengewichtete Median; zeichnet das Spiel ein Modell vergrößert, teilt man durch den Faktor (`--massstab`). (a) Mauerwerk, das die Level-Kacheln fortsetzt (Wandpfeiler, Säule, Deckenbogen, Nische, Tür- und Gitterrahmen, Treppe, rissige Wand): Median 56 bis 72 px/m, das Level hat 64. Mauerwerk unter 1 m² fällt unter (a), nicht unter (c). Ausnahme (Leitung, 2026-12-22, vorläufig): Die Führungen des Fallgitters (`portcullis_guide_a` bis `_d`) bleiben bei 44 px/m, weil sie im Stein sitzen. (b) Alle anderen Requisiten ab 1 m² Oberfläche (Türen, Gitter, Kisten, Brunnen, Teleporter): Median höchstens 128 px/m, Ziel 64; nach unten keine Grenze. (c) Kleinteile unter 1 m² (Gegenstände, Beute, Einsätze einer Nische): keine Dichtegrenze, die Textur begrenzt sie – Richtgröße 64 × 64, höchstens 128 × 128. (d) Kein Baustein und kein Requisit hat eine Textur mit mehr als 131 072 Pixeln oder mit einer Seite über 512; die Form ist sonst frei (256 × 512 und die Säule mit 280 × 384 sind erlaubt). Dreiecke, die nur eine Stelle der Textur lesen (einfarbig), zählen nicht in den Median; hat ein Modell nur solche, hat es keinen Median, und für die Dichte gibt es nichts zu prüfen. Die 1 m² sind die Oberfläche in Spielgröße, also mit dem Zeichen-Maßstab. Figuren und Waffen haben eigene Grenzen (Regeln für Modelle) |
| 37 | 2026-12-22 | Brunnen „Sirius' Relief“, Runde 1 (Issue #1410) | Urteil des Auftraggebers: „Der Hundebrunnen gefällt mir vom design her. Allerdings passt der hund mir nicht thematisch. Die spitze des quellsteins sehe ich da“. Der Hund kam allein aus dem Namen (Sirius, der Hundsstern) | **Ein Motiv muss zur Welt passen, nicht nur zum Namen des Stücks.** Tier, Figur oder Zeichen an einem Stück braucht einen Grund in der Welt: wer hat es gebaut, wofür, was glauben die Leute dort. Ein Wortspiel mit dem Namen genügt nicht. Trägt ein Motiv den Entwurf, liegt der ersten Runde auch ein Entwurf ohne dieses Motiv bei, damit sich Form und Thema getrennt beurteilen lassen (hier kam die Spitze aus so einem Entwurf). |
| 38 | 2026-12-23 | Brunnen „Sirius' Relief“, Runde 2 (Issue #1410) | Urteil des Auftraggebers: „Nachbessern“, auf die Frage der Leitung, ob das Stück so bleibt oder Strahlen und Münzen nachgebessert werden; einen eigenen Grund nennt er nicht. Befund im Bild: Die Strahlen waren von der Seite nur dünne Streifen | **Fallendes Wasser hat Tiefe.** Ein Strahl ist ein geschlossener Körper, der aus jeder Richtung als Wasser lesbar ist, auch genau im Profil, keine dünne Bahn. Jede Vorlage mit Wasser zeigt deshalb eine Ansicht genau von der Seite in Spielauflösung (854 × 480; Muster: `design/proben/grafik/brunnen-1410/ansichten/strahl_seite_spielbild.png`). Ein freies, großes Profilbild ohne Raum darf dazukommen, ersetzt sie aber nicht (Muster: `strahl_profil.png` im selben Ordner). |
| 39 | 2026-12-25 | Waffen als Beute, eine gemeinsame Ausrichtung (Issue #999) | Erstes Urteil: „Passt. es sollte jedoch eine Standart ausrichtung für waffen geben (Lauf/Spitze schräg nach unten)“. Nach dem Versuch mit 35° nach unten: „Ne, bleiben doch bei der uhrsprünglichen ausrichtung“ | **Waffen, die als Beute liegen oder schweben, liegen mit Spitze bzw. Lauf nach oben (35° angehoben), Peitsche und Wurfmesser („Dreistich“) in der abgenommenen Form. Der Versuch, alle 35° nach unten zu neigen, wurde am 2026-12-25 abgelehnt.** Nichts steckt im Boden: Der tiefste Punkt schwebt 0,12 m darüber, auch bei den Wurfmessern. |
| 40 | 2026-12-25 | Stufenfarben „Satz B“ im Spiel (Issue #1556) | Urteil des Auftraggebers: „dein rat“ zum Rat, nur die blaue Schrift heller zu machen und sonst zu übernehmen. | **Kleine Schrift in Stufenfarbe muss auf dunklem Grund lesbar sein (mindestens 4,5 : 1).** Ist die Stufenfarbe dafür zu dunkel, bekommt nur die Schrift eine hellere Stufe derselben Reihe (`TierLooks.BrightLettering`), und sie muss auch bei Farbfehlsichtigkeit von den anderen Stufen zu unterscheiden sein (`tools/palette/farbabstand.py`). **Ausnahme:** Die abgenommene rote Schrift der Stufe Vampiric bleibt, obwohl sie nur 2,0 bis 4,0 : 1 erreicht (Review von PR #1643): Das Urteil änderte nur die blaue Schrift. |
| 41 | 2026-12-25 | Arm an der Silberklinge (Issue #1661) | Urteil des Auftraggebers: „Zudem ist seit die Haltung der hand geändert wurde, der arm wieder verdreht.“ Der Ärmel hing starr an der Hand; als sie sich um den Griff drehte, drehte sich der Unterarm um 40 Grad mit | **Wer Hand oder Waffe ändert, dreht die Hand, nicht den Arm.** Der Arm folgt der Armnorm (`armnorm.json`); eine neue Armhaltung braucht die Abnahme des Menschen |
| 42 | 2026-12-26 | Ankündigung des Konters (Issue #1087) | Urteil des Auftraggebers: „Zudem sollte die Animation für die Augen überhiolt werden. es sollte ein kurzes aufblitzen in sternform sein, gut erkennbar.“ | Statt des roten Leuchtens (Urteil 22) ein kurzer Stern in den Augen, genau wenn das Zeitfenster für den Konter öffnet, bei jedem Gegner, den man kontern kann. Form, Größe und Farben (Kern Gold, Rand Blutrot); abgelöst durch Urteil 43 |
| 43 | 2026-12-26 | Blitz und Treffer beim Konter (Issue #1087) | Urteil des Auftraggebers zum großen Stern: „Das Thefferfeedback für konter könnte besser sein und der Stern sollte eher ein blitzeffekt in den augen sein. auffällig aber nicht so groß, dass das gesamte gesicht bedeckt wird. In beiden augen des Ghouls“. Zur Kamera nach drei Fassungen (Wackeln, Zoom hinein, Zoom hinaus): „2 Zoom hinein“ | **Eine Warnung sitzt auf dem Körperteil, das sie meint, und lässt das Gesicht frei:** ein kleiner Blitz je Auge statt eines Sterns davor. Der Konter bekommt den leichten Zoom hinein; Wackeln und Zoom hinaus liegen im Archiv (`design/archiv/code/konter-kamera-1087/`). Blitz, Einschlag und Zoom hat der Mensch am 2026-12-26 am fertigen Stand abgenommen („Abnahme 1705“). Aus dem Spieltest vom 2026-12-29: „Außerdem ist der stern nicht vollständig rot - abendern“ (#1798) |
| 44 | 2026-12-26 | Gorms Halle, Probe Runde 1, Fassung A (Issue #1585) | Urteil des Auftraggebers: „a ist gut, aber die fenster passen nicht zu den Katakomben. Zudem ist keine Decke Drin.“ In der Stirnwand saß ein zugemauertes Doppelfenster, und die flache Decke ging im Dunkeln unter | **Keine Fenster in den Katakomben, auch keine zugemauerten: Unter der Erde gibt es kein Draußen.** An ihre Stelle kommt, was nach unten gehört: Wandgräber, Schädel- und Kerzennischen, Pfeiler, Ketten. **Ein hoher Raum braucht eine Decke, die man im Spiellicht als gebaut erkennt** (Bögen oder Rippen auf Säulen und Pfeilern); geprüft wird sie am Bild vom Eingang und aus der Mitte |
| 45 | 2026-12-26 | Gorms Halle, Probe Runde 2 (Issue #1585) | Urteil des Auftraggebers: „Sieht gut aus. Die feuerschahlen neben den Kerkerketten sind zu viel. Die nischen dürfen abwechslungsreicher sein. es muss nicht symmetrisch sein.“ Acht gleiche Schalen und gespiegelte Wände wirkten gesetzt statt gewachsen | **Ein großer Raum erzählt, was in ihm geschehen ist, statt sich zu spiegeln:** Gegenüberliegende Wände unterscheiden sich, gleiche Nischen liegen nie nebeneinander, und Füllung, Zustand und Abstand folgen einer kurzen Geschichte, die vor dem Bau feststeht. **Neben einem Blickfang steht kein zweiter:** große Lichtquellen wenige und mit Grund, am Blickfang höchstens Kerzen |
| 46 | 2026-12-24 | Zerbrochene Zustände der Props (Probe #1533, Runden 2 und 3) | Befund der Leitung nach Runde 2: Beim Regal ragte das Giebelbrett frei in die Luft, am Sarg schwebte der Deckel an der Bruchstelle. Urteile des Auftraggebers: zu Karren und Regal angeschlagen „passt.“, zu Regal und Sarg zerbrochen (Runde 3) „Ja, übernehmen“ | **Bruchstücke liegen sichtbar auf: Nichts ragt oder schwebt frei in der Luft** (von der Leitung abgeleitet). Geprüft von allen Seiten, auch von hinten |
| 47 | 2026-12-24 | Licht im Raum (Issue #1409) | Regel des Auftraggebers, ohne vorgelegtes Stück: „Licht sollte immer auch eine Quelle haben.“ | **Kein Licht ohne sichtbares Stück;** Auslegung der Leitung unter „Farben“ |
| 48 | 2026-12-25 | Wandgrab mit Sarkophag (Issue #1646) | Urteil des Auftraggebers zum Vergleichsbild aus #1629: „Die Figur in der grabnische soll weg.“ | **Keine liegende Figur auf dem Sarkophag.** Die Deckplatte bleibt leer, ohne Ersatzstück (Auslegung der Leitung im Issue) |

## HUD (entschieden, Issue #341)

**Gewählt: A3, Silberfassungen auf einer Linie, mit reicher Verzierung (V3); vom Menschen am 18.11.2026 in der überarbeiteten Fassung von Runde 6 abgenommen.** Vorlage: `design/proben/grafik/hud-vorlagen/hud_runde4.py` (`main6`, Endbild `runde6/r6-V3-final-854.png`, 854 × 480; Blatt `runde6/blatt-runde6.png`). Das Layout stammt aus Runde 3 A.

**Maße (854 × 480):**

- Alle unteren Fassungen enden auf **einer gemeinsamen Grundlinie, 6 px über dem unteren Rand (y = 474)**; jede ist 30 px hoch, der Silberrahmen 3 px, innen dunkler Grund. (Bis Issue #387: y = 477.)
- Links die Gegenstände (je 30 px breit), Mitte eine Fassung, 360 px breit, mit Leben (Balken) und fünf Ausdauer-Segmenten, beide ohne Zahl, rechts vier Waffen (je 38 px). Die Abstände folgen der Abstandsregel unten.
- Oben: Stufe, Erfahrung und Fähigkeit links, darunter der gelbe Hinweis „[X] to level up“, solange ein Segen wartet; der Boss-Balken mit Namen in der Mitte (siehe „Gorms Lebensbalken“); Silber und Schlüssel rechts. Aufnahme-Meldung über der linken Gruppe (bei offener Menü-Seite rechts unten, Issue #1261).
- **Verdeckt: 6,7 bis 8,3 % des Bildes** in den Szenen hud-calm, hud-weapons, hud-items, hud-skillpoint, hud-boss (854 × 480, gemessen am 2026-11-18 als Unterschied zum Foto ohne HUD); bei der Abnahme von A3 mit Verzierung waren es 9,3 %, A3 ohne Verzierung 9,0 %, Runde 3 A 23,2 %.

**Silber (Palettenstufen):** Reihe Eisen `IRON3` bis `IRON7` plus ein helles Silber (226, 228, 230), jeweils zu 80 % zu Grau entsättigt, damit es nicht bläulich wirkt. Fünf feste Stufen je nach Flächenneigung: Lichtkante oben und links hell, Schattenkante unten und rechts dunkel, dazu Punktkörnung. Kein Verlauf, kein Chrom-Glanz, kein weiches Leuchten. Rot nur für Leben. Gold nur für die Aufnahme-Meldung, den Erfahrungsbalken und den Hinweis zum Aufsteigen (Issue #387); alles andere bleibt neutrales Silber.

**Regeln:**

- **Silber statt Stein.** Die Steintextur im HUD ist abgelehnt (Urteil des Menschen).
- **So wenig Spielbild verdecken wie möglich**; Richtwert **unter 10 %**, gemessen am fertigen Bild.
- Layout von Runde 3 A; **Leben und Ausdauer ohne Zahl im HUD, Zahlen auf der Tab-Seite** (#347); Munition, Silber, Stufe und Schlüssel behalten ihre Zahl.
- **Alle Fassungen auf einer Grundlinie**; jede Anzeige hat ihren eigenen dunklen Grund, damit Zeichen auf jedem Spielbild lesbar bleiben.

**Abgelehnt:** A1 (geschlossene Leiste, 12,9 %): verdeckt zu viel. A2 (offener Rahmen, 6,1 %): Zeichen stehen ungeschützt auf dem Spielbild.

**Schrift (Urteil des Menschen, Issue #355): A „Kapitell“.** Eigene Pixelschrift für HUD und Menüs: schlichte Kapitälchen mit kleinen Serifen; Versalhöhe 7 px, Kleinbuchstaben 5 px als kleine Versalien, Zeichenbreite 3–5 px, Abstand 1 px, Leerzeichen 3 px. Pixelmuster und Skripte: `design/proben/grafik/schrift/` (Blatt `blatt-schrift.png`). Cinzel kommt nicht ins Spiel. Menü-Überschriften 3-fach, Einträge 2-fach. **Offen für den Einbau:** eine größere Zahlengröße für Stufe und Munition fehlt noch (Versalhöhe 7 px statt 9–11 px bei Cinzel). Seit Issue #388 steht die Munition 2-fach (14 px), siehe „Munitionszahl“.
- **Verzierung (Runde 5 und 6, Urteil des Menschen: V3, dann überarbeiten):** Ein Motiv an allen Fassungen ab 24 px Breite, immer im selben Silber: Rautenniete in den vier Ecken, Spitzgiebel mit Auge oben in der Mitte (der dünne Doppelrahmen innen ist seit Issue #387 entfernt), an Fassungen über 100 px Breite zusätzlich Fialen mittig an den Enden. Rot und Gold bleiben, wie sie sind; kein Rot als Signalfarbe in der Verzierung.
- **Regeln aus dem Feinschliff (Runde 6):** Licht kommt überall von oben links, auch an den kleinen Teilen (Nieten, Giebel, Fialen nutzen dieselbe Lichtregel wie der Rahmen). Alle Mittelpunkte liegen auf dem Pixelraster, die Giebelbreite passt zur Fassung (gerade oder ungerade), damit die Form spiegelgleich bleibt. Verzierung ragt nie aus dem Bild; Fialen sitzen mittig auf der Fassungskante. Zeichen in kleinen Fassungen so groß, dass sie im 4-fachen Ausschnitt eindeutig lesbar sind (Waffenzeichen 10,5 statt 9,5).

**Nicht gewählt:** V1 (nur Eckrauten): wirkt kaum anders als ohne Verzierung, das HUD bleibt zusammengewürfelt. V2 (Ecken und Giebel): gut, aber ohne Doppelrahmen und Fialen wirken die langen Fassungen noch kahl. Beide bleiben verworfen; wer die Verzierung später ändert, geht von V3 aus.

**Feinschliff nach dem Spieltest (Urteile des Menschen, Issue #387):**

- **Kein Innenrahmen:** Im dunklen Grund einer Fassung steht kein zweiter, grauer Rahmen, auch nicht der helle Ring der aktiven Fassung an der Stufe. Den Ring trägt nur noch die gewählte Waffe, weil er dort die Wahl anzeigt.
- **Keine Markierung auf dem Lebensbalken:** kein senkrechter roter Strich am Füllstand; der Balken selbst zeigt das Leben.
- **Erfahrung golden**, der Hinweis „[X] to level up“ gelb in derselben Goldfarbe, links unter Stufe und Erfahrung.
- **Ein Abstand für alles (6 px):** zwischen den Körpern benachbarter Fassungen (Silberrahmen ohne Nieten und Giebel) und vom Körper zum Bildrand. Die Nieten ragen 3 px über, bei 6 px berühren sich die Verzierungen gerade. Was über oder unter einer Reihe steht (Aufnahme-Meldung, Hinweis, „Consecrated“), hält 6 px zur Verzierung dieser Reihe.
- **Innen gleich verteilt:** Die Inhalte einer Fassung teilen sich den dunklen Grund mit gleich großen Lücken zum Rand und untereinander; ein einzelner Inhalt steht mittig. Zeichen und zugehörige Zahl (Münze und Silber, Schlüssel und Anzahl, Auge und Meldung) stehen 3 px auseinander.
- Die Regel steht als Rechnung in `HudLayout` (Core); die Tests in `HudLayoutTests` prüfen sie für alle Bildbreiten.

**Munitionszahl (Issue #388, vorläufig – Urteil des Menschen steht aus):**

- **Eine große Zahl statt Ziffern neben den Feldern:** In den Waffenfeldern steht nur noch das Waffenbild. Die Patronen der gewählten Fernwaffe stehen groß (Zahlengröße 2-fach, Versalhöhe 14 px) mittig über der Waffenreihe, daneben klein (1-fach) die Magazingröße: `6 / 7`. Groß und klein stehen auf einer Grundlinie, 3 px auseinander, mittig auf ihrem Grund (nächster Punkt).
- **Dunkler Grund (Issue #1550; vom Menschen am 2026-12-27 abgenommen: „abnahme 1550“ zur Vorlage, „Abnahme 1736, 1738“ zum fertigen Stand):** Ohne Grund ging die Zahl vor hellen Waffen und Ärmeln unter. Sie steht in einer kurzen Lanze (`frame_rounds`, `tools/hud/hud_munition.py`): Zeichnung, Silber, Nieten und Grund des Geldfelds, 74 × 28 statt 126 × 28, mittig über den beiden mittleren Nischen, Unterkante 6 px über den Nischenspitzen. Die Lanze hat für jede Zahl dieselbe Lage und Größe und kommt und geht mit der Zahl. „Consecrated“ steht darüber, 6 px über ihrer Verzierung.
- **Neutrales Silber, kein Rot.** Die große Zahl in der Hauptfarbe, die Magazingröße in der leiseren Farbe; beim Nachladen wird auch die große Zahl leise. Die Null bleibt durchgestrichen (Schrift „Kapitell“).
- **Nahkampf:** Solange die Nahkampfwaffe in Gebrauch ist (Aufladen, Schlag, bis sie wieder bereit ist), verschwindet die Zahl.
- **Vorrat:** Munition ist unbegrenzt (ADR 0008); hinter dem Schrägstrich steht deshalb die Magazingröße, nicht ein Vorrat.
- Verdeckt bei 854 × 480 in `HudLayoutTests` gerechnet: 7,2 % (Rechtecke der Teile und Texte, also eher zu viel). Fotos: `design/proben/grafik/hud-munition/`.

**Nachlade-Schleier und Skillpunkt-Schein (Issue #389, nach dem Spieltest vom 18.11.2026):**

- **Schleier nur im Waffenfenster (Urteil des Menschen):** Der dunkle Schleier beim Nachladen liegt nur auf dem dunklen Grund innerhalb des Silberrahmens, nie auf dem Rahmen oder darüber hinaus. Zu Beginn deckt er den ganzen Grund.
- **Schleier wandert von links nach rechts (Urteil des Menschen):** Die Vorderkante wandert mit dem Nachladen nach rechts; links wird das Waffenbild frei, rechts bleibt der Rest bedeckt. Rechnung: `HudLayout.ReloadVeil` (Core).
- **Form der Nische mit Silberschiene (Issue #1712, Urteil des Menschen vom 26.12.2026: „A“):** Der Schleier hat die spitze Form des dunklen Nischengrunds, bis in den Bogen und nie über den Rahmen (die Form liest `HudNiche` aus dem Atlasbild). Die Vorderkante ist eine Silberschiene: eine dunkle Linie, davor helles und mittleres Silber, je eine Spalte. Ist die Waffe bereit, ist der Schleier weg; nichts blitzt nach. Nicht gewählt: das Lanzettfenster (B, empfohlen war B).
- **Skillpunkt-Schein dezent (Urteil des Menschen: „zu übertrieben“):** Der goldene Schein am Bildrand bleibt Gold (Messing 5), kein Rot. **Vorläufig (Leitung, bis zum nächsten Spieltest):** halbe Stärke (`SkillPointStrength` 0,5) und halbes Band (`SkillPointBand` 6 % der Bildhöhe statt 12 %), in `ScreenEffects` (Core). Regel: Der Schein setzt auch zu Beginn weniger Pixel als der rote Rand bei wenig Leben an seiner schwächsten Stelle.
- Fotos vorher/nachher bei 854 × 480: `design/proben/grafik/effekte-389/`.

**Gorms Lebensbalken (Issue #1711, Urteil des Menschen vom 26.12.2026: „A“):**

- **Eine Lanze in der Bildmitte:** an beiden Enden spitz, Silberfassung, rotes Bleiglas wie beim Lebensbalken des Spielers. **Der Name steht darunter**, nicht im Rahmen.
- **Die Breite folgt dem Platz** zwischen Spielerbalken und rechter Anzeige: 252 bis 360 Spalten (338 bei 854 × 480), Oberkante in Zeile 11. Die Mitte geht vor der Breite.
- **Solange Gorm lebt, zeigt der Balken mindestens 12 Spalten Rot** (`HudLayout.BossLeastLit`); sonst steckte der Rest hinter der linken Spitze und der Balken sähe leer aus.
- **Viertel als Kerben mit Nieten** oben und unten. Das gilt nur für den Boss; der Balken des Spielers bleibt ohne Markierung.
- **Frisch Verlorenes steht 0,35 s hell und läuft in 0,25 s nach** (abgenommen mit dem fertigen Stand: „Abnahme 1714“). Beim Tod verschwindet der Balken sofort.
- **Nicht gewählt:** Fassung B mit Gitterhelm und Ketten (empfohlen war B). Einschätzung des Designers, kein Urteil: Am Kampfbalken zählt die ruhige, breite Form mehr als figürlicher Zierrat.

### HUD und Menü in höherer Auflösung (entschieden, Issue #393)

**Gewählt: A „harte Pixel“; Urteil des Menschen am 18.11.2026.** Vorlage: `tools/hud/hud_hochaufgeloest.py`, Blatt `design/proben/grafik/hud-hochaufgeloest/blatt-a.png`.

- **Doppelte Auflösung, Pixel bleiben sichtbar:** keine Kantenglättung, kein weicher Schatten, Silber in 8 festen Stufen, Bayer-Raster in Verläufen. Schrift „Kapitell“ bleibt Pixelschrift (Kanten mit halben Pixelstufen, aber hart).
- **Rahmen als Metall-Relief:** in Blender gerendert (Profil aus Fase, Plateau und Stufe, vier Nieten, Licht von oben links), auf harte Pixel heruntergerechnet.
- **Nieten sind Pflicht (Issue #412, Regel 24):** Ecknieten an allen Rahmen, Reiter zusätzlich etwa alle 80 px, Lebensbalken je eine mittig zwischen zwei langen Strichen, vom Spiel gesetzt (`life_rivet`, seit #1630 auch auf dem oberen Rand: `life_rivet_top`), sodass keine angeschnitten wird; als Relief aus `tools/hud/hud_nieten.py`, nur die sechs Silberstufen. Eckwinkel und Giebel als Rahmenschmuck sind verworfen (der Giebel der Menütafel ist seit #1631 dem Spitzbogen gewichen, siehe *Menüs*). Vorher/Nachher: `design/proben/grafik/hud-nieten-412/blatt-vorher-nachher.png`.
- **Waffen zeigen überall ihr drehendes 3D-Modell (Regel 32, Issue #838),** im HUD wie auf der Ausrüstungsseite: 35° geneigt, volle Drehung in 5,2 s, Aufleuchten in der Stufenfarbe, auf harte Pixel gerechnet. Flache Waffen-Zeichen gibt es nur noch als Platzhalter für Waffen ohne Modell.
- **Gegenstände im HUD zeigen am Ende kleine Renderings ihrer 3D-Modelle** (feste Kamera, gleiches Licht für alle, auf harte Pixel gerechnet), keine eigens gezeichneten Zeichen. Bis ein Modell existiert, bleibt das heutige Zeichen als Platzhalter.
- **Fehlende Modelle:** Gegenstände Flasche, Auge, Stiefel, Rosenkranz, Halfter, Parade, Egel, Aschenherz; Waffen Gewehr, Donnerbüchse (Stand #838). Die Modelle entstehen in eigenen Issues.

**Lebensbalken A „Lanze“ (Urteil in #1577: „1 A ist es“; Einbau #1630):**

- Oben links ein **Wappenschild** mit dem Leben (groß, 2-fach) über dem höchsten Leben (klein); unter einem Viertel Leben wird sein Grund rot (dieselbe Schwelle wie der rote Bildrand).
- Aus dem Schild läuft nach rechts die **Glaslanze**: Silberfassung mit Spitze, rotes Bleiglas in Rauten, Teilstriche je 25 Punkte, Nieten oben und unten. Sie wächst mit dem höchsten Leben (144 bis 204 Spalten) und schiebt den Bossbalken nie aus der Mitte.
- Darunter eine **dünne Erfahrungslanze** aus Goldglas, die in der **Goldraute** mit der Stufenzahl endet.
- Rechts neben der Raute das Zeichen eines wartenden Segens mit dem gelben Hinweis, darunter die Skillpunkte (nicht im Entwurf gezeichnet, Lage vorläufig). Das Zeichen ist 16 × 16 und als Leiste ohne Nieten gezeichnet: Größer läge es über der Lanze, und bei dieser Größe erdrücken Nieten das Bild (vorläufig).
- **Gegner:** Der Balken eines gewöhnlichen Gegners ist die schlichte Lanze ohne Schmuck (an beiden Enden spitz, heller Stahlrand, rotes Glas in drei Zeilen, 40 × 5 Pixel nah). Elite, Elite+ und Boss bleiben.
- Teile: `tools/hud/hud_lanze.py` mit `tools/design/metall.py`.

**Doppelter Atlas (Issue #402, Teil 1 von #397):** `assets/hud/hud_parts_x2.*` und `assets/menu/menu_parts_x2.*`, Raster 1708 × 960, Maßstab 2. Er liegt neben dem heutigen Atlas, der unverändert bleibt.

- **Jedes alte Teil hat ein Gegenstück gleichen Namens** an doppelter Lage und in doppelter Größe (`layoutX/Y`, `w`, `h`, `body`, `shapes`, `slice`). Ausnahme nur Zeichen (`icon_*`): gleiche Mitte, mindestens doppelte Größe (Waffen und Gegenstände etwa 15 % größer und heller), mit 3 px Rand gegen Abschneiden.
- **Neues Teil hinzufügen:** Ein eigenes Skript hängt es an beide Atlanten an und nennt sich im Feld `source` (Vorbild `tools/hud/hud_lanze.py`); ein neues Skript wird an einer Stelle eingetragen, in `KETTE` in `tools/hud/hud_atlas_pruefen.py`, dort steht auch die Reihenfolge. `python tools/hud/hud_atlas_pruefen.py` muss ohne Fehler laufen (läuft in den Tests mit). Wer `hud_atlas_doppelt.py` ändert, prüft dazu zwei Läufe: `python tools/hud/hud_atlas_pruefen.py <Lauf 1> <Lauf 2>`.
- **Schrift ist nicht im Atlas;** das Spiel zeichnet sie. Zeichen bleiben harte Pixel (Regel 20).

**Abgelehnt: B „geglättet“** (Urteil des Menschen, 18.11.2026): Schrift und Zeichen werden weich. Blatt `blatt-b.png` bleibt als abgelehntes Probestück im Ordner.

## Menüs (entschieden, Issue #351)

**Seit dem 25.12.2026 (Issue #1631) gilt für Pausenmenü, Titel, Frage vor dem Beenden, Einstellungen und Reisefenster die gotische Tafel** (Entwurf B aus #1577; Urteil des Menschen zum HUD-Stil: „Wird der neue standard.“). Seit #1632 steht auch die Ausrüstung in der gotischen Tafel (Nietenplatte, Nischen, Schaufenster). C2 gilt darunter nur noch für die Kartenseite und die Reiter beider Seiten, bis deren eigenes Issue sie umstellt; die goldene Auswahl-Lanze haben auch sie. **Neue Fenster und Umbauten folgen [neue-menues.md](neue-menues.md):** Regel, Bausteine und Prüfliste.

- **Ein Baustein:** `TafelParts` (`Core`) mit den Teilen aus `tools/menu/menue_tafel.py`. Kein Fenster zeichnet einen eigenen Rahmen.
- **Form:** ein gerader Körper aus dunklem Grund (80 % deckend) mit Silberfassung, darüber ein Spitzbogen. Schmale Tafeln (240) tragen die hohe Lanzette (Anstieg 160), breite (454, 654) einen flachen Bogen (8, 12), damit er in 480 Zeilen Platz hat.
- **Nieten sind Pflicht:** an den Bogenansätzen, an der Spitze, an den unteren Ecken und an den geraden Seiten etwa alle 130 Einheiten eine (die Seite wird gerundet geteilt, unter 195 Einheiten bleibt sie ohne).
- **Kopf und Linie:** Die Überschrift (3-fach) steht in der Tafel, darunter eine Silberlinie mit Spitzen (180 breit); bei Einstellungen und Reisefenster trennen die vorhandenen Überschriften.
- **Auswahl:** die goldene Lanze (spitz an beiden Enden) mit goldener Schrift. Die übrigen Einträge stehen im Titel, im Pausenmenü und bei „Quit?“ hell; in den Einstellungen stehen die Zeilennamen und „Back“ in der gedämpften zweiten Farbe, die Werte hell. Zeilen unter 33 Höhe nehmen die kleine Lanze, gestaucht wird sie nicht.
- **Pausenmenü:** links, das Spiel bleibt rechts unter einem leichten Schleier sichtbar. Im Bogen vier Spitzbogenfenster aus rotem Glas, jedes ein Viertel des Lebens, von unten gefüllt.

**Gewählt: C2 „Schlank“ (Runde 2); vom Menschen am 18.11.2026 abgenommen.** Er hat nur „C2 Schlank“ gesagt; was er an C2 mag, hat er nicht begründet. Vorlage: `design/proben/grafik/menue/runde2/menue_r2.py` (Fassung `P_SCHLANK`, Blatt `blatt-menue-r2.png`, 854 × 480). C2 ist die Form von C aus Runde 1 (HUD-Silberfassung, Schrift A „Kapitell“), schlanker gesetzt:

- **Schmale, hohe Tafeln:** Halbbreite 120 px, also 240 px breit (Runde 1: 300 px). Einträge im Abstand von 62 px, Cursor 36 px hoch.
- **Hoher, steiler Giebel** über jeder Tafel (Halbbreite 15 px, Höhe 20 px), bei 1× gut sichtbar, mit kleinem Auge darunter.
- **Steile Reiter** für die Tab-Seite (Anstieg 0,62), der aktive Reiter ist 50 px hoch, mit Raute auf der Spitze.
- **Cursor:** spitze Silberfassung ohne Zierrauten links und rechts.
- **Keine Doppelungen:** einfacher Rahmen (2,6 px), kein Doppelrahmen, keine Fialen; Regler ohne Teilstriche und ohne Rauten an den Enden, Raute als Knopf.
- Gleich wie im HUD: Silber aus der Reihe IRON, harte Stufen, Gold nur für die Auswahl, kein Rot als Signalfarbe.

**Nicht gewählt:**

- **A „Schlicht“** und **B „Gefasst“** (Runde 1): vom Menschen zugunsten von C abgelehnt, Gründe nannte er nicht.
- **C in der ersten Fassung:** „Menü design C aber noch was eleganter“, also nicht elegant genug. Was „elegant“ heißt, sagte er nicht; die drei Auslegungen in Runde 2 stammen von der Leitung.
- **C1 „Fein“** und **C3 „Geordnet“** (Runde 2): abgelehnt, Gründe nannte er nicht. Einschätzung des Grafikdesigners, nicht sein Urteil: C1 hat den kleinsten Giebel und wirkt am wenigsten wie C; C3 behält viel Zierrat.

Wer die Karte oder die Reiter später ändert, geht von C2 aus, beim Cursor von der goldenen Lanze; für alle anderen Fenster, auch die Ausrüstung, gilt die gotische Tafel ([neue-menues.md](neue-menues.md)). Die Darstellung im Spiel ist Sache der Umsetzungs-Issues (u. a. #348, #349).

### Karte und Ausrüstung als ein Menü (Issue #390, vorläufig)

- **Reiter deckungsgleich:** „[Tab] Map“ und „[G] Equipment“ stehen auf beiden Seiten an genau derselben Stelle, über dem rechten Ende der Seitentafel (seit Issue #1261). Beim Blättern wechselt nur, welcher Reiter offen (gold, 8 px höher) ist.
- **Werte-Tafel der Karte** (seit #1632 nur dort; bei der Ausrüstung stehen die Werte in der Tafel unter den Gegenständen): „HUNTER“ und „BOONS“ am rechten Bildrand (8 px Abstand, seit Issue #1261; vorher links), ohne Grund, nur mit 1-px-Rahmen in gedämpftem Silber. Sie beginnt im Abstand der HUD-Regel (6 px) unter der linken oberen HUD-Gruppe einschließlich des gelben Hinweises „[X] to level up“ (`MenuLayout.SheetTopUnder`, aus `HudLayout` gerechnet, seit Issue #387 keine feste Zeile mehr) und deckt kein HUD-Teil und keinen HUD-Text zu. Überschriften 2×, Zeilen 1× wie die HUD-Texte, Namen in der zweiten Farbe, Werte in der Hauptfarbe, alle mit Schatten.
- **Die Karte steht links davon:** Sie endet 6 px vor der Werte-Tafel, damit nichts sie verdeckt (die Tafel der Ausrüstung geht seit #1632 über die ganze Breite). Links hält sie die obere HUD-Gruppe frei; wo das Bild dafür zu schmal ist (16:10), beginnt sie unter dem Hinweis „[X] to level up“ und ist niedriger.
- **Fund-Meldung bei offener Seite (vorläufig, seit Issue #1261):** „Picked up …“ steht sonst links unten über den Item-Feldern, dort liegt jetzt die Seite. Solange die Karte offen ist, steht sie rechtsbündig (6 px Abstand) über allem, was über der Waffenreihe stehen kann (Patronenzahl, „Consecrated“), und bleibt dort, auch wenn diese fehlen; bei offener Ausrüstung steht sie seit #1632 unten in der Mitte.
- **Tafeln zu 70 % deckend** (Tafel, Giebel, Reiter; seit #1632 nur noch Karte und die Reiter beider Seiten): Die Szene scheint durch, Schrift und Felder bleiben lesbar. Wird ein Menü damit unlesbar, geht die Deckkraft wieder hoch, nicht die Schrift auf schwarzen Grund.
