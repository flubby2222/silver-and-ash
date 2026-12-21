# Runde 10: Manschette begradigt (Axt und Klinge)

Geaendert wird nur das sichtbare Netz `arm_cuff` (blauer Aermel mit Pelzkragen). `gerade_manschette()` dreht den Kragenrand mit weichem Verlauf zur Richtung des Rueckrings zurueck, um den Mittelpunkt des Mundrings. Die Hand-Verfolgung (ACHSE0, Stoss, Klingenspitze Tick 8 im Fadenkreuz) kommt weiter aus dem Originalnetz und bleibt gleich.

## Messwerte (am sichtbaren Netz, Ringnormalen; Grad)

| | Aermel-Kragen 3D | Kragen-Hand 3D (max) | Aermel-Hand 3D (max) | Bild: Aermel-Kragen max | Bild: Kragen-Hand max |
|---|---|---|---|---|---|
| Axt alt | 35.4 | 4.6 | 33.1 | 25.9 | 1.6 |
| Axt neu | 0.0 | 33.1 | 33.1 | 1.3 | 27.4 |
| Klinge alt | 35.4 | 21.6 | 14.4 | 36.3 | 21.8 |
| Klinge neu | 0.0 | 14.4 | 14.4 | 1.3 | 13.2 |

Ehrlich gelesen: Der Knick zwischen Aermel und Kragen ist weg (0 Grad). Der Winkel zwischen Aermel und Hand ist aber derselbe wie vorher (Axt 33, Klinge 14 Grad), weil die Hand unveraendert bleibt; er sitzt jetzt am Uebergang Kragen-Hand statt im Kragen.

## Pruefungen
- Armende im Bild (Rueckring-Eckpunkte), Maximum ueber alle Posen: 0.
- Pixelvergleich (Schwelle 0.02): Axt Ruhe 10425, Axt gestreckt 31383, Klinge Ruhe 10425, Klinge Tick 8 20854 von 409920 Pixeln verschieden. Das Bild hat sich geaendert.
- Mundring bewegt um max 0.006 m: keine Luecke zur Faust.
- Dreieckspaare Faust gegen Manschette: alt 48, neu 46 (Klinge) ; Axt gegen Manschette neu 42 (vorher 0); Axt gegen Faust 0; Hand+Klinge gegen Manschette 61 (alt 26). Es gibt also neue kleine Durchdringungen am Kragen (Axt, Klinge); sie liegen am Pelzrand und sind im Bild nicht als Durchstoss erkennbar, gehoeren aber bei Einbau nachgemessen.
- Schattierung: die Farbe kommt nur aus der Textur; dunkle Keile entstehen durch Dreiecke, die zur Kamera schraeg stehen. Die Uebergangszone wurde auf den Kragenrand beschraenkt (Rueckring unveraendert), dadurch ist der dunkle Keil am Bildrand weg.

## Bildurteil
- Axt gestreckt: Aermel laeuft nun gerade in den Kragen und die Faust; der Aermel liest sich als ein Stueck bis zur Hand. Das Handgelenk zur Axt hin bleibt leicht abgewinkelt (27 Grad im Bild).
- Klinge Tick 8: Aermel und Kragen sind eine Linie; die Hand sitzt am Kragen leicht schraeg (13 Grad). Eine kleine Kerbe am Aermelrand nahe dem Kragen bleibt sichtbar.
- Ruhehaltung: nahezu unveraendert (Kragen fast allein sichtbar).

Dateien: vergleich_axt.png, vergleich_klinge.png, film/beide.mp4, probe.py (= kopf10.py + tail10.py).
