# Stufenfarben (#1311, Zusatzauftrag) – Probestück außerhalb des Spiels

Zwei Variantensätze für Common (grün), Rare (blau), Epic (lila), Legendary (orange), Vampiric (rot); dieselben Farben für Kartenrahmen, Leuchtfläche in der Kiste und Gem am Lebensbalken (Elite = Rare-Blau, Elite+ = Legendary-Orange). **Nichts davon steht in der Hauptpalette**, erst nach der Abnahme.

- Tafeln: `tafel-A.png`, `tafel-B.png` (Tafel 2x, die beiden Streifen unten 1:1 wie bei 854 x 480, nah und aus 10 m).
- Reihen: `reihen.json` (8 Stufen dunkel nach hell, Hauptfarbe auf `hauptfarbe_index`; neue Reihen ohne Fünf-Bit-Kollision mit der Palette).
- Messwerte: `messwerte.json`, Rechnung `tools/palette/farbabstand.py` (Delta E 2000; Farbsehschwäche nach Machado 2009, Schweregrad 1,0). Richtwerte: ab 20 sicher, 10 bis 20 brauchbar, unter 10 knapp.
- Neu bauen: `"D:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --python stufenfarben.py -- <Ausgabeordner>`.
- A nutzt Violett und Blutrot unverändert; B schlägt ein helleres Lila (174, 119, 209) und Blutrot Stufe 5 (175, 25, 35) als Hauptfarbe vor.
