# Axt-Schwung #1103, Runde 3

Ziel der Leitung: Der Treffer soll schwer wirken (Kopf groß und tief), der Arm im Nachschlag nicht flacher als etwa
25 Grad, die helle Stulpe in Ruhe nicht größer als heute, Pistole frei, Zeiten unverändert.

## Was anders ist als in Runde 2

- **Handgelenk:** Die Stulpe samt Ärmel dreht sich jetzt gegen die Faust (Drehpunkt knapp in der Mündung der Stulpe,
  Datei-z -0,015; Werte „Beugen“ und „Seite“). Axt, Faust und Griff bleiben eine feste Einheit und unverändert. Damit
  hängt der Winkel des Arms im Bild nicht mehr am Winkel des Stiels: Der Kopf kann groß und tief stehen, der Arm
  bleibt bei rund 25 Grad.
- **Handgelenk schnappt:** Bis zum Ausholen ist es gerade, im Hieb schnellt es vor (Treffer +23 / +21 Grad,
  Biss +27 / +21), auf dem Rückweg richtet es sich wieder. Die Peitschenbewegung steckt damit auch im Gelenk.
- **Treffer:** Kopf näher an der Kamera (0,12 m vom Auge statt 0,20 m in Runde 2), Stiel 23 Grad nach rechts geneigt,
  Schneide führt nach rechts unten. Der Stiel zeigt dabei ein Stück nach vorn (in die Tiefe verkürzt).
- **Nachschlag:** eigene Haltungen („bite“, „cbite“) statt fester Zugaben: Der Kopf sinkt noch etwa 9 px.
- **Ruhe und Ausholen:** unverändert gegenüber Runde 2 (abgenommene Ruhehaltung, gerades Handgelenk).

## Warum die Stulpe in Ruhe nicht kleiner geworden ist (Ziel 3)

Heute nimmt die Stulpe 13626 px ein, in Runde 2 und 3 rund 25700 px. Kleiner ginge sie nur durch Verschieben der
abgenommenen Haltung oder durch Knicken am Handgelenk. Der Knick legt den Handschuh-Unterarm frei, der zum Modell der
Axt samt Faust gehört: Bei der Stulpengröße von heute liegt die gemessene Achse bei etwa +20 Grad und verletzt Regel 5 der Art
Bible (Grenze -15 bis 0). Bis ±40 Grad gibt es keinen Knick, der beides erfüllt; das Kleinste mit Regel 5 sind
14800 px bei 40 Grad Knick (`skripte/handgelenk.py`). Deshalb bleibt die Ruhe, wie sie abgenommen ist. Wer die
Stulpe kleiner will, braucht eine neue Abnahme der Ruhehaltung oder eine kürzere Stulpe am Modell.

## Phasen (60 Ticks je Sekunde, unverändert)

| Ticks | Phase | Verlauf |
|---|---|---|
| 0–3 | Ausholen (cock bzw. weiter als wind) | abgebremst |
| 3–8,4 | Hieb zum Treffer | beschleunigt (u^1,7) |
| 8,4–11,4 | Biss: Kopf sinkt durch | abgebremst |
| 11,4–14 | hängt schwer | weich |
| 14–26 | zurückziehen, Bahn hängt durch | weich |
| 26–34 | in die Hand setzen | weich |

## Haltungen

`skripte/haltungen.json` (pitch, roll, yaw, x, y, z, Maßstab, Drall, Beugen, Seite); dieselben Zahlen stehen im
Probecode `AxeSwingProbe.cs` auf diesem Branch.

## Rezept

- `skripte/haltung.py` – Haltung, Bildgrößen (Kopf, Arm, Stulpe, verdeckte Pistole) und Suche, ohne Spiel.
- `skripte/suchen.py` mit `skripte/ziele.json` – Trefferhaltungen; `skripte/nachschlag.py` – Biss daraus;
  `skripte/handgelenk.py` – Knick in Ruhe.
- `skripte/weg.py skripte/haltungen.json` – die Bahn Tick für Tick samt Durchstichen und Gegenprobe.
- `skripte/bauen.sh` – Filme, Blätter und `messwerte.txt` aus dem echten Spiel (`--hidden`); `skripte/ticks.py`
  misst die Ticks 8 bis 12.

Aufrufe mit Blenders Python (`python.exe -I`), numpy gibt es nur dort.

## Geprüft

- Jeder Tick beider Schwünge (`weg.py`) und jedes gezeichnete Bild im Spiel (`messen.py`, `ticks.py`): Durchstiche
  gegen Pistole und Pistolenarm mit Gegenprobe, verdeckte Pistole, Reichweite, offenes Ärmelende, Bildrand.
- Nähte am Handgelenk: an den Spielbildern in Ruhe, Ausholen, Hieb, Treffer und Rückweg angesehen.
- Ruheregeln der Art Bible am Spielfoto (`tools/waffenhaltung_pruefen.py`), Zahlen am Ende von `messwerte.txt`.

## Schwächen

- **Ziel 3 verfehlt:** Stulpe in Ruhe 25650 px statt höchstens 13626, Ärmel 6,3 % statt 3,3 % des Bildes (Grund oben).
  Alle Ruheregeln sind dafür erfüllt (heutige Haltung: Regel 2 und 5 verletzt).
- **Stulpe im Treffer:** Über der HUD-Leiste bleiben in den Ticks 9 bis 12 nur 5200 bis 6400 px, also ihr oberer Rand.
  Der Handschuh-Unterarm liest sich dort lang und dünn wie ein Panzerhandschuh.
- **Schneller Schnapp:** Der Arm dreht bis 12 Grad je Tick, aufgeladen bis 14,7 Grad (heute höchstens 3). Ob das als
  Wucht oder als Ruck wirkt, zeigt nur der Film.
- **Größe:** Gegen die Treffer-Werte von heute (17400 bis 18900 px) passt der Kopf (17400 bis 22200 px). Der freie
  Schlag von heute ohne Treffer wächst aber bis 21900 px; dort bleibt Runde 3 in den Ticks 10 bis 12 bei 17400 bis 17600.
- **Tick 8:** Der Kopf fällt noch (y 173 bis 180); tief steht er erst ab Tick 9 (y 216 bis 227), der Treffer liegt bei 8,4.
- **Arm:** im Treffer 24 bis 26 Grad, beim Zurückziehen kurz 22 bis 23 Grad.
- **Stiel** im Treffer in die Tiefe verkürzt; der Hieb liest sich schräg nach vorn rechts statt senkrecht herab.
- In geknickter Haltung schneiden sich 30 bis 34 Kantenpunkte von Handschuh und Stulpe innerhalb der Mündung
  (gerade: keine); in den Spielbildern nicht zu sehen.

## Besser als zuletzt, und als Nächstes

Besser: Die Axt ist im Treffer wieder die größte Sache im Bild, weil der Arm über ein eigenes Gelenk dazwischen
unabhängig vom Stiel liegt; der Nachschlag hat eigene Haltungen.
Als Nächstes: Den Hieb weniger „aus dem Stand“ machen – ein Zug der Schulter (der ganze Arm kommt mit nach vorn) und
ein kurzes Nachfedern der Stulpe nach dem Treffer.
