# Gruftwaechter K2 (Issue #1325), Probestueck

Erzeuger: `warden_k2.py` (Blender, Texturen aus `warden_texturen.py`, Maler von K1 uebernommen, dazu `vertiefen`: Saeume und Nahtseiten eine Palettenstufe dunkler). Ergebnis: `warden_k2.glb`, `warden_k2.png` (Atlas 128x128, 30 Farben, alle aus der Hauptpalette, Gesicht ganz DARKEST, Rot nur im Auge der Ankuendigung).
Bilder: `bilder/vergleich_alt_neu.png` (Spielersicht 3 m, 6 m, Seite), `bilder/ansichten.png` (vorn, Seite, hinten, schraeg oben), `bilder/haltungen.png` (Ruhe, Stab hoch, gebueckt aus demselben Modell). Hilfsskripte: `bilder_lib.py`, `v4.py`, `blaetter.py`.

## Teile und Drehpunkte (Spielachsen, Meter; Eltern wie in `PARENT`)
| Teil | Drehpunkt | Eltern | Dreiecke |
|---|---|---|---|
| torso | 0,00 1,00 0,00 | - | 664 |
| head | 0,00 1,98 0,18 | torso | 144 |
| eyes | 0,00 1,98 0,18 | head | 28 |
| tabard | 0,00 1,08 0,20 | torso | 64 |
| upper_arm_l / _r | -0,50 / 0,50 1,74 0,10 (Schulter) | torso | 220 / 100 |
| forearm_l / _r | -0,60 1,34 0,16 / 0,60 1,36 0,16 (Ellbogen) | upper_arm | 120 / 120 |
| hand_l / _r | -0,62 1,08 0,38 / 0,62 1,16 0,48 (Handgelenk) | forearm | 212 / 340 |
| thigh_l / _r | -/+0,17 0,98 -0,02 (Huefte) | - | 100 / 100 |
| shin_l / _r | -/+0,18 0,52 0,07 (Knie) | thigh | 120 / 120 |
| foot_l / _r | -/+0,18 0,10 -0,03 (Knoechel) | shin | 120 / 120 |
| pole | 0,62 1,14 0,60 (Griff) | hand_r | 140 |
| lantern | 0,92 2,43 0,60 (Hakenende) | pole | 124 |

Summe 2 956 Dreiecke (Art Bible: 2 000 bis 4 000; K1 hatte 2 992). Textur 128x128, 30 Farben.

## Pruefungen
- `check_closed.py`: 0 offene Kanten. 20 Kanten mit mehr als zwei Flaechen an `upper_arm_l` (Eisenkappe als Ringe am Oberarm).
- `textur_pruefen.py`: OK.
- Durchdringung (`figur_pruefen.ps1`): Beine, Fuesse frei. Gewollte Ueberlappung an Gelenken (Regel 21): torso/head, Oberarm/Unterarm, torso/Oberarme, Hand/Stab (Griff). Nicht gegen Bestandspruefer der Leitung abgeglichen.
- Drei Haltungen ohne sichtbare Luecken an den Gelenken (`bilder/haltungen.png`).

## Unsicher / offen
- Rumpf und Gliedmassen sind schlanker als K1; K1 war ein Block. Fuer "derselbe Waechter" ggf. noch mehr Masse (Schultern, Oberschenkel).
- Hand-Details und Gesicht (schwarz mit einem Auge) sind in 3 m kaum zu erkennen.
- Nur eine Fassung. Nicht ins Spiel eingebaut, Augen-Teil `eyes` unveraendert nur Ruhe-Feld.
