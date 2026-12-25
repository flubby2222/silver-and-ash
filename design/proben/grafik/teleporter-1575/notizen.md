# Teleporter – zwei Entwürfe (#1575)

Auslöser, der Mensch nach dem Spieltest 0.14.0, wörtlich: „Teleporter braucht Model Rework“. Platz im Startraum, wörtlich: „rechts in der
Ecke“. Noch kein Einbau, noch kein Urteil. Die Geschichten unten sind Vorschläge des Designers und kein festgelegtes Weltwissen.

## Schwächen des heutigen Modells

- Zwei helle Bretter auf schwarzer Scheibe, keine gebackene Schattierung, kein Alter.
- Von der Seite bleibt ein schmales Brett. Kristall und damit Zustand sind aus 10 m nur wenige Bildpunkte groß.
- Der 20 cm hohe Sockel verschluckt die Füße: Man steht auf Bodenhöhe darin.
- Zwei Zustände, „im Gebrauch“ fehlt.

## A „Lichtkrone“

- **Grundform:** offener Kronenhelm auf vier Pfeilern, man tritt darunter. Im Scheitel hängt eine eiserne Lampe wie eine Blüte.
- **Geschichte:** Der Orden der Jäger hängte in jede Gruft eine Lampe mit demselben Feuer. Wer unter einer steht, steht unter allen.
- **ruhend:** Die Blüte ist zu, das Silber im Stein angelaufen.
- **aktiv:** Sie steht offen, eine kalte Flamme brennt nach unten. Lichtquelle ist die Flamme.
- **im Gebrauch:** Die Blätter klappen flach auf, die Flamme reicht tiefer, und aus dem Silberring im Boden schlägt ein Flammenkranz um den Reisenden.

## B „Spiegelkreis“

- **Grundform:** drei hohe Silberspiegel in Sargform um eine runde Platte, auf jedem eine Feuerschale. Man tritt zwischen sie. Der hintere ist höher.
- **Geschichte:** Vampire haben kein Spiegelbild. Durch einen Spiegel kann ihnen ein Jäger entkommen, und keiner von ihnen kann folgen.
- **ruhend:** Das Silber ist blind, in den Schalen liegt Asche.
- **aktiv:** Kalte Flammen brennen in den Schalen und spiegeln sich oben im Glas. Lichtquelle sind die Flammen.
- **im Gebrauch:** Die Flammen schlagen hoch, und in jedem Spiegel öffnet sich derselbe Gang aus Spitzbögen.

## Maße und Prüfwerte

| | heute | A Lichtkrone | B Spiegelkreis |
|---|---:|---:|---:|
| Dreiecke ruhend/aktiv/im Gebrauch | 272/272/– | 780/960/1224 | 698/872/872 |
| Umkreis | | 0,994 m | 0,985 m |
| Höhe | | 3,38 m | 2,85 m, mit Flammen 3,35 m |
| Textur | | 256 × 256 | 256 × 256 |
| Sichtbarer Unterschied ruhend/aktiv, 3 m | 5766 Pixel | 8342 | 15012 |
| dasselbe, 10 m | 278 | 318 | 1427 |
| Sichtbarer Unterschied aktiv/im Gebrauch, 3 m | keiner | 16856 | 19855 |
| dasselbe, 10 m | keiner | 513 | 1060 |

- Geschlossen (`check_closed.py`, 0 offene Kanten), alle Farben aus der Hauptpalette (`textur_pruefen.py`), zwei Läufe ergeben gleiche Dateien.
- Texeldichte im Median: A 64 px/m, B 59 px/m (`texeldichte.py`).
- Sichtbar heißt: mindestens 20 von 255 Stufen Unterschied in einem Kanal, gezählt am Spielbild 854 × 480 mit gleicher Kamera (`bilder.py -- unterschied`).

## Plätze

- Beide passen in eine Zelle, auch um 45° gedreht: Umkreis unter 1 m. In der Ecke rechts vom Ausgang stehen sie auf den Bildern **diagonal** zum Raum.
- A braucht das: Zeigt die Schauseite gerade von der Wand weg, steht aus der Raummitte ein Pfeiler genau vor der Lampe. B verträgt beides, wirkt
  diagonal aber besser, weil der hohe Spiegel dann in der Ecke steht.
