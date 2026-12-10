# tools/steam – Bausteine für die Steam-Grafiken

Entstanden in Issue #937 (Key-Art, Capsules, Logo, Animationen). Alles läuft unter Blender-Python mit numpy, ohne fremde
Pakete; Videos kodiert ffmpeg. Aufruf meist `blender --background --python tools/steam/<skript>.py -- <argumente>`; die
Argumente stehen im Kopf jedes Skripts.

Der ganze Weg der angenommenen Fassung (Runde 9t) steht in einem Skript:
`sh design/proben/steam/runde-9t/alles.sh hunter.glb` (Stufen `mantel szene anim streifen`, Formate über `FORMATE=header` oder
`FORMATE=main`; Blender über `BLENDER=<pfad>`, falls nicht im PATH). Die Szene selbst ist `design/proben/steam/key-art-9/szene.py`.

## Szene

| Datei | Wozu |
|---|---|
| `puffer.py` | Rauschen (`fbm`) und Dreiecks-Puffer `Buf`, Grundlage der Szenenbausteine |
| `kreuze.py` | Gotische Grabkreuze (Dreipass, Rad, Eisen mit Voluten, Stele) und `altern()` für Verwitterung, Moos, Rost |
| `fledermaeuse.py` | Fledermäuse vor dem Himmel, jede mit eigener Haltung, als Bildebene für die Nachbearbeitung |
| `wald.py` | Viele verschiedene Baumformen statt Kegelstapel |
| `nachbearbeitung.py` | Lichtsaum, Lichtstrahlen, Farbstimmung, Vignette, Asche, Spiegelung in der Pfütze |
| `tiefenkarte.sh` | Tiefe je Bildpunkt einer Szenen-Ansicht (für Funken vor und hinter Baum, Steinen, Jäger) |
| `vorschau.sh` | Schnelle kleine Vorschau einer Szenen-Variante |

## Zuschnitt, Logo, Schrift

| Datei | Wozu |
|---|---|
| `zuschnitt.py` | Ein Motiv, alle Steam-Formate: Ausschnitte und Logo-Lagen als Tabelle, prüft Platz und Überdeckung |
| `logo_ueber_baum.py` | Setzt das Logo in der Zuschnitt-Tabelle mittig über den Baum |
| `logo.py`, `schild.py` | Logo-Baukasten; Schild als 3D-Modell mit Licht gerendert |
| `schrift.py` | Eigene gotische Schrift aus Breitfeder-Zügen (Textura, Schwabacher, Lombarde; angenommen ist Lombarde) |
| `platzhalter_logo.py` | Einfacher Schriftzug aus Linienzügen für frühe Proben |
| `schild_messen.py`, `schrift_kontrast.py` | Messen: Neigung und Symmetrie des Schilds, Kontrast des Schriftzugs (WCAG) |

## Animation

| Datei | Wozu |
|---|---|
| `funkenflug.py` | Funken als nahtlose Schleife über dem Standbild (MP4, WebM, GIF), räumlich mit Tiefenkarte, optional bewegter Hintergrund (`--delta`) |
| `windkurve.py` | Böiger Wind als nahtlose Zeitreihe aus Sinusbögen, mit wechselnder Richtung; zeichnet die Kurve als PNG |
| `mantel_wind.py` | Rechnet den Mantelsaum des Jägers im Wind (`tools/models/mantel_lib.py`, Takt, Bogenreihe, Richtungen, Flattern) |
| `mantel_szene.py` | Rendert die Szene je Bild mit bewegtem Mantel und legt die Änderung als Delta ab |
| `funkenzaehlen.py` | Zählt sichtbare Funken je Bild |

## Prüfen und Vergleichen

| Datei | Wozu |
|---|---|
| `liste.py` | Kleine Capsule (462 × 174) in einer nachgestellten Steam-Liste neben grauen Platzhaltern |
| `vergleich.py`, `blatt.py`, `logo_uebersicht.py`, `schrift_vergleich.py` | Vergleichsblätter mehrerer Fassungen |
| `streifen.py` | Vorher-Nachher-Streifen aus Animationen (je Video eine Zeile, je Zeitpunkt eine Spalte) |
| `anteile.py` | Bildanteil von Jäger, Schloss, Mond aus der Maske |
| `ausschnitt.py`, `raster.py`, `bildhilfe.py` | Nahansicht, Pixel-Raster, gemeinsame Bildhilfen (PNG lesen und schreiben, skalieren) |
| `../models/mantel_bitvergleich.py` | Gegenprobe für Änderungen an `mantel_lib.py`: alte und neue Fassung mit Standardwerten Szenario für Szenario bitgenau vergleichen |
