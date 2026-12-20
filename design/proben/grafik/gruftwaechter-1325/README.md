# Gruftwaechter K3 (Issue #1325, Runde 2), Probestueck

Runde 2 (K3, Datei weiter `warden_k2.*`): Masse an K1 angeglichen (Hüll-Boxen mit `masse.py`: Rumpf 1,00 x 1,03 m gegen 1,04 x 1,19, Beine je 0,38 breit gegen 0,39, Kopf 0,34 gegen 0,34, Arme reichen bis 0,85 gegen 1,07), Rückenwulst grün, kräftigere Ketten, Fäuste etwa Kopfbreite x 0,7, Laterne oben auf dem Stab, Faltenschatten aus vorhandenen Palettenstufen (weiterhin 30 Farben), Eisenkappe als eine Loft (keine Kanten mehr mit >2 Flächen). Zahlen unten gelten: 2 868 Dreiecke.

Erzeuger: `warden_k2.py` (Blender, Texturen aus `warden_texturen.py`, Maler von K1 uebernommen, dazu `vertiefen`: Saeume und Nahtseiten eine Palettenstufe dunkler). Ergebnis: `warden_k2.glb`, `warden_k2.png` (Atlas 128x128, 30 Farben, alle aus der Hauptpalette, Gesicht ganz DARKEST, Rot nur im Auge der Ankuendigung).
Bilder: `bilder/vergleich_alt_neu.png` (Spielersicht 3 m, 6 m, Seite), `bilder/ansichten.png` (vorn, Seite, hinten, schraeg oben), `bilder/haltungen.png` (Ruhe, Stab hoch, gebueckt aus demselben Modell). Hilfsskripte: `bilder_lib.py`, `v4.py`, `blaetter.py`.

## Teile und Drehpunkte (Spielachsen, Meter; Eltern wie in `PARENT`)
| Teil | Drehpunkt | Eltern | Dreiecke |
|---|---|---|---|
| torso | 0,00 1,00 0,00 | - | 664 |
| head | 0,00 1,98 0,18 | torso | 144 |
| eyes | 0,00 1,98 0,18 | head | 28 |
| tabard | 0,00 1,08 0,20 | torso | 64 |
| upper_arm_l / _r | -0,50 / 0,50 1,74 0,10 (Schulter) | torso | 200 / 100 |
| forearm_l / _r | -0,60 1,34 0,16 / 0,60 1,36 0,16 (Ellbogen) | upper_arm | 120 / 120 |
| hand_l / _r | -0,62 1,08 0,38 / 0,62 1,16 0,48 (Handgelenk) | forearm | 212 / 340 |
| thigh_l / _r | -/+0,17 0,98 -0,02 (Huefte) | - | 100 / 100 |
| shin_l / _r | -/+0,18 0,52 0,07 (Knie) | thigh | 120 / 120 |
| foot_l / _r | -/+0,18 0,10 -0,03 (Knoechel) | shin | 120 / 120 |
| pole | 0,70 1,14 0,66 (Griff) | hand_r | 64 |
| lantern | 0,70 1,92 0,66 (Stabkopf) | pole | 132 |

Summe 2 868 Dreiecke (Art Bible: 2 000 bis 4 000; K1 hatte 2 992). Textur 128x128, 30 Farben.

## Pruefungen
- `check_closed.py`: 0 offene Kanten. keine Kanten mit mehr als zwei Flaechen mehr.
- `textur_pruefen.py`: OK.
- Durchdringung (`figur_pruefen.ps1`): Beine, Fuesse frei. Gewollte Ueberlappung an Gelenken (Regel 21): torso/head, Oberarm/Unterarm, torso/Oberarme, Hand/Stab (Griff). Nicht gegen Bestandspruefer der Leitung abgeglichen.
- Drei Haltungen ohne sichtbare Luecken an den Gelenken (`bilder/haltungen.png`).

## Unsicher / offen
- Arme noch etwas duenner als K1 (Reichweite 0,85 gegen 1,07), Rumpftiefe 14 % unter K1. Laterne sitzt auf dem Stab statt an der Haken-Kruemmung.
- Hand-Details und Gesicht (schwarz mit einem Auge) sind in 3 m kaum zu erkennen.
- Nur eine Fassung. Nicht ins Spiel eingebaut, Augen-Teil `eyes` unveraendert nur Ruhe-Feld.

## Runde 3: Texturen (A und B auf derselben Form)

