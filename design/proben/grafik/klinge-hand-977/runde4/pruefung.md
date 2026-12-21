# Silberklinge #977 · Runde 4: Astra-Hand am Originalarm

Nichts neu modelliert. Quelle: **zweite Astra-Runde** (`astra2/`, Commit 60066337; die erste ist `astra/`, Commit eaa58c9e).

- **Unverändert aus astra2:** Klinge, Griff, Hand (Rücken, vier Finger, Daumen), Handhaltung zur Klinge, Tabelle A3 samt Verschiebung (`degen.csv`), Bildlage und Stoß (Spitze Tick 8 im Fadenkreuz bei 427/240).
- **Original-Arm:** `arm_cuff` und `arm_forearm` aus `assets/models/blade_hand.glb`, Form, Größe, Textur unverändert, nur als Ganzes starr gedreht und verschoben (Unterarm bleibt zur Manschette wie im Original, keine Schulterführung, kein Verbiegen).
- **Anschluss:** Manschettenachse parallel zur Handachse (Handrücken-Ringe), Mund 22 mm vor dem hintersten Handring zentriert, Handgelenkswurzel liegt im Manschettenmund.

## Messwerte
- Armende in keinem der 170 Ticks im Bild (0 Eckpunkte im Bildfenster).
- Kleinster Abstand eines Waffen-/Handteils zur Kamera: 0,103 m (Nahebene 5 mm).
- Spitze: Tick 0 (379/226), Tick 4 (323/275), Tick 8 (427/240).
- Dreiecke: Klinge 56, Griff 96, Rücken 200, Daumen 112, Finger 4 x 144, Manschette 96, Unterarm 96.

## Was nicht passt (ehrlich)
- Der **Original-Unterarm knickt** gegenüber der Manschette (Achse Hand zu Unterarm 53,8 Grad). Das ist die Form des Originalmodells (in `nah.png` als Biegung hinter der Manschette zu sehen); ohne den Arm zu verformen lässt es sich nicht begradigen.
- Die in den Zeilen "alt, Schultersicht" ausgegebenen Winkel des Skripts gelten für eine Schulterführung und sind hier nicht maßgeblich.
- Kein Vergleich mit dem Wrist-Limit 15 Grad möglich: das statische Handschuhmodell hat kein Gelenkskelett.
- Die Hand sitzt wie in Astra mittig, wirkt aber im Bild klein gegenüber der Axtfaust.
