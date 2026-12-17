# Gorm Phase 2: Aufbäumen, Brüllen, Sturm-Ausgangshaltung (#1230)

Probestück außerhalb des Spiels. Erzeugt mit `gorm_bruellen.py` (Blender im Hintergrund, echtes `assets/models/gorm.glb`, Rig-Rechnung von `GormPose`/`Rig` nachgebaut) und `blatt.ps1` (Übersichtsblätter). Zwischenbilder liegen im ungetrackten Ordner `zwischen/`.

Übersichtsbilder (je Variante alle Schlüsselhaltungen; Zeilen: Spieler 6 m, Spieler 12 m mit Nebel, Seitenansicht mit Boden-, Decken- (6 m, rot) und Kleine-Räume-Linie (3,5 m)):

- `uebersicht-a.png` – Variante A, zurückhaltend
- `uebersicht-b.png` – Variante B, deutlich

Schlag = 30 Ticks (120 BPM). Alle Zeiten sind benannte Abschnitte (Tabelle in `gorm_bruellen.py`, `VARIANTEN`), also einzeln in `balance.json` verschiebbar.

## Zeiten

| Abschnitt | A: Ticks / Verlauf | B: Ticks / Verlauf |
|---|---|---|
| Sammeln / Ducken (Einatmen, Ausholen) | 30, gleitend (ease-in-out) | 30, gleitend, tiefe Hocke |
| Aufrichten | 15, schnell hinein, weich abgebremst | 15, ebenso, mit Überschwung |
| Setzen (Nachschwingen) | – | 10, gleitend |
| Brüllen halten (mit Beben) | 45 | 50 |
| Übergang in Sturm-Haltung | 30, gleitend | 45, gleitend |
| Sturm-Ausgangshaltung halten (Atmen, 2x Scharren) | – | 30 |
| Summe | 120 Ticks = 2,0 s = 4 Schläge | 180 Ticks = 3,0 s = 6 Schläge |

**Drop-Zuordnung:** In beiden Varianten beginnt das Brüllen (Kiefer ganz offen, Brust vorn) bei **Tick 45 = Schlag 1,5** der Sequenz. Soll das Brüllen genau auf dem Drop sitzen, beginnt die Sequenz 1,5 Schläge (0,75 s) vor dem Drop; Sammeln/Ducken und Aufrichten sind der Auftakt, der Riser läuft darüber.

**Effekt-Ursprung (für den Effektdesigner):** Maul, im Rahmen des Kopfes (0, 0,15, 0,40) vom Kopf-Drehpunkt. In Weltmaßen (Gorm am Ursprung, blickt +z): A Tick 45 Höhe 2,89 m, 0,14 m vor dem Körper; B Tick 45 Höhe 2,81 m, 0,33 m hinter der Körpermitte (er lehnt sich zurück, Maul zeigt nach schräg oben). Auslöser: Tick 45 (Schlag 1,5). Beben: Körperzittern ist in der Haltung enthalten (Brüllen-Abschnitt, 12 Hz, über den Abschnitt auf 40 % abklingend); Kamera- und Bodenbeben ist Sache von Code und Effekt, Vorschlag Tick 45 bis ca. Tick 75.

## Haltungen (Lift, Spread, Turn in Grad)

Gemeinsamer Start: heutige `Phase2Rest`. Nur abweichende Gelenke:

- **A Sammeln:** Rumpf -18, Kopf -16, Oberarme (-14, 22), Unterarme 30, Oberschenkel 12, Schienbeine -18.
- **A Brüllen:** Rumpf +16, Kopf +38, Kiefer -45, Oberarme (135, -22) als V nach oben, Unterarme 0 (die bestehende Brüll-Haltung, Unterarme gerade).
- **A Sturm:** Rumpf (-34, 0, Turn 32), Kopf (26, 0, -28), Kettenarm (35, 14) mit Unterarm 45, Keulenarm (-22, 10) mit Unterarm 75, Bein vorn (22, -12), hinten (-16, -30).
- **B Ducken:** Rumpf (-32, 0, 10), Oberschenkel 55, Schienbeine -75, Keulenunterarm 95 (hebt die Keule vom Boden).
- **B Brüllen:** Rumpf +28 (Überschwung) dann +22, Kopf +50/+42, Kiefer -54/-48, Oberarme (10-14, 132/124) als weites Y, Unterarme 0, Stand breit (Spread 14).
- **B Sturm:** Rumpf (-42, 0, 36), Kopf (34, 0, -32), Kettenarm (40, 16) mit Unterarm 55, Keulenarm (-25, 12) mit Unterarm 95, Bein vorn (30, -20), hinten (-20, -48); Scharren: hinteres Bein hebt sich zweimal (+9 / -14).

