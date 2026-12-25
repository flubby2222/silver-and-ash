# Türen und Türrahmen im Stil des Baukastens (#1574)

Stand 2026-12-25, Probe außerhalb des Spiels, zwei Runden. **Runde 2 „schlank“** (`modelle-schlank/`) ist die aktuelle Fassung, Runde 1 (ab *Kurzauftrag*) der Vergleich.

## Runde 2: höchstens 400 Dreiecke je Datei

Urteil des Menschen zu Runde 1: „1500 ist bei einem richtwert von 400 zu viel.“ Auftrag: Umriss und große Formen bleiben Körper, das Feine wird Textur. Maße, Drehachsen, Winkel, Knotennamen und Farben (Fassung A) sind gleich geblieben.

| Dreiecke | heute im Spiel | Runde 1 | schlank |
|---|---|---|---|
| Holztür / Rahmen | 768 / 432 | 1280 / 512 | **392 / 328** |
| Eisentür mit Schloss / Rahmen | 416 / 432 | 808 / 488 | **384 / 344** |
| Bosstor / Portal | 732 / 1878 | 1560 / 1000 | **400 / 356** |

**Wie:** Blatt und aufgedoppelter Rahmen sind ein Körper, Beschläge gehen als ein Körper durch das Blatt, verdeckte Flächen sind zusammengezogen.

**Was dabei verloren geht** (nur noch gemalt): Lilienenden der Bänder, Nagelspitzen, Bandaugen, Ringe und Rosetten der Griffe, Fuß der Wendesäule, Fase der Rahmenkante. Am Bossportal ist nur der vordere Bogenlauf gebaut; die drei inneren sind eine Schräge mit gemalten Stufen, der Bogen hat 6 statt 8 Stücke je Seite, die Deckplatte der Pfeiler ist gemalt. Schräg von der Seite sieht man das am ehesten.

**Schließt das Blatt?** Offene Fläche in der Türebene in cm², Auge 1,6 m hoch (`messen.py --licht`; unterste Zeile der Bilder `ansichten/schlank-*.png`):

| Auge | heute (Holz / Eisen / Boss) | Runde 1 | schlank |
|---|---|---|---|
| 2,5 m davor, mittig | 531 / 606 / 1107 | 228 / 0,3 / 813 | **0 / 0,3 / 12** |
| 2,5 m davor, 0,7 m rechts | 1050 / 1400 / 2006 | 76 / 433 / 724 | **0 / 51 / 29** |
| 6 m davor, mittig | 2194 / 2819 / 6072 | 277 / 276 / 2584 | **0 / 1,5 / 62** |

Der Rest liegt an der Eisentür und am Bosstor im Bogen direkt neben der Säule. Mehr Blatt dort schnitte beim Öffnen in den Stein.

**Schwenk** in 1-Grad-Schritten gegen Rahmen (Variante a) und Gegenflügel: 0 Schnitte bei ±90/±80/±90°. Gegenprobe (4 cm versetzt): 55044 / 34098 / 59904. Alle 15 Dateien ohne offene Kante; Flügel nur in Farben der heutigen Türen.

**Folge im Spiel:** Der Trefferkörper des Portals (`BossPortalShape`) hat im Bogen weiter Stufen; Einschläge lägen dort ein Stück vor der gemalten Schräge.

**Bilder:** `ansichten/schlank-1-holztuer.png`, `-2-eisentuer.png`, `-3-bosstor.png`: heute, Runde 1 und schlank, gleiche Kamera, gleiches Licht. Spielfotos auf `main` e6e1877c in einer Kopie, nur die Türmodelle getauscht; die Szene aus 4 m gab es nur in der Kopie. Gebaut mit `tools/bildblatt.py`, unterste Zeile mit `ansichten.py gegenlicht`.

