# Türproben Issue #1109 (Lootraum und Händler)

Probestück außerhalb des Spiels, nichts in `assets/`. Maße der Türen wie `tools/models/door.py`. Blender 5.3:
`blender --background --python design/proben/grafik/tueren-1109/<skript>.py` aus der Wurzel des Repositorys; Temp auf D: (`TEMP`, `TMP` auf einen Ordner im Worktree).

## Runde 1 (Skripte `tueren.py`, `bilder.py`, `szene.py`)
L1 Truhentor und L2 Sonnentor (Lootraum), M1 Ladentür und M2 Waagentür (Händler). Urteil des Menschen: L1 passt (unverändert angenommen);
M1 (Markise, erleuchtete Fenster) und M2 (blau, große Waage) zu verspielt.

## Runde 2 (Skripte `tueren_r2.py`, `bilder_r2.py`; Messung `messung_r2.txt`)
Aus `tueren.py` kommen Maße, Maler und Bausteine (`main()` dort läuft nur noch beim Direktaufruf).

| Entwurf | Inhalt | Dreiecke (Flügel) | Farben |
|---|---|---|---|
| V1 Vorhängeschloss + Riegel | L1 mit eisernem Riegel über der Mitte (1,3 m breit, zwei Halter), Messing-Vorhängeschloss mit Eisenbügel, Platte dahinter | 944 | 21 |
| V2 Querbalken + Kette | V1-Schloss, dazu dunkler Holzbalken über die ganze Türbreite mit vier Eisenschellen und Messingkette im Kreuz | 1 280 | 22 |
| N1 Münze (kaum) | Händlertür: mittleres Holz, mattes Bronze, zwei Querbänder, Fußleiste; nur eine Münzscheibe (r 0,12 m) an der Fuge | 720 | 18 |
| N2 Waagenschild (klein) | wie N1, statt der Münze ein Schildchen 0,42 × 0,44 m mit gemalter Waage (an der Fuge geteilt, rechte und linke Hälfte je eigenes Atlasfeld) | 632 | 18 |
| N3 Laterne + Guckfenster (mittel) | wie N1, dazu Laterne im Bogenfeld (0,28 × 0,38 m, warmes Licht) und Guckfenster 0,28 × 0,32 m mit zwei Gitterstäben im rechten Flügel | 968 | 19 |

Die Dreiecke liegen über dem Richtwert 400 (Türflügel im Bestand: 416 bis 768, Tabelle P1 der Art Bible); Beschläge sind auf beiden Seiten gebaut, die Kette nur vorn.
Schloss und Kette teilen sich an der Fuge mit den Flügeln (beim Öffnen gehen sie auseinander); für ein „aufgeschlossen“ müsste die Tür als Ganzes getauscht oder das Schloss an einen Flügel gehängt werden.

Bilder in `bilder/`: `blatt_r2_8m_3m.png` (alle acht Türen aus 8 m und 3 m), `vergleich_r2_4m.png` (Bestand, L1, V1, V2, N1 bis N3 aus 4 m),
`ansichten_r2_*.png` (vorn, hinten, schräg oben, Flügel offen), `nah_r2_*.png` (1,6 m), `messbox_8m.png` (Messausschnitt vergrößert).

Messung (`messung_r2.txt`): Türfläche aus 8 m in Spielauflösung (74 × 60 Pixel), CIE-Lab; Mittelwert, dazu mittlerer Pixelabstand (zeigt auch das Muster).

## Runde 3 (21.12.)

Skripte: `tueren_r3.py` (Modelle), `bilder_r3.py` (Bilder, Messung `messung_r3.txt`). Regel: Nichts sitzt auf der Fuge, jedes Beschlagteil gehoert einem Fluegel.

| Entwurf | Dreiecke | Farben | Inhalt |
|---|---|---|---|
| V1_einbau | 728 | 21 | Riegel, Platte, Schloss, Buegel an leaf_a (Riegel reicht ueber die Fuge), Zinken an leaf_b |
| S1_luke_zu | 724 | 18 | N1 (Muenze), Schiebeluke zu auf leaf_a, Muenze ganz auf leaf_b |
| S2_luke_halb | 724 | 18 | wie S1, Schieber halb offen (dunkler Innenraum sichtbar) |
| S3_luke_senkrecht | 736 | 18 | Luke mit senkrechtem Schieber halb hoch auf leaf_b, Muenze auf leaf_a |

Bilder: `bilder/blatt_r3_8m_3m.png`, `bilder/halb_offen_r3.png`.
