# Levelaufstieg Runde 3: Glocke A kurz und leiser (Issue #1589)

Urteil zu Runde 2: „A ist es, aber zu laut und zu lang“. Dieselbe Glocke (Teiltöne, Anschlag, Zufallsfolge), kürzer
ausschwingend statt abgeschnitten und rund 5 dB leiser. **Die Kürzung hat noch niemand gehört.** Alle Werte sind gemessen.

Bauen: `python design/proben/audio/levelup-1589/runde-3/bauen.py` (Prüfsumme in `wav.sha256`).

| Klang | Länge | Spitze dBFS | lauteste 100 ms | bis 40 dB unter der Spitze |
|---|---|---|---|---|
| Glocke A (Runde 2) | 4,6 s | −4,6 | −14,5 | |
| **Glocke A kurz** | **2,0 s** | **−9,6** | **−19,5** | **1,8 s** |
| bisheriger Aufstiegs-Klang | 0,96 s | | −18,5 | |

Letzte 50 ms: −93 dB (kein Abschneiden, Regel 7 der Audio Bible).

**Steht der Anschlag heraus?** Verglichen in den ersten 100 ms je Teilton (±1 Halbton) mit Klingentreffer und Ghul-Tod
zusammen (sechs Kombinationen der Dateien):

| Teilton | gegen die lauteste Kombination | gegen die leiseste |
|---|---|---|
| 262 Hz | +4,3 dB | +18,2 dB |
| 1046 Hz | +3,3 dB | +13,9 dB |

Die übrigen Teiltöne liegen 2,4 bis 9 dB darunter. Über alle Frequenzen ist der Anschlag (−20,0) leiser als der Ghul-Tod
(−15,5) und etwa so laut wie der Klingentreffer (−20 bis −21). Die Glocke hebt sich also nur in diesen zwei Bändern ab; der
bisherige Klang stand in keinem Band heraus.
