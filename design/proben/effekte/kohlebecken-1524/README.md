# Kohlebecken: Feuer und Glut (#1524)

**Runde 2** (Urteil: Fassung A mit Nacharbeit, aufliegende Kohlen, neue Glut) liegt in [runde2/](runde2/README.md). Die
Beschreibung unten ist der Stand der Runde 1.

Effekt-Probestück für das angenommene Modell `kohlebecken.glb` (Props-Paket 2, Runde 2). Das Modell bleibt unverändert.
Ohne Effekt liest sich die Glut als Gold, also als Beute. Zwei Fassungen, aufgenommen im Spiel-Renderer (Laterne, Nebel,
15-Bit-Muster), daneben der Kerzenständer (#1419), ein Silberfund und ein goldener Schlüssel.

| | A - ruhige Glut | B - offenes Feuer |
|---|---|---|
| Eindruck | dunkle Kohlen, bernsteinfarbene Adern, ein bis zwei kleine Flammen | eine Hauptflamme, vier Nebenflammen, Funken, Knacken |
| Filme | `film_a_2m.mp4`, `film_a_8m.mp4` | `film_b_2m.mp4`, `film_b_8m.mp4` |
| Clip (2 s) und Streifen (10 Bilder aus 1 s) | `clip_a.gif`, `streifen_a.png` | `clip_b.gif`, `streifen_b.png` |

Nebeneinander (ohne Effekt, A, B): `vergleich_2m.mp4`, `vergleich_8m.mp4`; Glut aus 1,3 m: `nah.png`.

**Empfehlung: B.** Es liest sich auch aus 8 m sofort als Feuer (Flammen 9-14 x 15-23 px, Boden davor 20 % heller),
A zeigt dort nur ein kleines Flammenpaar über dunklen Kohlen.

## Machart (übernommen, keine neue Flammen-Art)

- **Flammen:** das Daumenkino der Fackel (#855, `fackel.py`, gleiche Zufallsfolge), 9 x 15 Texel, 10 Bilder je Sekunde.
- **Glut:** wie beim Kessel (#1319) ein Glimmen in Messing, hier als 16 Fassungen der Modelltextur (8 je Sekunde). Nur
  die Messing-Texel werden neu gefärbt: dunkle Kruste, glühende Adern, Asche auf den Oberseiten. Die Glut wird nicht
  von der Laterne abgedunkelt, nur vom Nebel.
- **Licht:** wie bei den Kerzen (#1419) warmes Licht als Anteil der Oberflächenfarbe, ohne Stufenringe.
- **Funken:** schmale aufrechte Splitter (Messing 7, 6, 5), keine Ringe am Fuß wie bei Beute.
- **Rauch:** dünne Spur achteckiger Punktmuster-Ballen (Stein).

## Werte

| Wert | A | B |
|---|---|---|
| Schleife | 120 Ticks (2 s) | 120 Ticks |
| Glutbild | alle 7,5 Ticks | alle 7,5 Ticks |
| Flammenbild / Größenstufe | 6 / 12 Ticks | 6 / 12 Ticks |
| Flammen (Kantenlänge je Texel) | 3 (17-20 mm), 1 bis 3 sichtbar, meist 2 | 5 (15-33 mm) |
| Flammen bei 2 m, breit x hoch | 15-31 x 25-51 px | 15-54 x 26-91 px |
| Flammen bei 8 m | 9 x 15 px | 9-14 x 15-23 px |
| Funken | 3, je 33 Ticks sichtbar | 9, je 22 Ticks; dazu 7 alle 120 Ticks (27 Ticks) |
| Funken bei 2 m / 8 m | 2 x 2-5 px / 2 x 2-4 px | 2-3 x 2-5 px / 2 x 2-4 px |
| Rauchballen (je 120 Ticks) | 5, bis 33 px (2 m), 7 px (8 m) | 7, bis 46 px, 9 px |
| Licht: Stärke / Reichweite / Höhe | 0,55 / 3,6 m / 1,45 m | 0,95 / 4,5 m / 1,45 m |
| Licht: Flackern (gemessen) | 0,89-1,11 | 0,75-1,23 |
| Licht: Mitte wandert seitlich / Höhe | bis 1,5 / 1,2 cm | bis 3,5 / 2,7 cm |
| Lichtfarbe | Oberfläche x (1,0 / 0,794 / 0,299) | ebenso |

Schalenschatten: Der Boden unter dem Becken bekommt nur die Hälfte des Lichts, mit weicher Kante.

## Gemessen im Bild (2 m, `messwerte.txt`)

| | ohne | A | B |
|---|---|---|---|
| helles Gold im Becken (Messing 4-7), Pixel im Mittel | 665 | 515 | 2669 (Flammen) |
| davon in 40 Bildern unbewegt | 658 | 0 | 475 (Flammenkern) |
| Boden davor, mittlere Helligkeit | 89,2 | 97,8 (+10 %) | 106,9 (+20 %) |
| Boden davor, kleinstes-größtes Bild | 87,4-90,3 | 95,5-100,2 | 104,0-112,7 |

Die Schwankung ohne Effekt kommt vom Kerzenlicht.

## Kosten je Becken

| | A | B |
|---|---|---|
| Teilchen | 3 Flammen, 3 Funken, 5 Rauchballen | 5 Flammen, 9 + 7 Funken, 7 Rauchballen |
| Dreiecke des Effekts, höchstens je Bild | ca. 475 | ca. 780 |
| Lichtquellen | 1 | 1 |
| Zeichenaufrufe zusätzlich (im Einbau, für alle Becken zusammen) | 4 (Flammen und Funken 1, Rauch 3) | 4 |
| Texturen | 16 x 256 x 128 (2 MB im Grafikspeicher) | ebenso |

Die Glut kostet keinen eigenen Zeichenaufruf: Der Modellteil `coals` wird ohnehin einzeln gezeichnet, nur mit anderer
Textur. In der Probe zeichnet jedes Becken seinen Rauch selbst (3 Aufrufe je Becken). **Die Zeitmessung ist nicht
belastbar** (Rechner ausgelastet: derselbe Fall streut um mehr als das Doppelte); `messwerte.txt` nennt die Rohwerte.

## Schwächen

1. **Im Modell schweben zwei Kohlebrocken** über dem Haufen (schon ohne Effekt aus 2 m zu sehen). Der Effekt ändert das
   Modell nicht; In B liegt die Hauptflamme 18 cm zum Auge vorgezogen davor und verdeckt sie bis auf eine kleine Ecke; in A
   schweben sie sichtbar. Vorschlag an den Grafikdesigner: die beiden
   obersten Brocken in `props.py` um etwa 6 cm senken.
2. Die Glut ist bernsteinbraun, nicht orangerot: Die Palette hat dafür nur Messing, Rot ist vergeben. Aus der Nähe
   wirken die Adern streifig (grobe UV-Flächen).
3. A flackert mit +-11 % ruhiger, als die Art-Bible-Regel für Feuer verlangt (+-25 %).
4. Die Flammen haben vor der selbst beschienenen Wand wenig Kontrast; B hellt die Wand dahinter deutlich auf.
5. Der Rauch ist vor der warmen Wand als Punktraster zu erkennen und aus 8 m kaum sichtbar.
6. Licht ohne echten Schattenwurf; es scheint auch durch Wände (muss #1409 lösen, wie bei den Kerzen).
7. Nur in einem leeren Testraum geprüft, nicht mit Gegnern davor. Die Bewegung habe ich nur an Einzelbildern geprüft, die Filme nicht laufen sehen.

## Einbauvorschlag

1. **`Core/Presentation/BrazierLook`** (wie `FlameLook`): Flammenbilder, Fußpunkte, Funken-, Rauch- und Lichtformeln,
   alles aus den Ticks; keine Spielregel.
2. **`Game/Rendering/BrazierView`**, aufgerufen in `WorldPainter.Draw`: Becken mit den Modellfiguren zeichnen, den Teil
   `coals` mit `TexturedModel.DrawPart(..., alternate: <Glutbild>, unlit: true)` und `LevelShader.SetGlow(1f)`;
   Flammen und Funken nach den Gegnern, den Rauch bei `columnView.DrawDust` (Punktmuster, `SetPatternOnly`).
3. **Texturen:** `kohlebecken_texturen.py` schreibt die 16 Glutbilder nach `assets/models/` (mit `models.sha256` und
   Zeilen in `assets/HERKUNFT.md`); geladen über die `alternates` von `TexturedModel.TryLoad`.
4. **Licht:** gemeinsam mit #1409 und den Kerzen (#1446) eine Liste fester Lichter in `level.fs`; Vorlage ist der
   Probe-Commit (`probeLight`, `probeShape`). Das Becken selbst bekommt vom eigenen Feuer kein Licht, sonst wird der
   Rand wieder messingfarben.
5. Das Modell stellt #1479 auf; der Effekt hängt an dessen Fußpunkt.

## Neu erzeugen

```
python -I erzeugen.py
```

Braucht den Probe-Commit "NICHT FÜR MAIN" dieses Branches (`Probe/BrazierProbe.cs`, `level.fs`), .NET, ffmpeg und ein
Blender-Python (`--blender-python`). Das Spiel läuft nur mit verstecktem Fenster.