**Dateien:** `fluegel_schlank.py`, `rahmen_schlank.py`; `tueren.py --form voll` baut Runde 1. Relative Pfade löst Blender beim Speichern von Bildern gegen `C:\` auf, deshalb rechnen die Skripte sie selbst um.

---

Fotos der Runde 1 im Spiellicht: Stand `feat/modell-kacheln-1543`, darin nur die Türmodelle getauscht.

## Kurzauftrag

1. Holztür, Eisentür (mit und ohne Schloss) und Bosstor, je mit steinernem Rahmen.
2. Zwischen Gang und Raum der Katakomben, das Bosstor an der Halle des Wächters.
3. Die Steinmetze der Gruft bauten die Bögen, der Schmied hängte die Flügel an Wendesäulen, weil Angeln im feuchten Stein ausbrechen.
4. Jahrhunderte alt: Holz unten dunkel von der Nässe, Rostfahnen unter Nieten, Steinkanten bestoßen.
5. Holz: vertraut. Eisen: abweisend. Bosstor: Hier endet etwas.
6. Öffnen wie bisher (90° und 80°, beide Seiten), Klang und Staub unverändert.

## Was am Ist-Stand kaputt war

- Kopffeld schmaler als der Flügel darunter: Stufe bei 2,0 m, schwarze Lücken im Bogen, beim Öffnen ein abgesetzter Klotz.
- Der Rahmen war ein 1 m tiefer Kasten; der Spitzbogen saß erst hinten. In der Trefferebene (z = ±1) lagen nur 0,28 m² Stein, deshalb schwebten Einschlaglöcher (#1569).
- Beschläge ohne Angel, Bandtextur der Eisentür gestreckt, Bosstor fast schwarz, sein Portal mit umgefärbter Wandkachel.
- Messung: Die Flügel der alten Holztür schnitten sich bei ±5° (16 Stellen), die des alten Bosstors bei ±5° und ±10° (500 Stellen).

## Aufbau

- **Rahmen (Holz, Eisen):** Anschlagbogen in der Tiefe wie bisher (R 1,4375, Öffnung 1,75 m), Nische für die offenen Flügel, davor neu ein Bogen genau in der Wandebene. Holztür: Spitzbogen mit Keilsteinen, Kämpfer und Sockel. Eisentür: gerader Sturz auf Konsolen (Schultersturz), weil ihr Flügel beim Öffnen bis z = 1,54 m ausschwingt und einen Spitzbogen träfe.
- **Bossportal:** Form unverändert (sie ist der Trefferkörper `BossPortalShape`), nur neu bemalt: Quader, Keilsteine, Kapitelle, Blendlanzetten.
- **Flügel:** Wendesäule genau auf der Drehachse, der Kopf folgt dem Bogen, soweit es der ganze Schwenk erlaubt (`kopfkurve`, `darunter`). Drehachsen, Knotennamen und Winkel wie im Spiel.
- **Schloss:** Sperrbalken und Messingschloss mittig auf beiden Seiten; das Blatt ist ohne Schloss schattiert, damit die Eisentür keinen fremden Schatten trägt.

## Dateien

`tueren.py` baut alles (`rahmen.py`, `fluegel.py`, `werkzeug.py`), `messen.py` misst, `ansichten.py` rendert. Modelle in `modelle/`, Bilder in `ansichten/`.

## Zwei Farbfassungen, gleiche Form

- **A „heute“ (Vorgabe, Empfehlung):** nur Farben, die die Türflügel heute schon tragen (Palettenregel 7). Keine Regeländerung.
- **B „altholz“** (`--farben altholz`): Reihen *Altholz*, *Rusteisen*, *Rost* der Prop-Palette. Palettenregel 9 nimmt Türen davon ausdrücklich aus. B war mein erster Entwurf und bräuchte eine Entscheidung des Menschen; Bild: `ansichten/farben-a-b.png`, Modelle nicht abgelegt.

## Messwerte

| | Dreiecke | Atlas | vorher |
|---|---|---|---|
| Holztür | 1280 | 256 × 256 | 768 |
| Eisentür mit Schloss | 808 (Blatt 608, Schloss 200) | 512 × 256 | 416 |
| Bosstor | 1560 | 512 × 256 | 732 |
| Rahmen Holz / Eisen / Boss | 512 / 488 / 1000 | 512 × 256 | |

- Dichte der Flügel 62 bis 64 Pixel je Meter; alle 15 Dateien ohne offene Kante; Rahmen nur in Farben der Hauptpalette.
- Schwenk in 5-Grad-Schritten gegen Rahmen (Variante a) und Gegenflügel: 0 Schnitte bei ±90/±80/±90°. Gegenprobe (Flügel 4 cm versetzt): 29084 / 14016 / 26020 Schnitte.
- Außenmaße der Rahmen wie bisher. Sichtbarer Stein in der Trefferebene z = 1: Holz 1,54 m², Eisen 0,99 m² (vorher je 0,28), Boss 10,69 (vorher 9,38).
- Tests in einer Kopie von `feat/modell-kacheln-1543` (Türen, Rahmen, Palette, Portal, Prüfsummen): 331 von 332 grün. Rot ist nur `Every_colour_of_the_rows_Tuer_is_used_by_a_door_leaf` (siehe *Für den Einbau*).
- Nach den Fotos wurde nur die Leerfarbe der drei Flügel-Atlanten von (16, 11, 20) auf (0, 0, 0) gestellt; Netze und alle belegten Texel sind gleich.

## Schwächen

- Mehr Dreiecke als der Bestand, über dem Richtwert von 400; vom Menschen als zu viel abgelehnt (siehe Runde 2).
- Griffe der Holztür klein und zum Teil vom Text „[F] Open“ verdeckt.
- Neben der Wendesäule bleibt oben eine kleine Kerbe zwischen Säule und Blatt, sonst schnitte der Kopf beim Öffnen in den Bogen.
- Der Sturz der Eisentür liegt aus 2 m über dem Bild; dort wirkt der Rahmen als schlichter Kasten.
- Aus 6 m sind Eisentür und Bosstor dunkel; man erkennt Umriss und Schloss, kaum die Nieten.
- Der obere Bogenrand der Holztür zeigt schräg von unten eine Pixeltreppe an der Schattenfuge.
- Schüsse auf das geschlossene Blatt treffen weiter bei z = ±1, also vor dem Blatt. Das löst kein Modell, das ist Code (#1569).

## Für den Einbau

- Erzeuger nach `tools/models/`, Modelle nach `assets/models/`, `models.sha256`, `door_frame_sources.sha256` und `assets/HERKUNFT.md` nachziehen.
- `lock` bleibt Geschwister von `leaf` in Weltlage, nicht Kind.
- `Every_colour_of_the_rows_Tuer_is_used_by_a_door_leaf`: Die neuen Flügel brauchen weniger der heutigen Farben; die unbenutzten Einträge der Liste müssen gestrichen werden.
