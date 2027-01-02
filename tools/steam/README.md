# tools/steam – Bausteine für die Steam-Grafiken

Entstanden in Issue #937 (Key-Art, Capsules, Logo, Animationen). Alles läuft unter Blender-Python mit numpy, ohne fremde
Pakete; Videos kodiert ffmpeg. Aufruf meist `blender --background --python tools/steam/<skript>.py -- <argumente>`; die
Argumente stehen im Kopf jedes Skripts.

Der ganze Weg der angenommenen Fassung (Runde 9t) steht in einem Skript:
`sh design/proben/steam/runde-9t/alles.sh hunter.glb` (Stufen `mantel szene anim streifen`, Formate über `FORMATE=header` oder
`FORMATE=main`; Blender über `BLENDER=<pfad>`, falls nicht im PATH). Die Szene selbst ist `design/proben/steam/key-art-9/szene.py`.

## Reihenfolge und Eingaben, die nicht auf main liegen

1. `sh design/proben/steam/runde-9r/alles.sh <jaeger.glb>` rendert die Master-Ansichten der Key-Art (etwa 2 × 13 min) und schneidet
   alle Standbilder zu (`runde-9r/schnitt.sh`). Ergebnis: `runde-9r/master-g/`, `runde-9r/master-h/`, `runde-9r/kapseln/gross/`,
   `runde-9r/standbild/gross/` und `runde-9r/standbild/ohne/` (Vorder- und Hintergrund der Animation), dazu die Tiefenkarten
   `runde-9r/tiefe-j/tiefe-kopf.exr` und `runde-9r/tiefe-o/tiefe-breit.exr`.
2. `sh design/proben/steam/runde-9t/alles.sh <jaeger.glb>` rechnet daraus Mantel, Szene je Bild und Funken für Header und Main.
3. `blender --background --python tools/steam/bibliotheks_logo.py -- --aus store/steam/library_logo.png --logo-stil B_L1B4 --logo-modul schild --nur-schrift --metall silber`
   rendert das Library Logo in 1280 px Breite.

Nicht auf main und deshalb vor Schritt 1 nötig oder erst durch ihn erzeugt:

| Eingabe | Woher |
|---|---|
| Jäger `hunter.glb` | liegt auf main unter `assets/models/hunter.glb`; dem Skript als Pfad übergeben. Die Bilder unter `store/steam/` (#937) sind älter als #1135 und #1447; den letzten Stand davor liefert `git show fb4d31b5:assets/models/hunter.glb > <datei>` |
| Schloss `design/proben/steam/key-art-9/modelle/schloss_g.glb` | Branch `feat/schloss-key-art-939` (Issue #939), nicht eingecheckt |
| Master-Renderings `runde-9r/master-g/`, `master-h/` (ab 3840 px), Standbilder `standbild/ohne/`, `standbild/gross/` | entstehen in Schritt 1 (zu groß fürs Repository) |
| Tiefenkarten `runde-9r/tiefe-*/tiefe-*.exr` | entstehen in Schritt 1 (`tiefenkarte.sh`, je etwa 150 MB) |
| Schild-Cache `design/proben/steam/logo-final/cache/` | entsteht beim ersten Render des Logos (`SCHILD_CACHE`) |
| Mantel-Deltas und Zwischenbilder von Schritt 2 | entstehen in Schritt 2 |

## Steam-Maße

Geprüft am 2026-12-10 in der Steamworks-Dokumentation: Standard-Grafiken
<https://partner.steamgames.com/doc/store/assets/standard>, Bibliotheks-Grafiken
<https://partner.steamgames.com/doc/store/assets/libraryassets>. Die Vorgaben ändern sich; vor jedem Hochladen neu prüfen.

| Format | Maß in Pixeln | Datei unter `store/steam/` | Quelle |
|---|---|---|---|
| Header Capsule | 920 × 430 | `header_capsule.png`, animiert `.mp4`/`.webm` | standard |
| Small Capsule | 462 × 174 (Logo soll die Fläche fast füllen) | `small_capsule.png` | standard |
| Main Capsule | 1232 × 706 | `main_capsule.png`, animiert `.mp4`/`.webm` | standard |
| Vertical Capsule | 748 × 896 | `vertical_capsule.png` | standard |
| Page Background | 1438 × 810 (optional) | `page_background.png` | standard |
| Library Capsule | 600 × 900 | `library_capsule.png` | libraryassets |
| Library Header | 920 × 430 | noch keine eigene Datei (Header Capsule passt im Maß) | libraryassets |
| Library Hero | 3840 × 1240, kein Text, wichtige Teile in der Mitte (860 × 380) | `library_hero.png` | libraryassets |
| Library Logo | 1280 breit und/oder 720 hoch, PNG mit transparentem Hintergrund, nur der Schriftzug | `library_logo.png` (1280 × 172) | libraryassets |

Auf Capsules steht nur der Titel als Logo, kein weiterer Text. Zu animierten Capsules nennen die beiden Seiten keine Vorgaben;
Format und Größengrenze beim Hochladen in Steamworks prüfen.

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
| `bibliotheks_logo.py` | Nur das Library Logo, transparent und genau 1280 px breit (neu gerendert, nicht hochgerechnet) |
| `logo_ueber_baum.py` | Setzt das Logo in der Zuschnitt-Tabelle mittig über den Baum |
| `logo.py`, `schild.py` | Logo-Baukasten; Schild als 3D-Modell mit Licht gerendert |
| `schrift.py` | Eigene gotische Schrift aus Breitfeder-Zügen (Textura, Schwabacher, Lombarde; angenommen ist Lombarde) |
| `platzhalter_logo.py` | Einfacher Schriftzug aus Linienzügen für frühe Proben |
| `schild_messen.py`, `schrift_kontrast.py` | Messen: Neigung und Symmetrie des Schilds, Kontrast des Schriftzugs (WCAG) |

## Screenshots

| Datei | Wozu |
|---|---|
| `screenshots.py` | Spielbilder für die Shopseite: nimmt je `name=szene` eine Fotoszene verborgen in 1920 × 1080 mit HUD auf (braucht den Debug-Build; Issue #957) |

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