Form unveraendert (K3, 2 868 Dreiecke, 0 offene Kanten). Neu: `warden_texturen3.py` (Maler je Variante), Schalter `W1325_VAR=A|B`
in `warden_k2.py` (Ausgabe `warden_a.glb/png`, `warden_b.glb/png`), `blaetter3.py` (Bilder).
- **A**: gesteppte Binden-Polster mit dunklen Naehten, Eisenplatten mit Kanten und Nieten, Riemen mit Naht und Messingbeschlaegen, Schaedel-Gesicht.
- **B**: schraeg gewickelte, fleckige Binden mit Rissen, Rost auf Eisen (Tropfspuren), Gruenspan auf Messing, Koeper-Stoff, Moos, Mundtuch.
- 32 Farben, alle in der Palette, Textur-Pruefer OK; `reduce_colors` fasst als Notbremse seltene Farben zusammen.
- Bilder: `bilder/vergleich_naehe.png`, `bilder/vergleich_spiel.png` (4 m, 8 m), `bilder/blatt_A.png`, `bilder/blatt_B.png`.
- Ehrlich: Aus 4 m tragen Riemen, Laterne, Eisenkappe und Gesichtsloch; Binden- und Rostmuster sind dort nur Rauschen, bei 8 m sind A und B kaum zu unterscheiden. Das Gesicht ist klein auf dem Kopf.

## Runde 4: Texturen nach dem Urteil der Leitung (`warden_r4.glb/png`)

`W1325_VAR=R4`: `warden_texturen4.py` (Maler), `warden_k2.py` (Flag R4: jedes Band bekommt die volle Feldhoehe, Gesicht auf 4 Baender x 5 Ecken der
Kapuzenoeffnung), `blaetter4.py` (Bilder). Koerperform unveraendert, 2 868 Dreiecke, geschlossen, 32 Farben, Pruefer OK.
- Streifen je Band: unten dunkle Schattenkante, oben helle Kante; Binden als umlaufende Baender, Eisenkragen und Schulterkappe mit Kanten und Nieten, dunkler Stoff am Ruecken und Rock.
- Gesicht: heller Schaedel mit zwei Augenhoehlen, Nasenloch und Zahnreihe auf dunklem Grund in der vergroesserten Oeffnung (nur UV-Zuordnung, keine Formaenderung).
- Bilder: `bilder/r4_vergleich_spiel.png`, `bilder/r4_vergleich_naehe.png`, `bilder/r4_blatt.png`.

## Runde 5: Faeuste statt Finger (`W1325_VAR=R5`)

Auf dem Stand von Runde 2 (Textur, Masse, Teile, Drehpunkte, Eltern unveraendert; keine Drehpunkt-Aenderung). Nur `hand_l` und `hand_r` sind neu:
je ein achteckiger Faustblock (4 Ringe, nach Gorms Machart in `tools/models/gorm_base.py`) plus ein kleiner Daumenblock; Finger, Knoechel und
Daumenkante sind nur gemalt (neue Felder `fistr`/`fistl` im freien Atlasfeld `bone`, Malerei in `warden_faeuste.py`, Palette wie Runde 2, 30 Farben).
Die rechte Faust sitzt um den Stab (er geht oben und unten durch). **2 636 Dreiecke** (Runde 2: 2 868), geschlossen, 0 offene Kanten.
Ausgabe `warden_r5.glb/png`; Runde 2 bleibt mit leerem `W1325_VAR` erzeugbar. Blaetter: `blaetter5.py` -> `bilder/r5_vergleich_haende.png`, `bilder/r5_gorm_beleg.png`.

## Runde 6: Daumen (`W1325_VAR=R6`)

Faeuste (Runde 5) abgelehnt; Stand Runde 2 mit Fingern, Textur wie dort (30 Farben), Namen, Drehpunkte, Eltern, Masse unveraendert. Nur die Daumen sind neu.
Regel wie bei der Axt (#1064): Der Daumen sitzt an der Koerperseite der Hand und greift als Gegenspieler der Finger. Achtung Seiten: Die Stabhand `hand_r` (x = +0,70)
ist von vorn gesehen die Hand rechts im Bild, anatomisch also die linke des WÃ¤chters; ihr Daumen liegt bei x < Stab (zur Koerpermitte), oben ueber dem Zeigefinger, Kuppe vorn.
Freie Hand `hand_l` (x = -0,70): Daumen bei x > Hand (zur Koerpermitte), zeigt nach vorn, abgesetzt neben dem Zeigefinger; Finger weniger hakig gekruemmt.
**2 884 Dreiecke** (Runde 2: 2 868), geschlossen. Blatt: `blaetter6.py` -> `bilder/r6_vergleich_haende.png`.
