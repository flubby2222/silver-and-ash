# Probe: Gewehr und Donnerbüchse (Issue #839)

Je drei Entwürfe als Modell, alles per Skript. Nichts davon ist im Spiel; der Einbau wird ein eigenes Issue.

| Entwurf | Datei | Dreiecke | Kennzeichen |
| --- | --- | --- | --- |
| Gewehr a Jägerbüchse (Empfehlung) | `gewehr-a-jaegerbuechse.glb` | 592 | langer Achtkantlauf, drei Silberbänder, Steinschloss |
| Gewehr b Dornbüchse | `gewehr-b-dornbuechse.glb` | 614 | dunkles Eisen, Radschloss, Dorn unter der Mündung |
| Gewehr c Fernrohrbüchse | `gewehr-c-fernrohrbuechse.glb` | 756 | Messingbeschläge, Fernrohr auf dem Lauf |
| Donnerbüchse a Glockenmaul (Empfehlung) | `donner-a-glockenmaul.glb` | 540 | kurzer Messinglauf mit Glockenmündung |
| Donnerbüchse b Wolfsrachen | `donner-b-wolfsrachen.glb` | 576 | Eisentrichter mit vier Knochenzähnen |
| Donnerbüchse c Sargnagel | `donner-c-sargnagel.glb` | 640 | flacher, breiter Eisenlauf mit Nagelköpfen |

Alle teilen die Textur `gewehr-donner.png` (128 x 128, 18 Farben), sind geschlossen (Regel 21) und spiegelgleich
(Lauf, Schaft und Griff liegen in der Mittelebene; `entwuerfe.py` bricht sonst ab). Knoten `gun` und `cock`
(Hahn, um seinen Drehpunkt).

Runde 2 (neue Griffe für Gewehr b und Donnerbüchse a) steht in [runde-2/LIESMICH.md](runde-2/LIESMICH.md).

## Erzeugen

    blender --background --python design/proben/grafik/gewehr-donnerbuechse-839/entwuerfe.py
    blender --background --python design/proben/grafik/gewehr-donnerbuechse-839/blatt.py -- <fotos> [ansichten ich beute hud blatt]

`<fotos>` ist der Ausgabeordner des Foto-Skripts mit der Szene `loot-shimmer-8m`. Zwei Läufe liefern dieselben Dateien.

## Bilder

`vergleichsblatt.png` zeigt alle sechs nebeneinander. Unter `ansichten/`: vier Ansichten je Entwurf,
`massstab-bestand.png` (Regel 29, mit Pistole und Pflockarmbrust), `*-ich-sicht-854x480.png` (vorgeschlagene Haltung
für lange Waffen), `*-ich-pistolenhaltung-854x480.png` (heutige Haltung der Pistole, zum Vergleich), `beute.gif` und
`beute-standbild-854x480.png` (Regel 31), `hud-drehlagen.png` und `hud-dreh.gif` (Bauart A „Kreisel“, 32 x 24).

## Offen

- Die Haltung in der Ich-Sicht (`LONG_HOLD` in `blatt.py`) ist ein Vorschlag; mit der Haltung der Pistole steht der
  Lauf zu hoch im Bild und der Kolben füllt die Ecke.
- In der Seitenansicht liest sich der Schaft (Pistolengriff plus Kolben) eher wie ein Karabiner als wie eine Muskete.
  Der Griff folgt aus Regel 30 (Faust = Stulpe).
- Mündungsfeuer, Rückstoß und Nachladen fehlen (Bewegung, eigenes Issue).
