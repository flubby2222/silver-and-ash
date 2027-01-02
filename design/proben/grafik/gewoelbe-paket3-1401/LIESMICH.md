# Gewölbe, Säulen, Treppe, Geländer, Emporen (Probestück zu #1401)

Erzeugt mit `modelle_bauen.py` (Blender 5.3, Aufruf im Kopf des Skripts, etwa 3 Minuten) aus den neuen Bausteinen `tools/models/gewoelbe_bausteine.py` (Formen) und `tools/models/bauteil_kit.py` (Atlas, gebackene Schattierung). **Nichts im Spiel integriert.**

**Alle Bilder in `ansichten/` sind in Blender nachgestellt, keine Spielbilder.** Augenhöhe 1,6 m, 854 × 480, vorhandene Katakomben-Texturen ungefiltert, Laterne, Nebel, Farbtiefe und Punktmuster wie im Spiel (`psx.compose`), aber ohne Fackeln, Effekte und HUD. Echte Spielbilder gibt es erst mit dem Einbau. Wofür jedes Teil gedacht ist, steht in [KURZAUFTRAG.md](KURZAUFTRAG.md).

**Stand: Runde 3, Urteil vom 2026-12-23.** Der Mensch: „Der Holzboden ist abgenommen“ und „Alle weiteren Treppenbauteile auch“. Das Tragwerk der Holz-Emporen (Unterzug, Balken, Ständer, Streben) und das Eisen nennt er nicht eigens. Gewölbe, Säulen, Stein-Emporen und Steingeländer waren seit Runde 1 angenommen. Alle Urteile stehen in `docs/design/abnahmen.md`.

**Vorläufig, Auswahl der Leitung:** Eine Variante hat der Mensch nicht genannt. In den Modellen hier stecken Holz *detailliert*, Steintreppe mit Säule (Treppenkopf A) und Eisen C. Die anderen bleiben als Schalter in den Bausteinen: `kit.HOLZ[0] = "massvoll"`, `kit.EISEN[0]` auf `"stein"` oder `"rusteisen"`, Treppenkopf B als `treppenkopf_gesims_l` und `_r` in `gb.alle()`.

**Was hier liegt:** die Modelle aus Runde 3 in der vorläufigen Auswahl, die Skripte aller Runden (`runde1/`, `runde2/`, dort ist nur der Pfad zum Wurzelverzeichnis angepasst; Runde 3 in `tools/models/`) und die Bilder, auf die sich die Urteile beziehen. Alle übrigen Ansichten und die Modelle von Treppenkopf B liegen auf dem Arbeits-Branch `chore/gewoelbe-paket3-1401` (Runde 1: Commit 6a3dbca0, Runde 2: e692e1ed, Runde 3: 522955cd).

## Vor dem Einbau zu entscheiden