Silhouette: A zeigt zwei V-Arme nach oben (gleiche Körperform wie das heutige Brüllen, nur länger); B zeigt ein breites Y bei weit gebeugtem Rücken und breitem Stand, deutlich anders als einarmiger Kettenschwung, Hakenwurf und Schockwelle. Die Sturm-Haltung ist beidseitig dieselbe Linie: Rumpf tief vorgebeugt, Kettenseite (seine Rechte) als Schulter voran, Keulenarm hinten.

## Geprüft (alle 3 Ticks, beide Varianten; Näherungen sind so gekennzeichnet)

| Messung | A | B |
|---|---|---|
| höchster Punkt | 4,70 m (Bossraum-Decke 6 m: ok; in 3,5-m-Räumen stößt der Arm durch, das Brüllen gehört in den Bossraum) | 4,35 m |
| tiefster Punkt (Boden) | 0,00 m nach Absenkung | 0,00 m |
| Keule unter Boden | nie (min +0,04 m) | nie (min +0,47 m) |
| Arme/Keule in Rumpf-/Kopfkasten (80 %-Näherung) | Grundwert 0,09 m (Schulterfuge, schon in Ruhe), nie darüber | 0,10 m, nie darüber |
| Bild vollständig sichtbar ab Abstand (Auge 1,6 m, 70°) | 5,5 m | 4,7 m (näher: Arme über dem Bildrand, Brüllen sieht man dann von unten) |
| Breite | 2,2 m | 3,0 m |

Zwei Durchstiche fand die Messung in den ersten Entwürfen (Keule bis 0,5 m unter dem Boden beim Ducken und beim Sturm) und sind durch hohe Keulen-Unterarme behoben. **Neu im Spiel nötig:** eine Absenkung der Hüfte (Wurzelhöhe) bis 0,20 m (B beim Ducken) und 0,09 m (A); `GormPose` kennt dafür heute nichts, sonst schweben die Füße.

## Empfehlung: B

B ist mit Ducken, schnellem Aufrichten mit Überschwung, 1,7 s Brüllen mit Beben und einem langen, schweren Übergang ein klares Ereignis, das auf dem Drop liest und das man aus 12 m an der Y-Silhouette erkennt; A ist als Aufbäumen zu nah an der vorhandenen Brüll-Haltung und kaum zu unterscheiden. Preis: 3,0 s statt heute 1,5 s (`roarTime` in `balance.json`), das ist Sache der Leitung.

## Nicht geprüft / unsicher

- Spiegelung: ob Gorm im Spiel links/rechts gespiegelt erscheint (Kameraspiegelung bei Platzhaltern), ist nicht geklärt; für das Brüllen egal, für „Schulter voran“ und die Seite der Keule relevant. Hier: Kettenseite vorn.
- Kette und Haken sind vereinfacht (gerade nach unten, dann 1,1 m ausgelegt); die echte Kettenphysik (`GormChain`) kann bei hochgerissener Faust anders aussehen. Eine 4,5 m lange Kette senkrecht zur Faust im Brüllen wirkt unruhig, ggf. Kette beim Brüllen einholen (Entscheidung Leitung/Grafik).
- Durchstiche Körper: nur Kasten-Näherung, keine Netzprüfung. Kein bewegter Clip (nur Schlüsselbilder; `gorm_bruellen.py --ticks` rendert beliebige Ticks).
- Kein Test im Spiel: Gorm-Zustand `Roaring` kennt nur eine Brüll-Haltung, die Übernahme braucht die Absenkung und Abschnitte.

## Besser als zuletzt / nächster Versuch

Besser: erstmals am echten Modell statt an Strichfiguren gerechnet, mit automatischer Phasen-Messung (Boden, Decke, Bildrand, Körper), die zwei echte Durchstiche gefunden hat. Als Nächstes: kurzen Clip (`ffmpeg` ist da) aus den Phasen zusammensetzen, damit der Mensch an der Bewegung urteilt.
