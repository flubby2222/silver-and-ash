# Wandfackel mit Halter (#855, erster Teil)

Stand 02.01.2027: zwei Fassungen als Probestück. Nichts unter `assets/` und `src/`, kein Einbau.

| | A „Pflock“ | B „Pechkorb“ |
|---|---|---|
| Idee | Fackel auf einem Jägerpflock (unten angespitzt) in zwei Eisenringen vor einem Spitzbogen-Blech | geschmiedeter Feuerkorb mit sechs Dornen auf einem Wandarm, Pechscheite und Glut |
| Dreiecke (Richtwert 400) | 312 | 364 |
| Textur | 64 × 64, 64 px/m, 21 Farben | 64 × 64, 60 px/m, 20 Farben |
| Maße b × h × t | 0,21 × 0,68 × 0,33 m | 0,30 × 0,65 × 0,33 m |
| tiefster Punkt | 1,60 m | 1,69 m |
| Knoten | `body`, `flame`, `light` | `body`, `glow`, `flame`, `light` |
| Fuß der Flamme (x, y, z) | 0 / 2,254 / 0,252 | 0 / 2,140 / 0,198 |

Ursprung auf der Wandflucht (z = 0, flache Rückseite), y = 0 ist der Boden. `flame` ist der Fuß der abgenommenen Flamme
(#353), `light` liegt 10 cm darüber (#1409: Licht an der Flamme, mindestens 5 cm vor der Wand). Beide ragen weniger als
0,35 m (Körperradius eines Spielers) aus der Wand: Man kann nicht daran hängen bleiben, eine Kollision braucht es nicht.

Farben: `palette.json` (Reihen der Prop-Palette #1399, dazu die Glühstufen des Kohlebeckens #1524 nur für Glut).
Schattierung gebacken (Regel 33), mit der Wand als Verdecker; Vergleich in `ansichten/*_ohne_und_mit_schattierung.png`.

## Neu erzeugen

```
python tools/blender-start.py --temp tmp/t design/proben/grafik/fackel-855/fackel_modell.py
python tools/blender-start.py --temp tmp/t design/proben/grafik/fackel-855/fackel_modell.py -- --flach --ordner tmp/flach
"<Blender>/5.3/python/bin/python.exe" design/proben/grafik/fackel-855/bilder.py --flach tmp/flach --filme tmp/filme
```

Die Bilder sind ein Nachbau in NumPy mit den Formeln des Spiels (Laterne, Nebel, 15 Bit, Raumlicht „Torch“,
`LightFlicker.Fire`), **kein Spielfoto**. Die Filme liegen nicht im Repository (je rund 7 MB); `bilder.py --filme`
schreibt die Einzelbilder, ffmpeg setzt sie mit 20 Bildern je Sekunde zusammen.

## Für den Einbau offen

- Mit den vorläufigen Werten der Fackel (`RoomLightLooks`: Stärke 1,2, Reichweite 4,5 m) wird die Wand direkt hinter der
  Fackel fast weiß-pfirsich. Beim Einbau die Stärke am Foto prüfen.
- Die Glut von B braucht `SetGlow` für den Knoten `glow`, wie die Flammen.
- Auf 8 m bleiben rund 25 Bildpunkte Höhe; A und B unterscheiden sich dort kaum, beide lesen sich als Flamme mit Halter.

## Empfehlung: A

A liest sich sofort als Fackel, die abgenommene Flamme bleibt ganz sichtbar, und der Pflock trägt das Jäger-Motiv.
B verdeckt mit seinen Streben die untere Hälfte der Flamme und liest sich eher als kleines Kohlebecken, das schon eine
eigene Lichtart ist.
