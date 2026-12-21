# Runde 12 – Axt: Handschuh clippt nicht mehr, Kragen wie Runde 10 (#977)

Die Klinge bleibt auf Runde 11. Bei der Axt sind Manschette und Kragen wieder exakt wie in Runde 10 (Lage, Neigung, Form); nur der Handschuh-Stulp der Axt-Faust ist geändert (`loesung.py`).

## Änderung
- Der Stulp (Teil des Netzes `axe`, nur Eckpunkte mit Abstand < 0,13 von der Manschettenachse, der Axtkopf bleibt) endet jetzt 0,006 vor der Mundkappe der Manschette statt durch sie hindurchzureichen. Sichtbare Faust und Handlage bleiben.
- Ursache der letzten Treffer war die Mundkappe (Dreiecke bei s = 0) der Manschette: Ein enger gewordener Stulp traf sie weiter; erst das Kürzen löste alles.
- Der Faust-Schlauch bleibt wie in Runde 11 unter die Ärmelhülle gezogen (verdeckt).

## Messung
| | Runde 10 gesamt / sichtbar | Runde 12 gesamt / sichtbar |
|---|---|---|
| Axt Ruhe | 88 / 34 | 46 / 0 |
| Axt gestreckt | 88 / 46 | 46 / 0 |
| Ganzer Schlag, 35 Posen: Handschuh gegen Kragen | | 0 / 0 |

Die 46 sind nur der verdeckte Faust-Schlauch hinter dem Ärmel.
Pixelvergleich gegen Runde 10: Ruhe 2449, gestreckt 3505 von 409920 verschieden (Stulp-Ende am Kragen, Teil des Schlauchs am linken Rand).

## Ehrliche Sicht
Axt gestreckt und Ruhe sehen aus wie Runde 10 ohne Durchstoßen, kein schwebender Handschuh. Am Kragen bleibt zwischen Pelzkante und Stulp ein sehr schmaler dunkler Streifen (Kragen-Innenseite), derselbe wie in Runde 10.
