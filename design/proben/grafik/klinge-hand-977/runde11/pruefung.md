# Runde 11 – Handschuh clippt durch den Ärmel (#977)

Arm, Handlage und Stoß bleiben wie in Runde 10 (vom Menschen abgenommen). Geändert ist nur die Manschette im Kragenbereich.

## Ursache (siehe `clipping_vorher.png`, rot = Faust-Schlauch, grün = Handrücken, gelb = Axt-Handschuh)
- Axt: Der Handschuh-Stulp (Teil des Axt-Modells, bleibt unverändert) reicht bis 0,047 hinter den Kragenmund und ist weiter (r bis 0,10) als der Mundring (r 0,03 bis 0,06): 42 Dreiecke durchstoßen den Pelz.
- Klinge: Der Handrücken der Astra-Hand reicht bis 0,063 hinter den Mund (r bis 0,097): 31 Dreiecke, dazu 30 des Griffs.
- Der dunkle Faust-Schlauch (`arm_forearm`) schaut links aus dem Ärmel (dunkler Block am Bildrand in Ruhe, Kerbe am Ärmel bei Tick 8).

## Behebung (`loesung.py`)
- Kragen samt Mundring wird entlang der Manschettenachse nach hinten gesetzt, mit weichem Auslauf bis zum Ärmelanfang. Axt: 0,045, Klinge: 0,064 (zwei Stände der Manschette, weil die Handschuhe verschieden tief reichen). Mundmitte, Achse, Ärmel und Hand bleiben.
- Der Faust-Schlauch wird radial unter die Ärmelhülle gezogen.

## Messung (BVH-Überlappung der Dreiecke, `MESS`-Zeilen in `probe.py`)
| Pose | Runde 10 gesamt / sichtbar | Runde 11 gesamt / sichtbar |
|---|---|---|
| Axt Ruhe | 88 / 34 | 46 / 0 |
| Axt gestreckt | 88 / 46 | 46 / 0 |
| Klinge Tick 0 | 107 / 36 | 44 / 0 |
| Klinge Tick 8 | 107 / 62 | 44 / 0 |
| Klinge letzte Zeile | 107 / 36 | 44 / 0 |

Die verbleibenden 44 bis 46 sind nur der Faust-Schlauch hinter dem Ärmel, ohne Handschuh und von der Hülle verdeckt (0 sichtbar). Handschuh und Handrücken gegen Kragen: 0.

Pixelvergleich gegen Runde 10: Axt Ruhe 14672, Axt gestreckt 25728, Klinge Ruhe 14672, Klinge Tick 8 24195 von 409920 Pixeln, alle in Bildecke links unten bzw. am Übergang. Neuberechnung von Runde 10 stimmt mit der Datei bit-genau überein (0 Pixel).

## Ehrliche Sicht auf die Bilder
- Klinge Tick 8: sauber, Kerbe am Ärmel weg, Hand sitzt im Kragen.
- Axt gestreckt: kein Durchstoßen mehr. Aber hinter dem Pelzkragen ist die dunkle Kragen-Innenseite als dunkler Block sichtbar, und zwischen Kragenspitze und Handschuh bleibt oben ein sehr schmaler grauer Spalt. Das ist ein Schönheitsfehler, kein Clipping.
- Ruhe (Axt und Klinge): Der Kragen liegt außerhalb des Bildes, in der Ecke sieht man den braunen Handschuh-Stulp statt Pelz und dunklem Block. Das ist gewollt (Auftrag: Block weg oder blau).
- Offen: Kragen-Innenseite bei der gestreckten Axt einfärben oder verkürzen.