- Der erste Stand von A war breiter und hätte gedreht 20 cm tief in der Wand gesteckt. Deshalb ist der Grundriss jetzt enger.
- Die Höhe passt unter die niedrigste übliche Decke von 3,5 m (`Cell.DefaultCeilingHeight`).

## Beachtete Regeln

P3 (Stein nur aus der Steinreihe), 10 (weicher Lichtabfall, kein Bloom), 21 (geschlossen), 26 (jedes Teil hat einen Zweck), 33 (gebackene Schattierung,
`ansichten/schattierung_*.png`), 36 (Texeldichte), 37 (A reine Architektur, B mit tragendem Motiv).

## Noch schwach, noch offen

- Beide liegen über dem Richtwert von 400 Dreiecken. Je Ebene gibt es höchstens drei Teleporter.
- Die Flammen sind starre Körper und wirken aus der Nähe wie Kristall. Flackern wäre Aufgabe des Effektdesigners.
- A: Die Lampe ist das einzige kräftige Licht. Aus 10 m bleibt davon wenig, und je nach Blickrichtung steht ein Pfeiler davor. In der dunklen
  Ecke hebt sich der Stein nur mäßig von der Wand ab. Wer unter der Lampe springt, taucht mit den Augen in die Flamme.
- B: Die großen Glasflächen liegen in der Reihe *Eisen*. P3 erlaubt Akzente nur auf kleinen Flächen, das wäre eine Ausnahme. Das Glas spiegelt nichts
  Echtes, Bild und Gang sind gemalt. Zwischen den Spiegeln stehend sieht man genau nach vorn nur einen davon.
- Ruhend verschwinden beide aus 10 m fast im Dunkel; der helle Stein des heutigen Modells ist dort besser zu sehen.
- Der Unterschied durch die gebackene Schattierung ist an B klein, weil es wenige Überhänge hat.
- Umgebungslicht im Raum fehlt, das ist #1409. Der Schein auf dem Stein ist nur in die Textur gebacken.

## Für den Einbau

- Knoten wie heute: `body` und `crystal`. Zwei Dateien für ruhend und aktiv ersetzen `teleporter_locked.glb` und `teleporter_unlocked.glb`.
- „Im Gebrauch“ ist eine dritte Datei und braucht Code in der Darstellung, etwa über `GameWorld.TeleporterUnder`.
- `TeleporterView.BoundingRadius` und `HalfHeight` sind für das heutige Modell gerechnet und müssen wachsen, sonst verschwindet das Modell am Bildrand.
- In den Ecken braucht der Plan eine diagonale Ausrichtung.

## Neu bauen

    blender --background --python design/proben/grafik/teleporter-1575/teleporter_entwuerfe.py
    blender --background -t 2 --python design/proben/grafik/teleporter-1575/bilder.py -- modelle <ziel> <ordner der --flach-Modelle>

Die Spielbilder kommen aus einer Baukopie des Branches `feat/teleporter-plaetze-979` (PR 1600). `foto/einlegen.py` legt die Modelle dort ein,
`foto/foto.sh` startet das Spiel verborgen mit dem Kamera-Zusatz `foto/StartupHook.cs`. Im Repository ändert sich am Spiel dafür nichts. Der Zusatz rückt den
Teleporter für die Eckbilder selbst in die Ecke, weil PR 1600 ihn beim Fotografieren noch neben die Tür stellte.

## Urteil und Einbau

Urteil vom 2026-12-25 zu B „Spiegelkreis“, wörtlich: „b“. Eingebaut mit `tools/models/teleporter.py`, das `spiegelkreis.py` und `bau.py` von hier
lädt. Die Filme, die HD-Ansichten und die Modelle von A liegen weiter auf dem Branch `chore/teleporter-modell-probe-1575` (Stand 05a30d26); hier
stehen die Skripte, die Modelle von B und die Bilder, auf die sich das Urteil bezieht. Die Zahlen oben gelten für die Probe mit starren Flammen
(872 Dreiecke); im Spiel sind es 698.

Bilder vom Einbau: `ansichten/einbau_nah.png`, `ansichten/einbau_fern.png`, `ansichten/einbau_vorher_nachher.png`.