1. **Holz- und Eisentöne** stehen in keiner Reihe der Palette und bewusst noch nicht in der Art Bible. Holz: (16, 12, 16), (37, 29, 32), (66, 52, 45), (84, 67, 58), (93, 74, 64), (101, 81, 69), (110, 89, 76). Eisen C: (18, 15, 21), (36, 33, 37), (51, 46, 51), (70, 62, 64), (93, 83, 84), (121, 108, 107), dazu Rost (49, 32, 26), (72, 46, 32). Entweder bekommen sie eigene Reihen, die `EnvironmentPaletteTests` kennt, oder die Teile werden auf vorhandene Reihen umgefärbt.
2. **Die Wange der Steintreppe** endet auf 3,0 m statt wie in Runde 1 auf 3,125 m, damit sie in den Kämpferblock der Säule läuft. Kollision und Geländer müssen dazu passen.
3. **Die Säule am Treppenkopf** ragt bis 0,375 m vor die Mauerflucht und braucht dort einen Festkörper.
4. **Blender-Nachbau statt Spielbild:** Fackeln, Effekte und HUD fehlen in allen Bildern, Flimmern in Bewegung ist ungeprüft.
5. **Durchschuss (#1406):** Freier Anteil siehe *Schüsse*; die Kollision dafür gibt es noch nicht.
6. **Lichte Höhe unter den Emporen:** Das Issue nennt 2,75 m frei, das hält keine Empore überall ein. 2,75 m ist die Unterseite der Platte; Rippen, Balken und Konsolen hängen tiefer. Gebaut ist nichts daran, zu entscheiden sind Kollision und Kamera (Augenhöhe 1,6 m, Sprung). Gemessen an den Modellen ohne Säulen daneben (`anschluss_pruefen.py` mit `~raum8:empore,gurtbogen_empore` und den anderen Szenen), in Metern:

| Empore | überwiegend frei | niedrigste Stellen |
|---|---|---|
| Stein A (Gewölbe) | **2,25 bis 2,75:** drei Viertel der Fläche 2,50 bis 2,75, ein Fünftel 2,25 bis 2,50; im Quadrat von 2 m um die Feldmitte mindestens 2,45 | 1,97 am Bogenanfang neben den Säulen, 6 % der Fläche unter 2,25. Praktisch nirgends mehr als 2,75 |
| Stein B (Kragsteine) | 2,75 zwischen den Kragsteinen | 2,00 an den Kragsteinen, dicht an der Wand |
| Holz A (Unterzug) | 2,94 unter den Dielen, 2,75 unter den Deckenbalken | **2,44 unter dem Unterzug**, 2,00 an seinen Konsolen |
| Holz B (Ständer) | wie Holz A | 2,50 unter dem Unterzug, 2,31 unter dem Sattelholz; Kopfbänder setzen am Ständer auf 1,72 an. Die Ständer stehen frei im Raum |
| Holz C (Streben) | 2,94 unter den Dielen, 2,75 unter den Deckenbalken | 2,50 unter den Kragbalken; die Streben steigen von 1,56 an der Wand auf 2,53 in 1,6 m Abstand, ihr Kragstein beginnt auf 1,00 |

## Fassungen

Endhöhe 6 m im Kampfraum (Säule 3 m, Gewölbe 3 m), 8 m in der Halle mit Empore. Maße im 1/16-m-Raster.

| Gruppe | Modell | Dreiecke | Gedacht für |
|---|---|---|---|
| Gewölbe | `gewoelbefeld_4` + `gurtbogen_4` | 570 + 176 | Feld 4 × 4 m, Spitzbogen |
| Gewölbe | `gewoelbefeld_8` + `gurtbogen_8` | 786 + 248 | Feld 8 × 8 m, flacher Bogen, eine Säule je Ecke |
| Säule A (**Empfehlung**) | `saeule_rund_*`, `halbsaeule_*`, `trommel`, `trommel_halb` | 284, 212, 44, 32 | freistehend, an der Wand, Zwischenstück auf Höhe der Empore |
| Säule B | `saeule_buendel_*` | 452 | Räume mit Rang |
| Steinempore A (**Empfehlung**) | `empore_stein_gewoelbe` + `gurtbogen_empore` | 600 + 176 | breite Bühne auf Säulen |
| Steinempore B | `empore_stein_kragstein` | 96 | schmaler Laufgang an der Wand, 2 m tief |
| Holzempore A (**Empfehlung**) | `empore_holz_unterzug` | 388 | Unterzug von Säule zu Säule, unten frei |
| Holzempore B | `empore_holz_staender` | 508 | eigene Ständer mit Kopfbändern |
| Holzempore C | `empore_holz_streben` | 356 | schmaler Laufgang auf Wandstreben |
| Treppe | `treppe_stein`, `treppe_holz` | 132, 256 | 12 Steigungen zu 0,25 m, 2 m breit |
| Treppenkopf A (**Empfehlung**) | `treppenkopf_saeule_l`, `_r` | 216 | Säule an der freien Ecke der Steintreppe |
| Treppenkopf B | `treppenkopf_gesims_l`, `_r` | 52 | Gesims und Kragstein statt Säule |
| Geländer Stein (**Empfehlung**) | `gelaender_stein_1`, `_2`, `_treppe` | 140, 244, 428 | Kante und Aufgang |
| Geländer Eisen | `gelaender_eisen_1`, `_2`, `_treppe` | 164, 308, 544 | zur Holzempore |
| Endstücke | `endpfosten_*`, `treppenpfosten_*` | Stein 36, Eisen 64, Holz 32 | wo das Geländer endet oder abbiegt; unten an der Holztreppe die Fassungen `treppenpfosten_stein_lang` und `_eisen_lang`, siehe *Nachtrag* |

**Warum diese Empfehlungen:** Säule A setzt die vorhandene Rundsäule fort. Steinempore A zeigt ihr Tragwerk schon von der Tür aus. Holzempore A lässt den Platz darunter zum Kämpfen frei. Das Steingeländer gehört zum Bau; das Eisen gehört zur später eingebauten Holzempore.

## Nachtrag zu Runde 3: unterer Pfosten der Holztreppe

Der Tester fand, dass der untere Eisenpfosten an der Holztreppe nichts trug: Er ragte über das Ende der Wange hinaus, 9,4 cm über der Antrittsstufe (`pfostenfuss_vorher_nachher.png`). Mit Steingeländer war es derselbe Fehler, bis 34 cm Luft. Jetzt gehören zur Holztreppe eigene untere Pfosten: `treppenpfosten_eisen_lang` steht auf der Antrittsstufe (y 0,25), `treppenpfosten_stein_lang` auf dem Boden (y 0). An der Steintreppe bleiben `treppenpfosten_eisen` und `_stein` in der Mauerwange. Welcher Pfosten wohin gehört, steht in `szenen.py`, Tabelle `UNTEN`. `anschluss_pruefen.py` prüft das mit der Regel `STEHT`: Die Fußfläche muss zum größten Teil aufliegen, und zwar rings um die Mitte.

An der Holzempore A mit Steintreppe steht die Säule am Treppenkopf 1/64 m näher an der Wand als sonst (x ±3,953 statt ±3,9375), sonst flimmert ihr Block an der Seite eines Deckenbalkens. Der Unterzug läuft dort in ihr Kapitell wie an den Raumsäulen.

## Runde 3

Nachgebessert sind Holz, Eisen und der obere Anschluss der Treppen. Dafür haben sich auch zwei Steinteile geändert: Die Wange der Steintreppe endet jetzt auf 3,0 m statt 3,125 m, und das Steingeländer der Treppe beginnt weiter vom Lauf entfernt.

- **Holz:** Jedes Brett hat eigene Maserung in Längsrichtung, Äste, um die sie herumläuft, Risse von den Enden, abgenutzte Kanten, Fugen mit Schattenkante und Nägel mit dunklem Rand. Balkenköpfe zeigen Jahresringe, Auflager sind dunkler, in der Laufspur ist die Diele blanker. Zwei Fassungen, Schalter `kit.HOLZ[0]`: *maßvoll* und *detailliert* (**Empfehlung**, in den Modellen), Vergleich in `holzprobe.png`. **Abweichung:** Die Reihe *Tür Holz* liegt hier ein bis drei Werte tiefer im Grün; große Flächen wirkten neben dem rosigen Stein sonst gelblich.
- **Durchlässig (#1406):** Boden aus 6 cm starken Dielen direkt auf den Balken, mit echten Spalten von 3 cm. Die Holztreppe hat keine Setzstufen, schlanke Wangen und nichts unter dem Lauf. Freier Anteil: siehe *Schüsse*.
- **Oberer Anschluss:** A stellt eine Säule vor die Mauerkante; ihr Kämpferblock nimmt Emporengesims und Treppenwange auf, darüber geht sie in den Geländerpfosten über. B führt das Gesims über einen Kragstein in die Wange. Empfehlung A, weil man sieht, was die Ecke trägt; bei B bleibt die senkrechte Mauerkante, und das Gesims endet an der Schräge abgetreppt. Die Holztreppe bekommt dort einen Pfosten, der vom Steinfuß bis zum Handlauf durchläuft.
- **Eisen:** drei Farbfassungen, Schalter `kit.EISEN[0]`: A Stufen der Reihe *Stein*, B *Rusteisen* der Props, C Mitte aus beiden (**Empfehlung**, in den Modellen). A sieht aus wie dünner Stein, B gelblich. **Abweichung:** Die sechs Zwischentöne von C stehen in keiner Reihe. Dazu zwei Texel breite Lichtkanten, Hammerschlag, wenig Rost in den Verbindungen.
- **Treppenlauf:** Die Säulen stehen im 4-m-Raster, der Lauf ist 3,75 m lang und endet fest an der Emporenkante. Jede Lage an der Wand trifft deshalb zwei Halbsäulen. Eine flachere Halbsäule würde den Rippenanfang freilegen. Geholfen hat, den Kopfpfosten vom Lauf abzurücken: Stein 1,25 m statt 1,19 m, Stein mit Eisengeländer und Holz 1,37 m.

## Runde 2

- **Holz:** Reihe *Tür Holz*, das angenommene Holz der Türflügel (Farbregel 7, `EnvironmentPaletteTests`), Grundstufe (65, 54, 45). Im Raum verglichen: Die Reihe *Holz* (Holzverbau #1402) wird im Laternenlicht rot, *Altholz* (Props #1399) oliv (`farbvergleich_holz.png` im Commit e692e1ed); *Haarbraun* passt fast ebenso gut, ist aber nur für Figuren erlaubt. Die Zusatzreihe Treibholz ist entfallen. Keine hellen Striche mehr, wenige lange dunkle Strähnen, einzelne Bretter eine Stufe heller, halb so viele Nägel, keine helle Linie an der Modulfuge.
- **Eisen:** Reihe *Gitter Eisen* (K2 des Fallgitters). Die Reihe *Eisen* wirkt neben dem rosigen Stein auch mit dunklem Kern und hellen Kanten blau. Vorderseiten dunkel, Ober- und Schmalseiten eine Stufe heller, Stäbe rund ein Drittel stärker (6,25 cm, Hauptstäbe knapp 8 cm). Vor dunklem und hellem Grund: `eisen_vor_grund.png` (Arbeits-Branch).
- **Treppe:** bündig an der Seitenwand, x 4 bis 6 m, also genau auf einem Feld des 2-m-Rasters. Sie ist um die Wandsäulen herumgebaut; Geländer nur zum Raum hin.

## Korrekturen vor dem Einbau (#1454)

- **Treppen ohne deckungsgleiche Streifen.** Der Steinkern steckte 1/32 m in den Wangen; an der untersten Setzstufe, an der Rückseite und oben lagen zwei Flächen in einer Ebene (0,20 m²). Er stößt jetzt bündig an. An der Holztreppe tat das nur die oberste Bohle, sie ist dort 1/32 m je Seite schmaler (unter der Wangenkante nicht zu sehen). Maße, Umriss, Dreiecke (132 und 256) und Farben bleiben.
- **Was sich sonst ändert:** An der Rückseite der Steintreppe fällt die innere Lichtkante der Wange weg (`kit.Stueck.anschlag`), die Maserung der obersten Holzbohle liegt bis zu 2 Texel anders, und die hintere Unterkante des Steinkerns steckt unsichtbar im Boden (sonst teilte er vier Kanten mit den Wangen).
- **Prüfskript:** `FLIMMERN` gilt auch innerhalb eines Teils (`einzeln+<Modell>` prüft eines allein), `VORSTAND` in `szenen.py` verlangt, dass die Säule am Treppenkopf vor die Plattenkante tritt, und `OBEN`, dass sie bis unter den Boden reicht (die volle Gegenprobe über 15 Aufstellungen fand: beim Holz-Unterzug fiel eine 30 cm zu tiefe Säule nicht auf).
- **Holz und Eisen:** Die Töne, die in der Hauptpalette fehlen, stehen mit Namen in `palette.json` hier im Ordner; `bauteil_kit.py` liest sie dort. Die Modelle sind dabei bytegleich geblieben. Ob sie in die Hauptpalette kommen, ist beim Einbau zu entscheiden.
- **Noch offen, in keiner der 15 Aufstellungen zu sehen:** Dieselbe Regel findet im Einzellauf Stirnflächen in einer Ebene an `empore_holz_staender`, `empore_stein_kragstein` und den drei `gelaender_stein_*`. `ebenen_pruefen.py` meldet sie am einzelnen Modell als sichtbar (Holzständer 0,047 m², Kragstein 0,023 m², Geländer je 0,005 m²). Nach den Koordinaten verdeckt sie in den Aufstellungen die Wand oder das Nachbarteil; das ist gelesen, nicht im Raum gerendert. Am Kragstein kommen 55 cm² an der Plattenunterseite dazu, die `ebenen_pruefen.py` nicht meldet.
- **Vorschlag ohne Urteil:** Steinpfosten 34 statt 37,5 cm (`pfosten_stein(halb=0.171875)`). 31 cm geht nicht, dann flimmern seine Seiten mit Sohlbank und Handlauf.

## Gewählte Lösungen für offene Punkte

- **Statik:** Kappe liegt auf Rippe und Gurt, beide stehen auf dem Kapitell, das Kapitell auf dem Schaft, der Schaft auf dem Boden. In der Halle sitzt zwischen unterer und oberer Säule eine Trommel in Höhe der Empore, damit die Last durchläuft.
- **Holz im Steinbau:** Balken liegen auf Kragsteinen, nie auf blanker Wand; Ständer auf Steinfüßen.
- **Lücke zum Herunterspringen:** Zwei Endpfosten rahmen sie, die Plattenkante bleibt frei.
- **Schüsse:** Freie Fläche am Steingeländer 48 %, am Eisen 61 %, an der Holztreppe waagrecht von vorn 55 %. Ein Geschoss von 8 cm Durchmesser kommt auf 38 %, 34 % und 35 %.
- **Palette:** Es sind Bauteile, also nicht die Prop-Palette. Stein aus der Hauptpalette, Holz liegt dicht an der Reihe *Tür Holz* (`EnvironmentPaletteTests`), Eisen zwischen *Stein* und *Rusteisen*; beide Abweichungen stehen unter *Runde 3*.
- **Wände im Nachbau:** überall `catacomb_wall_b.png`, weil ein Raum im Spiel genau eine Wandsorte hat.

## Prüfungen

- `tools/models/anschluss_pruefen.py` mit `szenen.py`: 10 Aufstellungen ohne Fehler (Aufruf unter *Nachbauen*). Die letzte braucht den Treppenkopf B, der erst gebaut werden muss.

  | Aufstellung | Was darin steht |
  |---|---|
  | `raum6` | Kampfraum 6 m, Säule A |
  | `halle6` | Halle 16 × 16 m mit einer Mittelsäule, große Felder |
  | `raum8` | Steinempore A, Steintreppe, Steingeländer |
  | `raum8+stein_gewoelbe+eisen+stein` | dieselbe mit Eisengeländer |
  | `raum8+stein_gewoelbe+stein+stein+saeule_buendel` | dieselbe mit Säule B |
  | `raum8+stein_gewoelbe+stein+stein+saeule_rund+gesims` | dieselbe mit Treppenkopf B |
  | `raum8+holz_unterzug+eisen+holz` | Holzempore A, Eisengeländer, Holztreppe |
  | `raum8+holz_staender+eisen+holz` | Holzempore B, Eisengeländer, Holztreppe |
  | `laufgang8` | Steinempore B, Steintreppe, Steingeländer |
  | `laufgang8+holz_streben+eisen+holz` | Holzempore C, Eisengeländer, Holztreppe |

  Seit dem Nachtrag auch ohne Fehler: `raum8+holz_unterzug` (die „Mischung“ in `varianten_emporen.png`), `raum8+holz_unterzug+eisen+stein`, `raum8+holz_unterzug+stein+holz`, `raum8+holz_staender+stein+holz`, `laufgang8+holz_streben+eisen+stein`. Mischungen, die nicht passen, stehen unter *Bekannte Schwächen*.
- **Gegenprobe:** In Runde 3 wurde 110-mal ein Teil verschoben. Der volle Lauf übersah 6 davon: Dem Eisengeländer fehlte eine Auflagerregel (1), am Treppenkopf der Steintreppe trägt der Gurtbogen dieselbe Ecke mit (5). Mit den neuen Regeln `AUFLAGER` für Eisen und `HAELT` und zwei größeren Verschiebungen am Treppenkopf schlagen auch diese 6 an; nachgeprüft wurden dafür nur Treppenkopf und Geländer in allen Aufstellungen, nicht noch einmal alle 110. Mit dem Nachtrag kamen 6 Verschiebungen an den Treppenpfosten dazu (vier Aufstellungen), alle erkannt.
- Neu in Runde 3 prüft das Werkzeug den **Treppenkopf**: letzte Stufe bündig mit dem Emporenboden, keine Fuge zur Platte, unter der freien Plattenecke liegt eine Stütze an, der Handlauf der Treppe endet so hoch, wie er auf der Empore weiterläuft.
- `check_closed.py`: 40 von 40 Modellen geschlossen (38 davon liegen hier), 0 offene Kanten.
- `texeldichte.py`: Median 64 bis 69 Texel je Meter bei allen Modellen. `textur_pruefen.py`: Alle 16 in Runde 3 neu gebauten Teile höchstens 19 Farben. Steinteile zu 100 % in der Palette, bei Holz und Eisen nur die unter *Runde 3* genannten Abweichungen.
- Kneif-Test (`kneiftest.png` auf dem Arbeits-Branch, auf ein Achtel gemittelt): Treppe, Kopfpfosten, Emporenkante und Säulen bleiben erkennbar, das Holz zeigt kein Muster.

## Bilder

- **Runde 3, dazu das Urteil „abgenommen“:** `holzprobe.png` (Runde 2, maßvoll, detailliert), `treppenanschluss.png` (Runde 2, A, B), `eisen_farben.png` (Runde 2 und drei Farbfassungen), `uebersicht.png`.
- **Abnahmebilder des Issues:** `abnahme_raum6.png` (Raum 6 m), `abnahme_raum8.png` (Raum 8 m mit Empore).
- **Varianten aus Runde 1, heutiger Stand:** `varianten_saeulen.png`, `varianten_emporen.png`. Im zweiten hat sich mit dem Nachtrag nur die Säule am Treppenkopf der „Mischung“ um 1,6 cm verschoben.
- **Nachtrag:** `pfostenfuss_vorher_nachher.png`.
- **Belege:** `vergleich_bestand.png` (neben Modellen aus dem Spiel), `schattierung.png` (ohne und mit gebackener Schattierung, Regel 33).

## Nachbauen

Alle Aufrufe aus dem Wurzelverzeichnis, `blender` steht für Blender 5.3, `P` für diesen Ordner. Die Texturen sind zusätzlich mit `tools/png_schlank.py` verkleinert.

```
blender -b -t 2 --python P/modelle_bauen.py                                                        alle Modelle nach P/modelle
blender -b -t 2 --python P/modelle_bauen.py -- treppenkopf_gesims_l treppenkopf_gesims_r           Treppenkopf B dazu
blender -b -t 2 --python P/modelle_bauen.py -- --stand runde2 --nach <Ordner>/modelle              Modelle der Runde 2 (oder runde1)
blender -b -t 2 --python P/bilder.py -- <Ausgabeordner> [Bildnamen]
blender -b -t 2 --python-exit-code 1 --python tools/models/anschluss_pruefen.py -- P/szenen.py P/modelle <Aufstellung> [...]
```

`modelle_bauen.py` ohne Namen baut auch Treppenkopf B. Ohne ihn fehlen `bilder.py` die Bilder `uebersicht`, `treppenanschluss` und `ansichten_treppen` und `anschluss_pruefen.py` die Aufstellung mit `+gesims`. Die Vergleichsbilder brauchen Umgebungsvariablen: `VORHER` (Ordner mit `runde2/szenen.py` und den Modellen der Runde 2 unter `modelle/`), `MASSVOLL` (Holzteile mit `kit.HOLZ[0] = "massvoll"`), `EISEN` (Unterordner je Farbfassung), `OHNE` (aus `modelle_bauen.py -- --ohne <Ordner> <Namen>`).

## Bekannte Schwächen und offene Fragen

- **Eisen ab 9 m:** Vor dunklem Grund sind die Stäbe jetzt einzeln zu sehen, aber weiter schwach. Vor hellem Grund ist der Abstand zum Stein etwas kleiner geworden als in Runde 2, weil das Eisen heller ist. Mehr geht nur mit Licht im Raum (#1409) oder noch weniger Stäben.
- **Säule am Treppenkopf** ragt bis 0,375 m vor die Mauerflucht. Sie nimmt unter der Empore etwas Platz weg.
- **Holztreppe:** Die Wangen verdecken von der Seite einen Teil des Gegners; frei ist der Blick von vorn und hinten.
- **Dielenspalte:** Aus der Nähe laufen einzelne Spalten in gemalte Fugen über, dort sieht man kurze Stufen.
- **Feld 8 × 8:** Der Raum verschwindet hinten im Dunkel, das Gewölbe wirkt dort leer. Das hängt am Raumlicht (#1409).
- **Emporenkante** ragt 0,25 m über die Rasterlinie. Der Festkörper aus #1406 müsste das mittragen, sonst steht man am Rand auf Luft.
- **Mischungen, die so nicht passen** (kein Bild zeigt sie; vor dem Einbau anpassen oder vermeiden): Holzempore B (Ständer) mit Steintreppe, dort flimmert die Säule am Treppenkopf mit dem Unterzug. Steinempore A mit Holztreppe, dort steckt der Kopf der Treppe bis 27 cm in der Trommel und bis 12 cm im Gurtbogen. Holzempore C (Streben) mit Steingeländer, dort liegt an den Pfosten je eine Ecke der Fußfläche nicht auf den Dielen auf.
- **Lichte Höhe unter den Emporen** unter 2,75 m: Maße unter *Vor dem Einbau zu entscheiden*, Punkt 6.
- **Holzboden:** auf Holz-Emporen als Ausnahme erlaubt (`docs/design/levelbaukasten.md`).
