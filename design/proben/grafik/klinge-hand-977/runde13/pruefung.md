# Runde 13 – Haltung der Klinge im Bild (Stufen A und B)

Auftrag: nur die Klinge, nur die Haltung. Arm, Kragen und Handschuh bleiben exakt wie in Runde 12/11. Arm samt Klinge wird als eine starre Einheit bewegt.

## Was geändert wurde (Probe-Skript `tail13.py`)

Auf Manschetten- und Handpose jeder Zeile wird eine starre Matrix gelegt:
1. **Gier nach links aussen** um die Schulter (`BladeShoulder` = -0.40/-0.65/-0.20), die Klingenspitze zeigt weniger zur Bildmitte.
2. **Vorschub entlang des Arms** (Richtung Schulter -> Hand) plus eine kleine Senkung (`dy`), damit Ärmel und Kragen schon in der Ruhe im Bild stehen.
3. Beides blendet mit dem Stoss aus (Gier bis auf 40 %, Vorschub und Senkung ganz), so wie `RestTurn` der Axt mit dem Schlag ausblendet. Grund: Ohne Ausblenden wandert das Armende im Stoss ins Bild (Messung: bei Vorschub ab 0.04 m ab Zeile 13), und die Spitze verfehlt das Fadenkreuz.

| Stufe | Gier | Vorschub | Senkung | Spitze Ruhe (px) | Spitze Stoss-Ende (px) |
|---|---|---|---|---|---|
| Runde 12 | 0 | 0 | 0 | 415/308 | 427/240 |
| A dezent | 3 Grad | 0.06 m | 0.01 m | 404/282 | 418/240 |
| B deutlicher | 6 Grad | 0.10 m | 0.03 m | 389/274 | 408/239 |

Fadenkreuz 427/240. In Ruhe ist in A gerade der Kragen am linken Bildrand zu sehen, in B Kragen und ein Stück Ärmel.

## Prüfungen (je Stufe über 85 Zeilen des Stosses, jede zweite Zeile)

- Sichtbare Durchstösse Handschuh/Klinge gegen Kragen (ohne den verdeckten Unterarm-Schlauch): **0** in R12, A und B.
- Armende (hinterer Ring der Manschette) im Bild: **0 Eckpunkte** in allen Zeilen, R12, A und B.
- Knick: keine Änderung an Arm, Handgelenk, Manschette; die Einheit ist starr, die Gerade Unterarm -> Hand bleibt wie in Runde 12 (Einzelbilder Ruhe, Tick 4, Tick 8, Ende: `tmp/{A,B}_*.png`, in der Probe nicht abgelegt).

## Werte für den Einbau (nur Lesebefund, kein Spielcode geändert)

`src/SilverAndAsh.Core/Presentation/WeaponPose.cs`: Das Schwert (`WeaponKind.SilverBlade`, Zeile ~140) hat bisher keinen Ruhe-Versatz. Die Axt benutzt dafür `MeleeModelFiles.RestOutwardDegrees`, `RestForwardMetres`, `RestSideMetres`, `RestLowerDegrees`, ausgewertet in `RestTurn(files, swing)`, das mit dem Schlag auf 0 ausblendet (`left = 1 - min(swing,1)`). Dasselbe Verhalten braucht die Klinge:
- Eintrag `SilverBlade` bekommt `RestOutwardDegrees` (Gier, ca. 3 / 6 Grad, Vorzeichen im Spiel prüfen), `RestForwardMetres` (ca. 0.06 / 0.10) und `RestLowerDegrees` oder eine Senkung für die Höhe. Die Probewerte gelten um die Schulter, `RestTurn` dreht um `ClubBendPivot`; die Zahlen sind deshalb Richtwerte und müssen beim Einbau an den `rest-*`-Fotos nachgemessen werden.
- `ForearmTurn(..., BladeShoulder)` bleibt: der Unterarm zeigt weiter zur Schulter, `BladeShoulder` und `BladeGrip` (-0.11/-0.095/0.19) werden nicht geändert.
- `RestTurn` wird heute nur für `BendsAtGrip`/`SleeveFollowsBend`-Einträge angewendet (Zeile ~346); für die Klinge müsste `SleeveFollowsBend` gesetzt werden oder `MeleeGrip` den Versatz selbst anwenden.
- Der Stoss A3 der Probe ist keine Spielbewegung (das Spiel schlägt mit `Blade(swing,...)`); die Probe zeigt Ruhe und Stoss-Ende nur als Bildlage.

## Dateien

- `vergleich_klinge.png`: Runde 12 | A | B, oben Ruhe, unten Stoss-Ende.
- `film/beide.mp4`: A links, B rechts (Ruhe, Stoss, zurück; erst Echtzeit, dann halbe Geschwindigkeit).
- `kopf13.py`, `loesung.py`, `tail13.py` ergeben `probe.py` (Blender 5.3 `--python probe.py [-- film]`; `A_G/A_V/A_D/B_G/B_V/B_D/KY/KV` als Umgebungsvariablen).
