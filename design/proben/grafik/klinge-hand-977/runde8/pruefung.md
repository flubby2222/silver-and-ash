# Prüfung Runde 8 (Probestück #977): gerader Arm für Axt und Klinge

Urteil des Menschen: „Ja, beide“ (Axt und Klinge) und „Der knick sollte nicht existieren. Ist praktisch ein Handgelenk zu viel.“
Skript: `probe.py` (Blender, `-- film` baut zusätzlich `film/beide.mp4`). Ausgangsstand Axt: 698cdda4 (`probe/axt-faust-ingame-1064`, nur gelesen).

Ursache (Datei): `arm_forearm` sitzt in `club_hand.glb` 53,8° schief zu `arm_cuff`. Das Spiel dreht den Unterarm zusätzlich zur Schulter (`ForearmTurn`), in der Schlagpose der Axt steigt der Knick auf 72–73,8°.
Korrektur (nur im Skript, Datei unverändert): Unterarm einmal um seinen Drehpunkt in die Verlängerung der Manschettenachse drehen, dann den Seitenversatz von 21,9 mm zur Manschettenachse herausnehmen
(Runde 7 ließ ihn stehen: das war der Absatz am Manschettenrand) und den Unterarm starr mit der Manschette führen. Hand, Faust, Axt, Klinge und deren Lage im Bild sind unverändert.

| Messung | Axt alt | Axt neu | Klinge Runde 7 | Klinge neu |
|---|---|---|---|---|
| Winkel Unterarm–Manschette in Ruhe | 53,8° | 0,8° | 0,0° | 0,8° |
| Maximum über den ganzen Schlag/Stoß | 73,8° | 0,8° | 0,0° | 0,8° |
| Winkel Manschette–Hand | 0° (Hand sitzt in der Manschettenachse) | 0° | 0° | 0° |
| Armende im Bild (Eckpunkte) | 0 | 0 | 0 | 0 |
| Dreieckspaare Axt/Hand+Klinge gegen Unterarm | 0 | 0 | – | 0 (Tick 0, 4, 8) |
| Dreieckspaare Axt/Klinge gegen Manschette | 0 | 0 | – | 0 |

Die 0,8° sind der Messfehler des Mittelpunkts der Unterarm-Endringe (der Unterarm ist ein Kegelstumpf), keine Beugung; die Kette ist starr.
Axt: 35 Schritte des Schlags nach `SwingCurve` (s = 0..1 in 34 Schritten, 0,56 s = 0,7 x Cooldown 0,8 s). Die Durchdringung ist per `mathutils.bvhtree` an den gesetzten Netzen gemessen
(Dreieck gegen Dreieck, wie Regel 30 der Art Bible); `docs/design/hand-an-waffe.md` gibt es im Worktree nicht, daher dieses Verfahren.
Spitze der Klinge: Tick 8 im Fadenkreuz (427,240), unverändert zu Runde 7.

Ehrlich offen: (1) Die Manschette steht in Ruhe unten links am Bildrand (Klinge wie Axt; das ist die Lage der Axt-Manschette, die als angenommen gilt, die Axt zeigt sie gleich).
(2) Beim Schlag/Stoß zeigt der gerade Ärmel stärker nach links unten als beim alten, weil er jetzt der Hand folgt; das Armende bleibt trotzdem außerhalb des Bildes.
(3) Beim späteren Einbau ist der Ärmel nicht mehr zur Schulter nachgeführt.

Einbau (später): `club_hand.glb` nutzen `WeaponKind.Club`, `HuntersAxe` und `Whip` (WeaponPose.cs); Wurfmesser, Armbrust und Schusswaffen haben eigene Hände.
Zu ersetzen: `assets/models/club_hand.glb` (oder neue Datei `club_hand_gerade.glb` nur für Axt/Klinge) mit gedrehtem und versetztem `arm_forearm`
(Drehung `RS` und Versatz aus dem Skript), dazu `ForearmTurn` für diese Waffen abschalten (starr). Wird die Datei selbst ersetzt, ändert sich der Arm von Keule und Peitsche mit: dort neu fotografieren.
Wiederverwendbar: der Block „Unterarm gerade ausrichten“ im Skript, als `tools/models/arm_gerade.py` vorgeschlagen.
