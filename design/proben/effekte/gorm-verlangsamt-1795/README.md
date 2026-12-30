# Probe: Gorm im Stun – „verlangsamt“ statt „steht still“ (#1795)

Nur Probe. Der Umschalter steckt in `src/SilverAndAsh.Game/Probe/SlowSignProbe.cs` und gehört nicht auf `main`.

## Fassungen

`SA_SLOWSIGN` wählt (leer = heute):

- **A, sinkende Winkel** (`a`): links und rechts neben Gorm je eine Spalte aus zwei nach unten zeigenden Winkeln. Sie sinken von 2,05 m
  auf 0,7 m Höhe, je 96 Ticks (1,6 s), 1,7 m neben seiner Mitte, also neben den Armen. Ein Winkel ist 7 Kästchen breit (0,52 m),
  ein Kästchen 0,074 x 0,105 m. Farben Eisen 7 (Spitze), Eisen 6 (Arme), Eisen 5 (Enden). Die Funken über dem Kopf fallen weg.
- **B, schwere Funken** (`b`): die drei Stun-Funken sacken auf 1,45 m ab (Brust/Bauch), eine Runde in 216 Ticks (3,6 s, sonst 1 s), alle
  0,6 s sacken sie um 0,16 m nach; hinter jedem drei Kästchen als Schleppe. Bahn: 1,4 m zur Seite, 1,0 m nach vorn. Funke 0,31 m breit
  (heute an Gorm 0,41 m).
- `off` und `leer` zeichnen nichts; sie sind die Vergleichsbilder der Messung.

Bei A und B steht die Zeit (Timer) knapp über dem Kopf statt über den Funken.

## Neu erzeugen

    dotnet build src/SilverAndAsh.Game -c Debug -o tmp/bin
    python -X utf8 design/proben/effekte/gorm-verlangsamt-1795/aufnehmen.py tmp/bin/SilverAndAsh.Game.exe tmp/a

Szenen: `p1795-*` in `src/SilverAndAsh.Core/Photos/SlowSignProbeScenes.cs`. `messen.py` braucht das Python von Blender (NumPy),
`film.py` braucht ffmpeg. Der Film entsteht unter `tmp/a/gorm-verlangsamt-1795.mp4`.

## Messwerte (1280 x 720)

Pixel, die sich gegenüber demselben Bild ohne Zeichen ändern (Zeilen 80 bis 610, ohne HUD), Median je Bild mit Zeichen:

| Ansicht | heute | A | B |
|---|---|---|---|
| nah | 1137 (nur in 21 von 196 Bildern zu sehen) | 8622 (176 von 196) | 8324 (176 von 196) |
| ab 10 m | 619 | 723 | 333 |

Von Gorms grüner Haut (Arme, Rumpf, also die Ansage-Haltungen) verdecken die Zeichen im Median 0,0 % (A) und 0,7 % (B), im Höchstfall 2,3 % (A) und 3,6 % (B).
Kette und Keule zählt die Messung nicht mit; mit Grabeskälte ist er nicht mehr grün, dort gilt die Zahl nicht.
